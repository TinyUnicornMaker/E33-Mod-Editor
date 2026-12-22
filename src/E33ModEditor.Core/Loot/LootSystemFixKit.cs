using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.Kismet.Bytecode;
using UAssetAPI.Kismet.Bytecode.Expressions;
using UAssetAPI.UnrealTypes;

namespace E33ModEditor.Core.Loot;

/// <summary>
/// Fixes the weighted-entry loop in <c>BP_LootSystemComponent.RollLootTableSection</c>.
/// Vanilla only uses single-entry weight-1 sections, so the original loop was never
/// exercised with weights above 1. Its loop adds an entry's weight only while
/// <c>currentWeight &lt; weightRoll</c> and selects the entry on the next iteration
/// when that comparison is false; the final entry can be added and then the loop can
/// exit without selecting any entry, producing an empty drop. The sea-chest row is
/// the first weighted section in the pack (105 T4 pictos plus weight-105 Lumina and
/// catalyst buckets), so the missing selection showed up as empty sea chests.
/// <para>
/// The patched loop computes <c>newWeight = currentWeight + entry.Weight</c> and
/// selects the entry when <c>weightRoll &lt; newWeight</c>, otherwise carries
/// <c>newWeight</c> to the next iteration.
/// </para>
/// </summary>
public static class LootSystemFixKit
{
    public const string AssetStem = "BP_LootSystemComponent";
    public const string FunctionName = "RollLootTableSection";

    public static int Apply(string modDir)
    {
        var src = SourcePath();
        var staged = CopyIntoMod(src, modDir);
        var asset = Open(staged);
        var fn = Fn(asset);
        var stmts = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException(FunctionName + " has no bytecode");
        if (HasPatchedSelection(asset, fn))
        {
            PartyFiveKit.VerifyJumps(asset, fn);
            return 0;
        }

        var oldStarts = PartyFiveKit.StatementStarts(asset, stmts);
        int lessIdx = -1;
        for (int i = 0; i + 5 < stmts.Count; i++)
        {
            if (stmts[i] is not EX_LetBool lb
                || !IsLocal(lb.VariableExpression, "CallFunc_Less_IntInt_ReturnValue_2")
                || lb.AssignmentExpression is not EX_CallMath cm
                || !IsMathCall(asset, cm, "Less_IntInt")
                || cm.Parameters is not { Length: 2 }
                || !IsLocal(cm.Parameters[0], "local_currentWeight")
                || !IsLocal(cm.Parameters[1], "local_weightRoll"))
                continue;
            if (stmts[i + 1] is not EX_JumpIfNot jn
                || !IsLocal(jn.BooleanExpression, "CallFunc_Less_IntInt_ReturnValue_2"))
                continue;
            if (stmts[i + 2] is not EX_Context ctx || !IsArrayGet(asset, ctx))
                continue;
            if (stmts[i + 3] is not EX_Let add
                || PtrName(add.Value) != "CallFunc_Add_IntInt_ReturnValue_2"
                || add.Expression is not EX_CallMath addCall
                || !IsMathCall(asset, addCall, "Add_IntInt"))
                continue;
            if (stmts[i + 4] is not EX_Let setWeight
                || PtrName(setWeight.Value) != "local_currentWeight"
                || !IsLocal(setWeight.Expression, "CallFunc_Add_IntInt_ReturnValue_2"))
                continue;
            if (stmts[i + 5] is not EX_PopExecutionFlow)
                continue;
            if (lessIdx >= 0)
                throw new InvalidDataException(FunctionName + ": multiple weighted-selection blocks found");
            lessIdx = i;
        }
        if (lessIdx < 0)
            throw new InvalidDataException(FunctionName + ": weighted-selection block not found");

        var lessStmt = (EX_LetBool)stmts[lessIdx];
        var jumpStmt = (EX_JumpIfNot)stmts[lessIdx + 1];
        var getStmt = stmts[lessIdx + 2];
        var addStmt = (EX_Let)stmts[lessIdx + 3];
        var setWeightStmt = stmts[lessIdx + 4];
        var popStmt = stmts[lessIdx + 5];

        var oldCall = (EX_CallMath)lessStmt.AssignmentExpression;
        var weightRoll = MayhemFixKit.CloneKismet(oldCall.Parameters[1]);
        var addResultPtr = addStmt.Value;
        lessStmt.AssignmentExpression = new EX_CallMath
        {
            StackNode = LuneSkillsKit.EnsureKismetMathFn(asset, "LessEqual_IntInt"),
            Parameters = new KismetExpression[]
            {
                new EX_LocalVariable { Variable = addResultPtr },
                weightRoll,
            },
        };

        // Same statement count (6), reordered so the entry is fetched and the
        // candidate cumulative weight is computed before the comparison:
        //   entry = LootEntries[index]
        //   newWeight = currentWeight + entry.Weight
        //   continue = newWeight <= weightRoll
        //   if (!continue) goto select_entry
        //   currentWeight = newWeight
        //   continue loop
        stmts[lessIdx] = getStmt;
        stmts[lessIdx + 1] = addStmt;
        stmts[lessIdx + 2] = lessStmt;
        stmts[lessIdx + 3] = jumpStmt;
        stmts[lessIdx + 4] = setWeightStmt;
        stmts[lessIdx + 5] = popStmt;
        fn.ScriptBytecode = stmts.ToArray();

        PartyFiveKit.RemapFlowOffsets(asset, fn, oldStarts);
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
        asset.Write(staged);

        if (!IsPatched(modDir))
            throw new InvalidDataException(AssetStem + ": weighted-roll patch verification failed");
        return 1;
    }

