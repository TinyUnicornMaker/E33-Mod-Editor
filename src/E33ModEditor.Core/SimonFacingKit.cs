using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.Kismet.Bytecode;
using UAssetAPI.Kismet.Bytecode.Expressions;
using UAssetAPI.UnrealTypes;

namespace E33ModEditor.Core;

/// <summary>
/// Simon (BP_EnemyBattle_Simon, inherited by _Phase2 and _ALPHA): aim his
/// per-move target at the middle of the party instead of a random flank.
///
/// <para>Vanilla picks <c>AcquireTargetRandomHero</c> for skills 1/2/3/4/6.
/// With the five-member formation the random pick can be either flank, so
/// Simon turns sharply between moves (reported as "facing the wrong way").
/// Replace those calls with the base-class <c>AcquireTargetMiddleHero</c>.</para>
///
/// <para>It is essential to use an <c>AcquireTarget*</c> helper rather than
/// <c>GetMiddleHeroForFeedback</c>: the Acquire* functions run
/// <c>Acquire Targets</c>, which updates <c>TargetedCharacters</c> /
/// <c>TargetedCharacter</c>, notifies the battle manager defense controls and
/// the reaction system. Pointing the call at the pure feedback helper skips
/// those side effects, leaving the spawned sequences and <c>PerformStandardHit</c>
/// aimed at the previous target (wrong facing, wrong hit target and broken
/// camera/target state).</para>
///
/// <para>LifeTaker keeps its <c>AcquireTargetWithHigherHealth</c> call: its
/// target selection is part of the mechanic and the call's <c>Acquire
/// Targets</c> side effects must stay. The <c>StartMoveToControlledBySequence</c>
/// distances are also left at their vanilla values — the authored attack
/// sequences and cameras expect Simon at those stand-off distances; pushing
/// him farther back in phase 2+ made the camera clip through the arena.</para>
///
/// <para>Both phase and Star Simon inherit this blueprint, so the fix applies
/// to all variants.</para>
/// </summary>
public static class SimonFacingKit
{
    public const string BpStem = "BP_EnemyBattle_Simon";
    public const string BpRelDir =
        "Sandfall/Content/Characters/Enemies/HumanEnnemies/Simon";

    public static int Apply(string modDir, Action<string>? log = null)
    {
        var src = FileCopy.FindTablesAsset(BpStem + ".uasset");
        if (src is null)
        {
            log?.Invoke($"[simon-facing] source extract missing ({BpStem}.uasset); skipped");
            return 0;
        }

        var dest = Path.Combine(modDir, BpRelDir, BpStem + ".uasset");
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        FileCopy.AssetPair(src, dest);

        var map = DataTableEditor.Mappings;
        var asset = map != null
            ? new UAsset(dest, EngineVersion.VER_UE5_4, map)
            : new UAsset(dest, EngineVersion.VER_UE5_4);

        int centred = 0, skipped = 0;
        var middleName = FName.FromString(asset, "AcquireTargetMiddleHero");
        var touched = new List<(FunctionExport Fn, List<uint> OldStarts)>();
        foreach (var fn in asset.Exports.OfType<FunctionExport>())
        {
            if (fn.ScriptBytecode is null) continue;

            var oldStarts = PartyFiveKit.StatementStarts(asset, fn.ScriptBytecode);
            bool changed = false;

            MayhemFixKit.Walk(fn.ScriptBytecode, e =>
            {
                if (e is not EX_VirtualFunction call) return;
                if (call.VirtualFunctionName.ToString() != "AcquireTargetRandomHero") return;

                // One Out param, same as AcquireTargetRandomHero. The middle
                // helper also takes a leading bool (fall back to a random alive
                // hero when the middle spot is dead), so insert it explicitly.
                if (call.Parameters is not { Length: 1 })
                {
                    skipped++;
                    return;
                }

                call.VirtualFunctionName = middleName;
                call.Parameters = new KismetExpression[]
                {
                    new EX_True(),
                    call.Parameters[0],
                };
                centred++;
                changed = true;
            });

            if (changed) touched.Add((fn, oldStarts));
        }

        if (centred == 0)
        {
            log?.Invoke($"[simon-facing] {BpStem}: no vanilla random-target calls found; skipped");
            return 0;
        }

        foreach (var (fn, oldStarts) in touched)
        {
            // Adding the bool parameter changes the call statement size, so
            // every flow offset (including LatentActionInfo skip offsets) and
            // every event-thunk ubergraph entry after it must be remapped
            // before the asset is serialized.
            PartyFiveKit.RemapFlowOffsets(asset, fn, oldStarts);
            RemapThunkEntries(asset, fn, oldStarts);
            MayhemFixKit.RecalcContextSkips(asset, fn);
            PartyFiveKit.VerifyJumps(asset, fn);
        }
        asset.Write(dest);

        var detail = $"{centred} target call(s) centred";
        if (skipped > 0) detail += $", {skipped} call(s) left vanilla (unknown shape)";
        log?.Invoke($"[simon-facing] {BpStem}: {detail}");
        return centred;
    }

    /// <summary>Update the event thunks in sibling functions that carry an
    /// absolute ubergraph entry-point IntConst, after <paramref name="uber"/>
    /// has been resized.</summary>
    private static void RemapThunkEntries(UAsset asset, FunctionExport uber, List<uint> oldStarts)
    {
        var curStarts = PartyFiveKit.StatementStarts(asset, uber.ScriptBytecode!);
        var startSet = new HashSet<uint>(curStarts);
        uint Map(uint target)
        {
            int idx = 0;
            for (int i = 0; i < oldStarts.Count; i++)
            {
                if (oldStarts[i] <= target) idx = i;
                else break;
            }
            idx = Math.Min(idx, curStarts.Count - 1);
            return curStarts[idx] + (target - oldStarts[idx]);
        }

        int uberExportIndex = asset.Exports.IndexOf(uber) + 1;
        foreach (var fn in asset.Exports.OfType<FunctionExport>())
        {
            if (ReferenceEquals(fn, uber) || fn.ScriptBytecode is null) continue;
            foreach (var st in fn.ScriptBytecode)
            {
                if (st is not EX_LocalFinalFunction lf
                    || lf.StackNode is null
                    || !lf.StackNode.IsExport()
                    || lf.StackNode.Index != uberExportIndex
                    || lf.Parameters is not { Length: 1 } ps
                    || ps[0] is not EX_IntConst ic)
                    continue;
                if (ic.Value < 0 || !oldStarts.Contains((uint)ic.Value))
                    throw new InvalidDataException(
                        $"{fn.ObjectName}: unexpected ubergraph entry {ic.Value}");
                uint mapped = Map((uint)ic.Value);
                if (!startSet.Contains(mapped))
                    throw new InvalidDataException(
                        $"{fn.ObjectName}: remapped ubergraph entry {mapped} is not a statement start");
                ic.Value = (int)mapped;
            }
        }
    }
}
