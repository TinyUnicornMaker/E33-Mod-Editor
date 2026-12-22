using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.Kismet.Bytecode;
using UAssetAPI.Kismet.Bytecode.Expressions;
using UAssetAPI.UnrealTypes;

namespace E33ModEditor.Core;

/// <summary>
/// Fixes the vanilla exponential-XP bug in
/// <c>AC_jRPG_BattleManager.RollBattleRewards</c>.
///
/// <para>Vanilla adds each defeated enemy's XP to
/// <c>local_ExperienceGained</c> inside the enemy loop, then applies the
/// no-damage bonus (<c>1 + DT_Balancing_MainCharacterSkills.Generic_NoHitXPIncreased</c>,
/// currently 1.2) to the whole running total on <b>every loop iteration</b>.
/// With N defeated enemies that compounds to roughly <c>1.2^N</c> instead of
/// a single ×1.2 bonus; summoned clones feed extra entries into
/// <c>DeadEnemies</c>, so a clone-heavy fight can overflow to the XP cap.</para>
///
/// <para>The fix keeps the vanilla per-enemy XP accumulation untouched,
/// neutralises the in-loop multiplier (its condition is changed to false so
/// it performs an identity conversion), and inserts a copy of the real
/// no-damage block after the enemy loop, immediately before
/// <c>BattleRewards.ExperienceGained</c> is built. The bonus therefore runs
/// exactly once on the summed XP.</para>
/// </summary>
public static class BattleExperienceKit
{
    public const string AssetStem = "AC_jRPG_BattleManager";
    public const string FunctionName = "RollBattleRewards";
    private const string NoDamageCall = "Was Battle No Damage";
    private const string NoDamageLocal = "CallFunc_Was_Battle_No_Damage_ReturnValue";
    private const string ExperienceLocal = "local_ExperienceGained";
    private const string BonusRow = "Generic_NoHitXPIncreased";
    private const int BlockLength = 9;

    public static int Apply(string modDir, Action<string>? log = null)
    {
        var path = Stage(modDir);
        var map = DataTableEditor.Mappings;
        var asset = map != null
            ? new UAsset(path, EngineVersion.VER_UE5_4, map)
            : new UAsset(path, EngineVersion.VER_UE5_4);
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == FunctionName)
            ?? throw new InvalidDataException($"[battle-xp] {AssetStem}.{FunctionName} missing");
        if (fn.ScriptBytecode is null)
            throw new InvalidDataException($"[battle-xp] {FunctionName} has no bytecode");