    public static bool IsPatched(string modDir)
    {
        var staged = FileCopy.FindUnder(modDir, AssetStem + ".uasset");
        if (staged is null) return false;
        try
        {
            var asset = Open(staged);
            var fn = Fn(asset);
            PartyFiveKit.VerifyJumps(asset, fn);
            return HasPatchedSelection(asset, fn);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("[loot-roll-fix] verify: " + ex.GetType().Name + ": " + ex.Message);
            return false;
        }
    }

    private static bool HasPatchedSelection(UAsset asset, FunctionExport fn)
    {
        if (fn.ScriptBytecode is null) return false;
        int hits = 0;
        foreach (var st in fn.ScriptBytecode)
        {
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_LetBool lb
                    && IsLocal(lb.VariableExpression, "CallFunc_Less_IntInt_ReturnValue_2")
                    && lb.AssignmentExpression is EX_CallMath cm
                    && IsMathCall(asset, cm, "LessEqual_IntInt")
                    && cm.Parameters is { Length: 2 }
                    && IsLocal(cm.Parameters[0], "CallFunc_Add_IntInt_ReturnValue_2")
                    && IsLocal(cm.Parameters[1], "local_weightRoll"))
                    hits++;
            });
        }
        return hits == 1;
    }

    private static string SourcePath()
    {
        var src = FileCopy.FindTablesAsset(AssetStem + ".uasset");
        if (src is not null) return src;
        using (E33ModEditor.Core.Packer.DonorExtract.SuspendMods())
        {
            var dir = Path.Combine(EditorPaths.RepoRoot, "work", "tables", AssetStem);
            Directory.CreateDirectory(dir);
            new Retoc().ToLegacy(dir, AssetStem);
        }
        return FileCopy.FindTablesAsset(AssetStem + ".uasset")
            ?? throw new FileNotFoundException(AssetStem + ".uasset");
    }

    private static string CopyIntoMod(string srcUasset, string modDir)
    {
        var idx = srcUasset.IndexOf("Sandfall", StringComparison.Ordinal);
        var dest = idx >= 0
            ? Path.Combine(modDir, srcUasset[idx..])
            : Path.Combine(modDir, Path.GetFileName(srcUasset));
        FileCopy.AssetPair(srcUasset, dest);
        return dest;
    }

    private static UAsset Open(string path)
    {
        var map = DataTableEditor.Mappings;
        return map is not null
            ? new UAsset(path, EngineVersion.VER_UE5_4, map)
            : new UAsset(path, EngineVersion.VER_UE5_4);
    }

    private static FunctionExport Fn(UAsset asset) =>
        asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == FunctionName)
        ?? throw new InvalidDataException(FunctionName + " not found in " + AssetStem);

    private static string PtrName(KismetPropertyPointer? p) =>
        p?.New?.Path is { Length: > 0 } path ? path[0].ToString() : "";

    private static string LocalName(KismetExpression? e) =>
        e is EX_LocalVariable lv ? PtrName(lv.Variable) : "";

    private static bool IsLocal(KismetExpression? e, string name) =>
        LocalName(e) == name;

    private static bool IsMathCall(UAsset asset, EX_CallMath cm, string name) =>
        cm.StackNode.IsImport()
        && cm.StackNode.ToImport(asset).ObjectName.ToString() == name;

    private static bool IsArrayGet(UAsset asset, EX_Context ctx) =>
        ctx.ContextExpression is EX_FinalFunction ff
        && ff.StackNode.IsImport()
        && ff.StackNode.ToImport(asset).ObjectName.ToString() == "Array_Get";
}