        int edits = Patch(asset, fn);
        if (edits > 0)
        {
            asset.Write(path);
            if (!Verify(path))
                throw new InvalidDataException("[battle-xp] verification failed after writing " + path);
            log?.Invoke("[battle-xp] RollBattleRewards: no-damage XP bonus now applied once after the enemy loop");
        }
        else
        {
            log?.Invoke("[battle-xp] RollBattleRewards: already fixed");
        }
        return edits;
    }

    private static int Patch(UAsset asset, FunctionExport fn)
    {
        var stmts = fn.ScriptBytecode!.ToList();
        int blockStart = FindBugBlock(asset, stmts);
        if (blockStart < 0)
        {
            if (IsPatched(asset, stmts)) return 0;
            throw new InvalidDataException(
                $"[battle-xp] {FunctionName}: no vanilla no-damage XP block found");
        }

        int insertIdx = FindBattleRewardsLet(stmts, blockStart);
        if (insertIdx < 0)
            throw new InvalidDataException(
                $"[battle-xp] {FunctionName}: BattleRewards.ExperienceGained assignment not found");

        var oldStarts = PartyFiveKit.StatementStarts(asset, stmts);
        var clones = new List<KismetExpression>();
        for (int i = 0; i < BlockLength; i++)
            clones.Add(MayhemFixKit.CloneKismet(stmts[blockStart + i]));
        uint insertedSize = 0;
        foreach (var c in clones) insertedSize += (uint)c.GetSize(asset);

        // Make the in-loop copy a no-op (multiplier condition = false -> x1)
        // without moving or deleting statements; the real block is inserted
        // once before the BattleRewards struct is built.
        var loopGate = (EX_LetBool)stmts[blockStart];
        loopGate.AssignmentExpression = new EX_False();

        stmts.InsertRange(insertIdx, clones);
        fn.ScriptBytecode = stmts.ToArray();
        PartyFiveKit.RemapOffsetsForInsertion(asset, fn, oldStarts, insertIdx, insertedSize, clones.Count);
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
        return 1;
    }

    /// <summary>Locate the vanilla per-enemy no-damage block (the one followed
    /// by the loop's <c>PopExecutionFlow</c>). The inserted post-loop copy is
    /// followed by the BattleRewards assignment instead, so this returns -1
    /// once patched.</summary>
    private static int FindBugBlock(UAsset asset, IReadOnlyList<KismetExpression> stmts)
    {
        for (int i = 0; i + BlockLength < stmts.Count; i++)
        {
            if (!IsNoDamageBlock(asset, stmts, i, requireCall: true)) continue;
            if (stmts[i + BlockLength] is EX_PopExecutionFlow) return i;
        }
        return -1;
    }

    private static bool IsNoDamageBlock(UAsset asset, IReadOnlyList<KismetExpression> stmts,
        int i, bool requireCall)
    {
        if (stmts[i] is not EX_LetBool lb) return false;
        if (PartyFiveKit.FieldName(TargetPtr(lb.VariableExpression)) != NoDamageLocal) return false;
        if (requireCall)
        {
            if (lb.AssignmentExpression is not EX_LocalVirtualFunction call
                || call.VirtualFunctionName.ToString() != NoDamageCall)
                return false;
        }
        else if (lb.AssignmentExpression is not EX_False)
        {
            return false;
        }

        if (stmts[i + 1] is not EX_Let conv
            || PartyFiveKit.FieldName(conv.Value) != "CallFunc_Conv_IntToDouble_ReturnValue")
            return false;
        if (!ContainsCallNamed(asset, stmts[i + 2], "GetDataTableRowFromName")
            || !ContainsNameConst(stmts[i + 2], BonusRow))
            return false;
        if (stmts[i + 4] is not EX_Let select
            || !ContainsCallNamed(asset, select.Expression, "SelectFloat")
            || !ContainsLocalVar(select.Expression, NoDamageLocal))
            return false;
        if (stmts[i + 7] is not EX_Let trunc
            || PartyFiveKit.FieldName(trunc.Value) != "CallFunc_FTrunc_ReturnValue")
            return false;
        if (stmts[i + 8] is not EX_Let assign
            || PartyFiveKit.FieldName(assign.Value) != ExperienceLocal
            || assign.Expression is not EX_LocalVariable lv
            || PartyFiveKit.FieldName(lv.Variable) != "CallFunc_FTrunc_ReturnValue")
            return false;
        return true;
    }

    private static bool IsPatched(UAsset asset, IReadOnlyList<KismetExpression> stmts)
    {
        int real = 0, neutral = 0;
        for (int i = 0; i + BlockLength <= stmts.Count; i++)
        {
            if (IsNoDamageBlock(asset, stmts, i, requireCall: true)) real++;
            else if (IsNoDamageBlock(asset, stmts, i, requireCall: false)) neutral++;
        }
        if (real != 1 || neutral != 1) return false;
        // The original (neutral) block must still sit before the loop pop;
        // the real block must sit before the BattleRewards field copy.
        bool realBeforeRewards = false, neutralFollowedByPop = false;
        for (int i = 0; i + BlockLength < stmts.Count; i++)
        {
            if (IsNoDamageBlock(asset, stmts, i, requireCall: false)
                && stmts[i + BlockLength] is EX_PopExecutionFlow)
                neutralFollowedByPop = true;
            if (IsNoDamageBlock(asset, stmts, i, requireCall: true)
                && i + BlockLength < stmts.Count
                && stmts[i + BlockLength] is EX_Let next
                && PartyFiveKit.FieldName(next.Value)?.StartsWith("ExperienceGained_", StringComparison.Ordinal) == true)
                realBeforeRewards = true;
        }
        return realBeforeRewards && neutralFollowedByPop;
    }

    private static int FindBattleRewardsLet(IReadOnlyList<KismetExpression> stmts, int blockStart)
    {
        for (int i = 0; i < stmts.Count; i++)
        {
            if (i >= blockStart && i < blockStart + BlockLength) continue;
            if (stmts[i] is EX_Let let
                && PartyFiveKit.FieldName(let.Value)?.StartsWith("ExperienceGained_", StringComparison.Ordinal) == true
                && let.Expression is EX_LocalVariable lv
                && PartyFiveKit.FieldName(lv.Variable) == ExperienceLocal)
                return i;
        }
        return -1;
    }

    private static KismetPropertyPointer? TargetPtr(KismetExpression? e) => e switch
    {
        EX_LocalVariable lv => lv.Variable,
        _ => null,
    };

    private static bool ContainsCallNamed(UAsset asset, KismetExpression expr, string name)
    {
        bool found = false;
        MayhemFixKit.Walk(new[] { expr }, e =>
        {
            switch (e)
            {
                case EX_LocalVirtualFunction lvf when lvf.VirtualFunctionName.ToString() == name:
                case EX_VirtualFunction vf when vf.VirtualFunctionName.ToString() == name:
                    found = true;
                    break;
                case EX_FinalFunction ff when ff.StackNode is { } sn
                    && sn.IsImport() && sn.ToImport(asset).ObjectName.ToString() == name:
                case EX_CallMath cm when cm.StackNode is { } sn2
                    && sn2.IsImport() && sn2.ToImport(asset).ObjectName.ToString() == name:
                    found = true;
                    break;
            }
        });
        return found;
    }

    private static bool ContainsNameConst(KismetExpression expr, string value)
    {
        bool found = false;
        MayhemFixKit.Walk(new[] { expr }, e =>
        {
            if (e is EX_NameConst nc && nc.Value.ToString() == value) found = true;
        });
        return found;
    }

    private static bool ContainsLocalVar(KismetExpression expr, string name)
    {
        bool found = false;
        MayhemFixKit.Walk(new[] { expr }, e =>
        {
            if (e is EX_LocalVariable lv && PartyFiveKit.FieldName(lv.Variable) == name) found = true;
        });
        return found;
    }

    private static bool Verify(string path)
    {
        try
        {
            var map = DataTableEditor.Mappings;
            var asset = map != null
                ? new UAsset(path, EngineVersion.VER_UE5_4, map)
                : new UAsset(path, EngineVersion.VER_UE5_4);
            var fn = asset.Exports.OfType<FunctionExport>()
                .FirstOrDefault(f => f.ObjectName.ToString() == FunctionName);
            if (fn?.ScriptBytecode is null) return false;
            var stmts = fn.ScriptBytecode.ToList();
            if (!IsPatched(asset, stmts)) return false;
            try { PartyFiveKit.VerifyJumps(asset, fn); }
            catch { return false; }
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string Stage(string modDir)
    {
        var existing = FileCopy.FindUnder(modDir, AssetStem + ".uasset");
        if (existing is not null) return existing;

        string? src = FileCopy.FindUnder(
            Path.Combine(EditorPaths.RepoRoot, "work", "party5", "vanilla"),
            AssetStem + ".uasset");
        src ??= FileCopy.FindTablesAsset(AssetStem + ".uasset");
        if (src is null)
        {
            var dir = Path.Combine(EditorPaths.RepoRoot, "work", "tables", "battle_xp");
            Directory.CreateDirectory(dir);
            using (Packer.DonorExtract.SuspendMods())
                new Retoc().ToLegacy(dir, AssetStem);
            src = FileCopy.FindUnder(dir, AssetStem + ".uasset")
                ?? throw new FileNotFoundException($"[battle-xp] {AssetStem}.uasset not found");
        }

        var idx = src.IndexOf("Sandfall", StringComparison.Ordinal);
        if (idx < 0) throw new InvalidDataException($"[battle-xp] source {src} is not under Sandfall/");
        var dest = Path.Combine(modDir, src[idx..]);
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        FileCopy.AssetPair(src, dest);
        return dest;
    }
}
