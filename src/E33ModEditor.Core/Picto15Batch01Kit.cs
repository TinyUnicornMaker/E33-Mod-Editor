using Newtonsoft.Json.Linq;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.FieldTypes;
using UAssetAPI.Kismet.Bytecode;
using UAssetAPI.Kismet.Bytecode.Expressions;
using UAssetAPI.PropertyTypes.Objects;
using UAssetAPI.PropertyTypes.Structs;
using UAssetAPI.UnrealTypes;

namespace E33ModEditor.Core;

/// <summary>
/// 1.5 Update Batch 01 — Mark core (9 rows / 5 families).
/// All effects are real Blueprint clones of vanilla Mark / heal / on-damage
/// passives; no new source assets or placeholder effects.
/// </summary>
public static class Picto15Batch01Kit
{
    public const string BatchName = "1.5 Batch 01 — Mark core";

    /// <summary>
    /// Marked For Healing is wearer-scoped: heals received by the wearer are
    /// doubled, and the wearer is Marked when a successful heal with
    /// EHealReason == 1 lands on them. It is not a party-wide heal amplifier;
    /// regen/other heal reasons and blocked/overheal events follow the vanilla
    /// OnCharacterHealSuccessful dispatch.
    /// </summary>
    private const string MarkedForHealingDescription =
        "Doubles healing received. Being healed applies Mark to you.";

    public static readonly Pictos15Support.PictoSpec[] Specs =
    {
        new("OnTarget1", "On Target I",
            "Deal 5% more damage to Marked targets and 5% less damage to unmarked targets.",
            5, 1, new[] { "Mark", "Damage" }, "BP_LU_25PercentMoreDamageOnBurnEnemies"),
        new("OnTarget2", "On Target II",
            "Deal 10% more damage to Marked targets and 10% less damage to unmarked targets.",
            10, 2, new[] { "Mark", "Damage" }, "BP_LU_25PercentMoreDamageOnBurnEnemies"),
        new("OnTarget3", "On Target III",
            "Deal 15% more damage to Marked targets and 15% less damage to unmarked targets.",
            15, 3, new[] { "Mark", "Damage" }, "BP_LU_25PercentMoreDamageOnBurnEnemies"),

        new("MarkedForHealing", "Marked For Healing",
            MarkedForHealingDescription,
            3, 1, new[] { "Mark", "Heal", "StatusEffects" }, "BP_LU_EffectiveHeal"),

        new("MarkingDance", "Marking Dance",
            "Base Attacks do not remove Mark.",
            5, 2, new[] { "Mark", "BaseAttack" }, "BP_LU_SecondHitDontConsumeMark"),

        new("MarkingStrikes1", "Marking Strikes I",
            "Base Attacks have a 1% chance to apply Mark.",
            3, 1, new[] { "Mark", "BaseAttack", "Luck", "StatusEffects" }, "BP_LU_FreeAimShotEffectParent"),
        new("MarkingStrikes2", "Marking Strikes II",
            "Base Attacks have a 2% chance to apply Mark.",
            5, 2, new[] { "Mark", "BaseAttack", "Luck", "StatusEffects" }, "BP_LU_FreeAimShotEffectParent"),
        new("MarkingStrikes3", "Marking Strikes III",
            "Base Attacks have a 3% chance to apply Mark.",
            10, 3, new[] { "Mark", "BaseAttack", "Luck", "StatusEffects" }, "BP_LU_FreeAimShotEffectParent"),

        new("LucklessMark", "Luckless Mark",
            "All damage has a chance to apply Mark equal to 11% minus your Critical Rate (minimum 0%).",
            11, 1, new[] { "Mark", "Luck" }, "BP_LU_FreeAimShotEffectParent"),
    };

    public static readonly string[] Parked = Array.Empty<string>();

    public static IEnumerable<(string Id, string DisplayName)> CreatedPictos =>
        Specs.Select(s => (s.Id, s.DisplayName));

    private const string CompanionStem = "BP_LU_MarkedForHealing_Mark";
    private const string OnTargetDonor = "BP_LU_25PercentMoreDamageOnBurnEnemies";
    private const string SecondHitDonor = "BP_LU_SecondHitDontConsumeMark";
    private const string FreeAimParentDonor = "BP_LU_FreeAimShotEffectParent";
    private const string EffectiveHealDonor = "BP_LU_EffectiveHeal";
    private const string AcceleratorHealDonor = "BP_LU_AcceleratorHeal";
    private const string MarkedClass = "BP_BattleBuff_Marked";
    private const string MarkedPath = "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Marked";

    // ───────────────────────────── Apply ─────────────────────────────

    public static int Apply(string modDir)
    {
        int n = 0;

        // On Target I / II / III (+X% vs Marked, -X% vs unmarked).
        // Each tier is a type-2 direct multiplier modifier, so wearing multiple
        // tiers stacks multiplicatively through the vanilla damage-modifier
        // pipeline (1.05^2 etc.), not as an additive percentage.
        foreach (var spec in Specs.Where(s => s.Id.StartsWith("OnTarget", StringComparison.Ordinal)))
        {
            var id = spec.Id;
            var pct = id switch { "OnTarget1" => 0.05, "OnTarget2" => 0.10, _ => 0.15 };
            var markedKey = id + "_MarkedDamageMultiplier";
            var unmarkedKey = id + "_UnmarkedDamageMultiplier";
            var specLocal = spec with
            {
                SourceBp = OnTargetDonor,
                SourceBpPath = FileCopy.FindTablesAsset(OnTargetDonor + ".uasset"),
            };
            Pictos15Support.Create(modDir, specLocal,
                patchBp: asset => PatchOnTarget(asset, id, markedKey, unmarkedKey),
                replacements: new[]
                {
                    ("BurnAffinity_DamageIncrease", markedKey),
                    ("BP_BattleBuff_Burn", MarkedClass),
                });
            n++;
        }

        // Marked For Healing: EffectiveHeal doubles heals received; a cloned
        // AcceleratorHeal (retargeted to Marked) marks the wearer when healed.
        {
            var spec = Specs.First(s => s.Id == "MarkedForHealing");
            var healKey = "MarkedForHealing_HealMultiplier";
            Pictos15Support.Create(modDir, spec with
            {
                SourceBp = EffectiveHealDonor,
                SourceBpPath = FileCopy.FindTablesAsset(EffectiveHealDonor + ".uasset"),
            }, replacements: new[]
            {
                ("EffectiveHeal_HealMultiplier", healKey),
                ("EffectiveHeal", "MarkedForHealing"),
            });

            // Companion BP (Mark application on heal received).
            var companionDest = Path.Combine(modDir, Pictos15Support.PassiveDir, CompanionStem + ".uasset");
            CloneBlueprint(modDir, AcceleratorHealDonor, CompanionStem,
                replacements: new[]
                {
                    ("/Game/Gameplay/Buffs/ParentClasses/BP_BattleBuff_Speed", MarkedPath),
                    ("BP_BattleBuff_Speed", MarkedClass),
                },
                patch: asset =>
                {
                    PatchHealMarksWearer(asset);
                    Pictos15Support.RetargetCdoDisplay(asset, "MarkedForHealing",
                        "Marked For Healing", MarkedForHealingDescription);
                });

            // Passive row lists both BPs.
            var pePath = PictosCreateKit.FindAsset(modDir, "DT_PassiveEffects.uasset")
                ?? throw new FileNotFoundException("DT_PassiveEffects");
            var pe = new DataTableEditor(pePath);
            if (!pe.TryGetRow("MarkedForHealing", out var row))
                throw new InvalidDataException("MarkedForHealing passive row missing");
            Pictos15Support.SetBattleBuffs(pe, row, new[]
            {
                ($"{Pictos15Support.PassiveGameDir}/BP_LU_MarkedForHealing", "BP_LU_MarkedForHealing_C"),
                ($"{Pictos15Support.PassiveGameDir}/{CompanionStem}", CompanionStem + "_C"),
            });
            pe.Save(pePath);
            n++;
        }

        // Marking Dance: clone SecondHitDontConsumeMark and gate on BaseAttack (4)
        // while making SetIgnoreMarkedRemoval unconditional for every hit.
        {
            var spec = Specs.First(s => s.Id == "MarkingDance");
            Pictos15Support.Create(modDir, spec with
            {
                SourceBp = SecondHitDonor,
                SourceBpPath = FileCopy.FindTablesAsset(SecondHitDonor + ".uasset"),
            }, patchBp: PatchMarkingDance);
            n++;
        }

        // Marking Strikes I/II/III: clone the generic FreeAim shot effect parent
        // (chance roll + buff application) and switch it to BaseAttack (4).
        // The roll runs per BaseAttack damage event, i.e. once per hit of a
        // multi-hit Base Attack, not once per attack action.
        foreach (var spec in Specs.Where(s => s.Id.StartsWith("MarkingStrikes", StringComparison.Ordinal)))
        {
            var chance = spec.Id switch { "MarkingStrikes1" => 1.0, "MarkingStrikes2" => 2.0, _ => 3.0 };
            Pictos15Support.Create(modDir, spec with
            {
                SourceBp = FreeAimParentDonor,
                SourceBpPath = FileCopy.FindTablesAsset(FreeAimParentDonor + ".uasset"),
            }, patchBp: asset => PatchMarkingStrikes(asset, chance));
            n++;
        }

        // Luckless Mark: clone the same generic shot effect and replace its
        // static chance with clamp(11 - CritRate, 0, 100) compared with strict
        // <, accepting all non-null damage reasons except Lumina-triggered
        // strikes (reason 6), which prevents loops with Batch02 Lightning Mark.
        {
            var spec = Specs.First(s => s.Id == "LucklessMark");
            Pictos15Support.Create(modDir, spec with
            {
                SourceBp = FreeAimParentDonor,
                SourceBpPath = FileCopy.FindTablesAsset(FreeAimParentDonor + ".uasset"),
            }, patchBp: PatchLucklessMark);
            n++;
        }

        AddBalancingRows(modDir);
        return n;
    }

    // ───────────────────────────── patches ─────────────────────────────

    private static void PatchOnTarget(UAsset asset, string id, string markedKey, string unmarkedKey)
    {
        var fn = Fn(asset, "ProcessDealtRawDamages");
        var stmts = (fn.ScriptBytecode ?? throw new InvalidDataException("OnTarget: no bytecode")).ToList();

        // Direct multiplier (serialized type 2) instead of additive type 3.
        int typePatches = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_Let let
                    && PartyFiveKit.FieldName(let.Value)?.StartsWith("Type_", StringComparison.Ordinal) == true
                    && let.Expression is EX_ByteConst bc && bc.Value == 3)
                {
                    bc.Value = 2;
                    typePatches++;
                }
            });
        if (typePatches != 1)
            throw new InvalidDataException($"OnTarget: expected 1 modifier type byte, patched {typePatches}");

        int addIdx = FindStmtWithVirtFn(asset, stmts, "AddDamageModifier");
        if (addIdx < 5)
            throw new InvalidDataException("OnTarget: FDamageModifier block not found");
        int blockStart = addIdx - 5;
        // Guard the expected block shape (read row, type, value, affects, reason, Add).
        if (stmts[blockStart] is not EX_Context rowCtx
            || !WalkHasFn(asset, rowCtx, "GetDataTableRowFromName"))
            throw new InvalidDataException("OnTarget: unexpected modifier block start");

        int notifyIdx = addIdx + 1;
        bool hasNotify = notifyIdx < stmts.Count
            && WalkHasFn(asset, stmts[notifyIdx], "NotifyLuminaPassiveEffectBuff");
        int elseIdx = -1;
        for (int i = 0; i < stmts.Count; i++)
        {
            if (stmts[i] is EX_LetBool lb && lb.AssignmentExpression is EX_False
                && lb.VariableExpression is EX_LocalOutVariable lov
                && PartyFiveKit.FieldName(lov.Variable) == "Out")
            {
                elseIdx = i;
                break;
            }
        }
        if (elseIdx < 0)
            throw new InvalidDataException("OnTarget: else/Out=false statement not found");

        var inserted = new List<KismetExpression>();
        for (int i = blockStart; i <= addIdx; i++)
            inserted.Add(MayhemFixKit.CloneKismet(stmts[i]));
        if (hasNotify) inserted.Add(MayhemFixKit.CloneKismet(stmts[notifyIdx]));

        // Rewrite the row key in the cloned block to the unmarked key.
        bool keyPatched = false;
        MayhemFixKit.Walk(inserted, e =>
        {
            if (e is EX_NameConst nc && nc.Value.ToString() == markedKey)
            {
                nc.Value = FName.FromString(asset, unmarkedKey);
                keyPatched = true;
            }
        });
        if (!keyPatched)
            throw new InvalidDataException("OnTarget: cloned modifier row key not found");

        var oldStarts = PartyFiveKit.StatementStarts(asset, fn.ScriptBytecode!);
        uint insertedBlockOffset = oldStarts[elseIdx];
        uint insertedSize = (uint)inserted.Sum(x => x.GetSize(asset));
        stmts.InsertRange(elseIdx, inserted);
        fn.ScriptBytecode = stmts.ToArray();
        PartyFiveKit.RemapOffsetsForInsertion(asset, fn, oldStarts, elseIdx, insertedSize, inserted.Count);
        // RemapOffsetsForInsertion moves the old HasBuff jump to Out=false
        // (the statement that used to be at the insertion point). The unmarked
        // branch must instead enter the inserted modifier block.
        int redirects = 0;
        foreach (var st in fn.ScriptBytecode)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_JumpIfNot jn
                    && jn.BooleanExpression is EX_LocalVariable lv
                    && PartyFiveKit.FieldName(lv.Variable) == "CallFunc_HasBuffOfClass_ReturnValue")
                {
                    jn.CodeOffset = insertedBlockOffset;
                    redirects++;
                }
            });
        if (redirects != 1)
            throw new InvalidDataException($"OnTarget: expected 1 HasBuff jump, redirected {redirects}");
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
        Console.WriteLine($"[batch01] {id}: Marked x{markedKey} / Unmarked x{unmarkedKey}");
    }

    private static void PatchMarkingDance(UAsset asset)
    {
        var fn = Fn(asset, "ProcessDealtRawDamages");
        var stmts = (fn.ScriptBytecode ?? throw new InvalidDataException("MarkingDance: no bytecode")).ToList();

        // Gate: DamageReason == 1 (SkillCast) -> 4 (Base Attack).
        int reasonPatches = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_CallMath cm
                    && ImportName(asset, cm.StackNode) == "EqualEqual_ByteByte"
                    && cm.Parameters is { Length: 2 }
                    && cm.Parameters[1] is EX_ByteConst bc && bc.Value == 1)
                {
                    bc.Value = 4;
                    reasonPatches++;
                }
            });
        if (reasonPatches != 1)
            throw new InvalidDataException($"MarkingDance: expected 1 damage reason gate, patched {reasonPatches}");

        int gateIdx = -1;
        for (int i = 0; i < stmts.Count; i++)
            if (stmts[i] is EX_JumpIfNot jn
                && jn.BooleanExpression is EX_LocalVariable lv
                && PartyFiveKit.FieldName(lv.Variable) == "CallFunc_BooleanAND_ReturnValue")
            {
                gateIdx = i;
                break;
            }
        int setIgnoreIdx = FindStmtWithVirtFn(asset, stmts, "SetIgnoreMarkedRemoval");
        int notifyIdx = FindStmtWithVirtFn(asset, stmts, "NotifyLuminaPassiveEffectBuff");
        int returnIdx = -1, endIdx = -1;
        for (int i = stmts.Count - 1; i >= 0; i--)
        {
            if (returnIdx < 0 && stmts[i] is EX_Return) returnIdx = i;
            if (endIdx < 0 && stmts[i] is EX_EndOfScript) endIdx = i;
        }
        if (gateIdx < 0 || setIgnoreIdx < 0 || returnIdx < 0 || endIdx < 0
            || gateIdx >= setIgnoreIdx || setIgnoreIdx >= returnIdx)
        {
            throw new InvalidDataException(
                $"MarkingDance: donor shape unexpected (gate={gateIdx}, ignore={setIgnoreIdx}, return={returnIdx})");
        }

        // The donor's HitCounter/FirstHitFrameCount/PreviousHitFrameCount and
        // GetFrameCount bookkeeping is dead once every matching BaseAttack must
        // simply call SetIgnoreMarkedRemoval. Drop the counter branches and the
        // post-notify counter updates, keeping only:
        //   source+reason gate -> SetIgnoreMarkedRemoval -> notify -> return.
        var kept = new List<KismetExpression>();
        for (int i = 0; i <= gateIdx; i++) kept.Add(stmts[i]);
        var setIgnoreStmt = stmts[setIgnoreIdx];
        kept.Add(setIgnoreStmt);
        if (notifyIdx > setIgnoreIdx && notifyIdx < returnIdx)
            kept.Add(stmts[notifyIdx]);
        var returnStmt = stmts[returnIdx];
        kept.Add(returnStmt);
        if (endIdx > returnIdx) kept.Add(stmts[endIdx]);

        fn.ScriptBytecode = kept.ToArray();
        var starts = PartyFiveKit.StatementStarts(asset, fn.ScriptBytecode);
        int newReturnIdx = kept.IndexOf(returnStmt);
        var gate = (EX_JumpIfNot)kept[gateIdx];
        gate.CodeOffset = starts[newReturnIdx];
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
        Console.WriteLine("[batch01] MarkingDance: BaseAttack gate -> SetIgnoreMarkedRemoval (bookkeeping removed)");
    }

    private static void PatchMarkingStrikes(UAsset asset, double chance)
    {
        var fn = Fn(asset, "ProcessDealtRawDamages");
        int reasons = 0;
        foreach (var st in fn.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_CallMath cm
                    && ImportName(asset, cm.StackNode) == "EqualEqual_ByteByte"
                    && cm.Parameters is { Length: 2 }
                    && cm.Parameters[1] is EX_ByteConst bc && bc.Value == 3)
                {
                    bc.Value = 4; // Base Attack
                    reasons++;
                }
            });
        if (reasons != 1)
            throw new InvalidDataException($"MarkingStrikes: expected 1 reason gate, patched {reasons}");

        SetCdoDouble(asset, "ChancePercentage", chance);
        SetCdoInt(asset, "BuffToApplyTurn", 99);
        if (GetCdoObjectClassName(asset, "BuffToApply") != MarkedClass + "_C")
            throw new InvalidDataException("MarkingStrikes: BuffToApply is not Marked");
        PartyFiveKit.VerifyJumps(asset, fn);
        Console.WriteLine($"[batch01] MarkingStrikes: BaseAttack reason, chance {chance}%");
    }

    private static void PatchLucklessMark(UAsset asset)
    {
        var fn = Fn(asset, "ProcessDealtRawDamages");
        var stmts = (fn.ScriptBytecode ?? throw new InvalidDataException("LucklessMark: no bytecode")).ToList();
        var oldStarts0 = PartyFiveKit.StatementStarts(asset, fn.ScriptBytecode!);

        // Accept non-null damage reasons (DamageReason != 0) but exclude
        // Lumina-triggered passive strikes (DamageReason == 6) so Batch02
        // Lightning Mark (also Lumina/reason 6) cannot mark -> strike -> mark
        // recursively. Normal Skill/Buff/FreeAim/Attack/Counter/Item/Gradient
        // damage still rolls.
        var notEq = LuneSkillsKit.EnsureKismetMathFn(asset, "NotEqual_ByteByte");
        var boolAnd = LuneSkillsKit.EnsureKismetMathFn(asset, "BooleanAND");
        int reasonPatches = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is not EX_LetBool lb || lb.AssignmentExpression is not EX_CallMath cm) return;
                if (ImportName(asset, cm.StackNode) != "EqualEqual_ByteByte"
                    || cm.Parameters is not { Length: 2 }
                    || cm.Parameters[1] is not EX_ByteConst bc || bc.Value != 3) return;
                cm.StackNode = notEq;
                bc.Value = 0;
                var reasonRead = MayhemFixKit.CloneKismet(cm.Parameters[0]);
                var notLumina = new EX_CallMath
                {
                    StackNode = notEq,
                    Parameters = new KismetExpression[] { reasonRead, new EX_ByteConst { Value = 6 } },
                };
                lb.AssignmentExpression = new EX_CallMath
                {
                    StackNode = boolAnd,
                    Parameters = new KismetExpression[] { cm, notLumina },
                };
                reasonPatches++;
            });
        if (reasonPatches != 1)
            throw new InvalidDataException($"LucklessMark: expected 1 reason gate, patched {reasonPatches}");

        // Local double for the wearer's crit rate.
        var critPtr = AddLocalDouble(asset, fn, "LucklessCritRate");
        var battleDamages = FindVariableExpression(asset, stmts, "BattleDamages")
            ?? throw new InvalidDataException("LucklessMark: BattleDamages parameter not found");
        var getCrit = new EX_Context
        {
            ObjectExpression = battleDamages,
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetCriticalRollToBeat"),
                Parameters = new KismetExpression[]
                {
                    new EX_LocalVariable { Variable = critPtr },
                },
            },
        };

        // Find the random roll <= ChancePercentage comparison and replace the
        // ChancePercentage operand with clamp(11 - CritRate, 0, 100). Use strict
        // Less_DoubleDouble so a 0% chance (CritRate >= 11) can never proc on a
        // 0 roll.
        var sub = LuneSkillsKit.EnsureKismetMathFn(asset, "Subtract_DoubleDouble");
        var fmax = LuneSkillsKit.EnsureKismetMathFn(asset, "FMax");
        var fmin = LuneSkillsKit.EnsureKismetMathFn(asset, "FMin");
        var less = LuneSkillsKit.EnsureKismetMathFn(asset, "Less_DoubleDouble");
        var raw = new EX_CallMath
        {
            StackNode = sub,
            Parameters = new KismetExpression[]
            {
                new EX_DoubleConst { Value = 11.0 },
                new EX_LocalVariable { Variable = critPtr },
            },
        };
        var lowClamped = new EX_CallMath
        {
            StackNode = fmax,
            Parameters = new KismetExpression[] { new EX_DoubleConst { Value = 0.0 }, raw },
        };
        var chanceExpr = new EX_CallMath
        {
            StackNode = fmin,
            Parameters = new KismetExpression[] { new EX_DoubleConst { Value = 100.0 }, lowClamped },
        };

        int compareIdx = -1;
        bool replaced = false;
        for (int i = 0; i < stmts.Count; i++)
        {
            if (stmts[i] is not EX_LetBool lb) continue;
            if (lb.AssignmentExpression is not EX_CallMath cmp
                || ImportName(asset, cmp.StackNode) != "LessEqual_DoubleDouble"
                || cmp.Parameters is not { Length: 2 }) continue;
            if (cmp.Parameters[1] is EX_InstanceVariable iv
                && PartyFiveKit.FieldName(iv.Variable) == "ChancePercentage")
            {
                cmp.StackNode = less;
                cmp.Parameters[1] = chanceExpr;
                compareIdx = i;
                replaced = true;
                break;
            }
        }
        if (!replaced || compareIdx < 0)
            throw new InvalidDataException("LucklessMark: chance comparison not found");

        // Statement 1 grew (nested AND guard) and the comparison statement was
        // resized by the clamp expression; remap existing jumps for the resizes
        // before inserting the crit-rate fetch statement.
        PartyFiveKit.RemapFlowOffsets(asset, fn, oldStarts0);
        var oldStarts1 = PartyFiveKit.StatementStarts(asset, fn.ScriptBytecode!);
        uint insertedSize = (uint)getCrit.GetSize(asset);
        stmts.Insert(compareIdx, getCrit);
        fn.ScriptBytecode = stmts.ToArray();
        PartyFiveKit.RemapOffsetsForInsertion(asset, fn, oldStarts1, compareIdx, insertedSize, 1);
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);

        // Mark lasts the vanilla default 99 turns.
        SetCdoInt(asset, "BuffToApplyTurn", 99);
        if (GetCdoObjectClassName(asset, "BuffToApply") != MarkedClass + "_C")
            throw new InvalidDataException("LucklessMark: BuffToApply is not Marked");
        Console.WriteLine("[batch01] LucklessMark: clamp(11 - CritRate, 0, 100), strict <, reason != 0 && reason != 6");
    }

    private static void PatchHealMarksWearer(UAsset asset)
    {
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal))
            ?? throw new InvalidDataException("MarkedForHealing companion: no ubergraph");
        var stmts = fn.ScriptBytecode ?? throw new InvalidDataException("marked-heal: no bytecode");

        // Change IsBuffTarget(HealObject.SourceCharacter) -> TargetCharacter so the
        // wearer is marked when they are the healed character.
        int retargets = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is not EX_LocalVirtualFunction vf
                    || vf.VirtualFunctionName.ToString() != "IsBuffTarget"
                    || vf.Parameters is not { Length: 2 }) return;
                var arg = vf.Parameters[0];
                bool touched = false;
                MayhemFixKit.Walk(new[] { arg }, x =>
                {
                    if (x is EX_Context ctx)
                    {
                        if (PartyFiveKit.FieldName(ctx.RValuePointer) == "SourceCharacter")
                        {
                            ctx.RValuePointer = RenamePtr(asset, ctx.RValuePointer!, "TargetCharacter");
                            touched = true;
                        }
                        if (ctx.ContextExpression is EX_InstanceVariable iv
                            && PartyFiveKit.FieldName(iv.Variable) == "SourceCharacter")
                        {
                            iv.Variable = RenamePtr(asset, iv.Variable!, "TargetCharacter");
                            touched = true;
                        }
                    }
                });
                if (touched) retargets++;
            });
        if (retargets != 1)
            throw new InvalidDataException($"marked-heal: expected 1 IsBuffTarget call, patched {retargets}");

        // Mark lasts 99 turns instead of the donor's 1-turn Speed buff.
        int dur = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_IntConst ic && ic.Value == 1 && WalkHasFn(asset, st, "SetIntPropertyByName"))
                {
                    ic.Value = 99;
                    dur++;
                }
            });
        if (dur != 1)
            throw new InvalidDataException($"marked-heal: expected 1 turn-duration set, patched {dur}");

        // The main BP doubles the heal and already calls
        // NotifyLuminaPassiveEffectBuff. This companion also notified right
        // after applying Mark, making one heal show two passive procs.
        // Redirect the successful-heal tail jump from the notify block to the
        // shared Return; ActivateBuff and RushOnHeal entries stay unchanged.
        var starts = PartyFiveKit.StatementStarts(asset, stmts);
        int notifyIdx = -1;
        for (int i = 0; i < stmts.Length; i++)
            if (WalkHasFn(asset, stmts[i], "NotifyLuminaPassiveEffectBuff")) { notifyIdx = i; break; }
        int retIdx = -1;
        for (int i = stmts.Length - 1; i >= 0; i--)
            if (stmts[i] is EX_Return) { retIdx = i; break; }
        if (notifyIdx < 0 || retIdx < 0)
            throw new InvalidDataException("marked-heal: notify block or Return not found");
        var notifyJump = stmts.OfType<EX_Jump>().FirstOrDefault(j => j.CodeOffset == starts[notifyIdx]);
        if (notifyJump is null)
            throw new InvalidDataException("marked-heal: heal-tail jump to notify block not found");
        notifyJump.CodeOffset = starts[retIdx];

        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
        Console.WriteLine("[batch01] MarkedForHealing companion: healed wearer gets Mark (99 turns, single proc)");
    }

    // ───────────────────────────── balancing ─────────────────────────────

    private static void AddBalancingRows(string modDir)
    {
        var path = PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset")
            ?? throw new FileNotFoundException("DT_Balancing_Luminas");
        var ed = new DataTableEditor(path);
        var edits = new JObject();
        void Row(string key, string template, float value)
        {
            if (!ed.HasRow(key)) ed.CloneRow(template, key);
            edits[key] = new JObject { ["FloatValue"] = value };
        }

        Row("OnTarget1_MarkedDamageMultiplier", "BurnAffinity_DamageIncrease", 1.05f);
        Row("OnTarget1_UnmarkedDamageMultiplier", "BurnAffinity_DamageIncrease", 0.95f);
        Row("OnTarget2_MarkedDamageMultiplier", "BurnAffinity_DamageIncrease", 1.10f);
        Row("OnTarget2_UnmarkedDamageMultiplier", "BurnAffinity_DamageIncrease", 0.90f);
        Row("OnTarget3_MarkedDamageMultiplier", "BurnAffinity_DamageIncrease", 1.15f);
        Row("OnTarget3_UnmarkedDamageMultiplier", "BurnAffinity_DamageIncrease", 0.85f);
        Row("MarkedForHealing_HealMultiplier", "EffectiveHeal_HealMultiplier", 2.0f);
        ed.Apply(edits.ToString());
        ed.Save(path);
    }

    // ───────────────────────────── verify ─────────────────────────────

    public static void Verify(string modDir, Action<bool, string> check)
    {
        // Table rows + costs + exact category enum values.
        var pePath = PictosCreateKit.FindAsset(modDir, "DT_PassiveEffects.uasset");
        var pe = pePath is null ? null : JObject.Parse(new DataTableEditor(pePath).Dump());
        foreach (var spec in Specs)
        {
            check(PictosCreateKit.FindAsset(modDir, "BP_LU_" + spec.Id + ".uasset") is not null,
                $"batch01 {spec.Id} BP staged");
            check(PictosCreateKit.FindAsset(modDir, "DA_GearPictos_" + spec.Id + ".uasset") is not null,
                $"batch01 {spec.Id} gear DA staged");
            check(pe?[spec.Id] is JObject prow && (int?)prow["LuminaCost"] == spec.LuminaCost,
                $"batch01 {spec.Id} passive row cost {spec.LuminaCost}");
            var cats = CategorySet(pe?[spec.Id] as JObject);
            var expected = new HashSet<string>(
                spec.Tags.Select(Pictos15Support.TagEnum), StringComparer.Ordinal);
            check(cats.SetEquals(expected),
                $"batch01 {spec.Id} categories [{string.Join(",", cats.OrderBy(x => x))}] == [{string.Join(",", spec.Tags)}]");
        }
        check(Specs.First(s => s.Id == "MarkedForHealing").Description == MarkedForHealingDescription,
            "batch01 MarkedForHealing description states wearer scope");

        // Base-history CDO display retarget must have replaced donor Base FText
        // (local smoke mirrors the central Pictos15Support fix).
        foreach (var stem in Specs.Select(s => "BP_LU_" + s.Id).Append(CompanionStem))
        {
            var bp = PictosCreateKit.FindAsset(modDir, stem + ".uasset");
            if (bp is null) continue;
            try
            {
                check(CdoDisplayRetargeted(Open(bp)), $"batch01 {stem} CDO display retargeted (not Base history)");
            }
            catch (Exception e)
            {
                check(false, $"batch01 {stem} CDO display verify: {e.Message}");
            }
        }

        var balPath = PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset");
        var bal = balPath is null ? null : JObject.Parse(new DataTableEditor(balPath).Dump());
        void FloatCheck(string key, float want)
        {
            var fv = bal?[key]?["FloatValue"];
            check(fv is not null && Math.Abs(fv.Value<double>() - want) < 1e-4,
                $"batch01 balancing {key} == {want}");
        }

        // On Target I/II/III.
        foreach (var (tier, marked, unmarked) in new[]
                 {
                     (1, 1.05f, 0.95f), (2, 1.10f, 0.90f), (3, 1.15f, 0.85f),
                 })
        {
            var id = "OnTarget" + tier;
            FloatCheck(id + "_MarkedDamageMultiplier", marked);
            FloatCheck(id + "_UnmarkedDamageMultiplier", unmarked);
            var bpPath = PictosCreateKit.FindAsset(modDir, "BP_LU_" + id + ".uasset");
            if (bpPath is null) continue;
            try
            {
                var a = Open(bpPath);
                var fn = Fn(a, "ProcessDealtRawDamages");
                var stmts = fn.ScriptBytecode ?? Array.Empty<KismetExpression>();
                int adds = CountCalls(a, stmts, "AddDamageModifier");
                int type2 = CountDoubleTypeModifiers(a, stmts, 2);
                var names = a.GetNameMapIndexList().Select(n => n?.Value ?? "").ToList();
                check(adds == 2, $"batch01 {id} has Marked + Unmarked modifiers ({adds})");
                check(type2 == 2, $"batch01 {id} uses direct-multiplier type 2 ({type2})");
                check(names.Any(s => s.Contains("BP_BattleBuff_Marked", StringComparison.Ordinal))
                      && !names.Any(s => s.Contains("BP_BattleBuff_Burn", StringComparison.Ordinal)),
                    $"batch01 {id} retargeted to Marked (not Burn)");
                check(names.Contains(id + "_MarkedDamageMultiplier")
                      && names.Contains(id + "_UnmarkedDamageMultiplier"),
                    $"batch01 {id} carries both balancing keys");
                var starts = PartyFiveKit.StatementStarts(a, stmts);
                int markedIdx = -1, unmarkedIdx = -1;
                for (int si = 0; si < stmts.Length; si++)
                {
                    if (markedIdx < 0 && WalkHasNameConst(stmts[si], id + "_MarkedDamageMultiplier")
                        && WalkHasFn(a, stmts[si], "GetDataTableRowFromName"))
                        markedIdx = si;
                    if (unmarkedIdx < 0 && WalkHasNameConst(stmts[si], id + "_UnmarkedDamageMultiplier")
                        && WalkHasFn(a, stmts[si], "GetDataTableRowFromName"))
                        unmarkedIdx = si;
                }
                check(markedIdx >= 0 && unmarkedIdx > markedIdx,
                    $"batch01 {id} marked block precedes unmarked block");
                bool targetGateMarked = false;
                foreach (var st in stmts)
                {
                    if (!WalkHasFn(a, st, "HasBuffOfClass")) continue;
                    bool hasMarkedObj = false;
                    MayhemFixKit.Walk(new[] { st }, e =>
                    {
                        if (e is EX_ObjectConst oc && ImportName(a, oc.Value) == MarkedClass + "_C")
                            hasMarkedObj = true;
                    });
                    if (hasMarkedObj) targetGateMarked = true;
                }
                check(targetGateMarked, $"batch01 {id} HasBuffOfClass checks Marked target");
                uint unmarkedBlock = unmarkedIdx >= 0 ? starts[unmarkedIdx] : 0;
                int returnIdx = -1;
                for (int si = stmts.Length - 1; si >= 0; si--)
                    if (stmts[si] is EX_Return) { returnIdx = si; break; }
                bool branchToUnmarked = false, markedSkipsUnmarked = false;
                foreach (var st in stmts)
                    MayhemFixKit.Walk(new[] { st }, e =>
                    {
                        if (e is EX_JumpIfNot jn
                            && jn.BooleanExpression is EX_LocalVariable lv
                            && PartyFiveKit.FieldName(lv.Variable) == "CallFunc_HasBuffOfClass_ReturnValue"
                            && jn.CodeOffset == unmarkedBlock)
                            branchToUnmarked = true;
                    });
                if (markedIdx >= 0 && unmarkedIdx > markedIdx && returnIdx > unmarkedIdx)
                {
                    for (int si = markedIdx; si < unmarkedIdx; si++)
                        if (stmts[si] is EX_Jump j && j.CodeOffset == starts[returnIdx])
                            markedSkipsUnmarked = true;
                }
                check(branchToUnmarked, $"batch01 {id} unmarked branch enters the inserted unmarked block");
                check(markedSkipsUnmarked, $"batch01 {id} marked branch skips the unmarked block");
                PartyFiveKit.VerifyJumps(a, fn);
                check(true, $"batch01 {id} jump targets valid");
            }
            catch (Exception e)
            {
                check(false, $"batch01 {id} verify: {e.Message}");
            }
        }

        // Marked For Healing.
        {
            FloatCheck("MarkedForHealing_HealMultiplier", 2.0f);
            var buffs = pe?["MarkedForHealing"]?["BattleBuffs"] as JArray;
            check(buffs is { Count: 2 }
                  && buffs.Any(b => b.ToString().Contains("BP_LU_MarkedForHealing,", StringComparison.Ordinal))
                  && buffs.Any(b => b.ToString().Contains(CompanionStem + ",", StringComparison.Ordinal)),
                "batch01 MarkedForHealing links heal + mark BPs");
            var main = PictosCreateKit.FindAsset(modDir, "BP_LU_MarkedForHealing.uasset");
            var comp = PictosCreateKit.FindAsset(modDir, CompanionStem + ".uasset");
            if (main is not null && comp is not null)
            {
                var a = Open(main);
                var names = a.GetNameMapIndexList().Select(n => n?.Value ?? "").ToList();
                check(names.Contains("MarkedForHealing_HealMultiplier"),
                    "batch01 MarkedForHealing main reads own heal key");
                check(!names.Any(s => s.Contains("EffectiveHeal", StringComparison.Ordinal)),
                    "batch01 MarkedForHealing main has no donor key/tag left");
                var mainFn = Fn(a, "ProcessHeal");
                var mainStmts = mainFn.ScriptBytecode ?? Array.Empty<KismetExpression>();
                bool mainReceiver = false, mainReadsKey = false, mainMultWired = false, mainModifies = false;
                foreach (var st in mainStmts)
                    MayhemFixKit.Walk(new[] { st }, e =>
                    {
                        if (e is EX_LocalVirtualFunction vf
                            && vf.VirtualFunctionName.ToString() == "IsBuffTarget"
                            && vf.Parameters is { Length: 2 }
                            && WalkHasFieldName(vf.Parameters[0], "TargetCharacter")
                            && !WalkHasFieldName(vf.Parameters[0], "SourceCharacter"))
                            mainReceiver = true;
                        if (e is EX_NameConst nc && nc.Value.ToString() == "MarkedForHealing_HealMultiplier")
                            mainReadsKey = true;
                        if (e is EX_CallMath cm && ImportName(a, cm.StackNode) == "Multiply_DoubleDouble"
                            && cm.Parameters is { Length: 2 })
                        {
                            bool cur = ExprContainsLocal(cm.Parameters[0], "CallFunc_GetCurrentAmount_ReturnValue")
                                || ExprContainsLocal(cm.Parameters[1], "CallFunc_GetCurrentAmount_ReturnValue");
                            bool rowVal = ExprContainsStructFloat(cm.Parameters[0])
                                || ExprContainsStructFloat(cm.Parameters[1]);
                            if (cur && rowVal) mainMultWired = true;
                        }
                        if (e is EX_LocalVirtualFunction mvf
                            && mvf.VirtualFunctionName.ToString() == "ModifyAmount"
                            && mvf.Parameters is { Length: >= 1 }
                            && IsLocalName(mvf.Parameters[0], "CallFunc_Multiply_DoubleDouble_ReturnValue"))
                            mainModifies = true;
                    });
                check(mainReceiver, "batch01 MarkedForHealing main gates on Heal.TargetCharacter receiver");
                check(mainReadsKey, "batch01 MarkedForHealing main reads MarkedForHealing_HealMultiplier");
                check(mainMultWired, "batch01 MarkedForHealing main multiplies heal amount by row value");
                check(mainModifies, "batch01 MarkedForHealing main applies multiplied amount via ModifyAmount");

                var c = Open(comp);
                var cnames = c.GetNameMapIndexList().Select(n => n?.Value ?? "").ToList();
                check(cnames.Any(s => s.Contains("BP_BattleBuff_Marked", StringComparison.Ordinal))
                      && !cnames.Any(s => s.Contains("BP_BattleBuff_Speed", StringComparison.Ordinal)),
                    "batch01 MarkedForHealing companion applies Mark (not Speed)");
                var fn = c.Exports.OfType<FunctionExport>()
                    .FirstOrDefault(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal));
                var compStmts = fn?.ScriptBytecode ?? Array.Empty<KismetExpression>();
                bool targetsWearer = false, andGate = false, reason1 = false, activateReceiverWearer = false;
                foreach (var st in compStmts)
                    MayhemFixKit.Walk(new[] { st }, e =>
                    {
                        if (e is EX_LocalVirtualFunction vf
                            && vf.VirtualFunctionName.ToString() == "IsBuffTarget"
                            && vf.Parameters is { Length: 2 }
                            && WalkHasFieldName(vf.Parameters[0], "TargetCharacter")
                            && !WalkHasFieldName(vf.Parameters[0], "SourceCharacter"))
                            targetsWearer = true;
                        if (e is EX_CallMath cm && ImportName(c, cm.StackNode) == "BooleanAND"
                            && cm.Parameters is { Length: 2 })
                        {
                            bool p0Is = ExprContainsLocal(cm.Parameters[0], "CallFunc_IsBuffTarget_IsTarget");
                            bool p1Is = ExprContainsLocal(cm.Parameters[1], "CallFunc_IsBuffTarget_IsTarget");
                            bool p0Eq = ExprContainsLocal(cm.Parameters[0], "CallFunc_EqualEqual_ByteByte_ReturnValue");
                            bool p1Eq = ExprContainsLocal(cm.Parameters[1], "CallFunc_EqualEqual_ByteByte_ReturnValue");
                            if ((p0Is && p1Eq) || (p1Is && p0Eq)) andGate = true;
                        }
                        if (e is EX_CallMath eq && ImportName(c, eq.StackNode) == "EqualEqual_ByteByte"
                            && eq.Parameters is { Length: 2 }
                            && eq.Parameters[1] is EX_ByteConst bc && bc.Value == 1
                            && ExprContainsLocal(eq.Parameters[0], "CallFunc_GetReason_Reason"))
                            reason1 = true;
                    });
                foreach (var st in compStmts)
                {
                    var actCtx = FindContextCalling(st, "ActivateBuff");
                    if (actCtx is null) continue;
                    if (WalkHasFieldName(actCtx.ObjectExpression, "TargetCharacter")
                        && !WalkHasFieldName(actCtx.ObjectExpression, "SourceCharacter"))
                        activateReceiverWearer = true;
                }
                check(targetsWearer, "batch01 MarkedForHealing companion gates on healed wearer (TargetCharacter)");
                check(andGate, "batch01 MarkedForHealing companion ANDs IsBuffTarget with heal reason");
                check(reason1, "batch01 MarkedForHealing companion requires HealReason == 1");
                check(activateReceiverWearer, "batch01 MarkedForHealing ActivateBuff receiver is TargetCharacter");
                bool marked99 = fn?.ScriptBytecode is not null
                    && CountIntConstsInSetTurn(c, fn.ScriptBytecode, 99) == 1;
                check(marked99, "batch01 MarkedForHealing companion Mark duration 99");

                var cStarts = PartyFiveKit.StatementStarts(c, compStmts);
                int cNotifyIdx = -1, cRetIdx = -1;
                for (int si = 0; si < compStmts.Length; si++)
                {
                    if (cNotifyIdx < 0 && WalkHasFn(c, compStmts[si], "NotifyLuminaPassiveEffectBuff"))
                        cNotifyIdx = si;
                    if (compStmts[si] is EX_Return) cRetIdx = si;
                }
                bool noNotifyFlow = cNotifyIdx >= 0 && cRetIdx >= 0;
                if (noNotifyFlow)
                {
                    uint nOff = cStarts[cNotifyIdx];
                    foreach (var st in compStmts)
                    {
                        if (st is EX_Jump j && j.CodeOffset == nOff) noNotifyFlow = false;
                        if (st is EX_JumpIfNot jn && jn.CodeOffset == nOff) noNotifyFlow = false;
                        if (st is EX_PushExecutionFlow pf && pf.PushingAddress == nOff) noNotifyFlow = false;
                    }
                    foreach (var ef in c.Exports.OfType<FunctionExport>())
                    {
                        if (ReferenceEquals(ef, fn) || ef.ScriptBytecode is null) continue;
                        MayhemFixKit.Walk(ef.ScriptBytecode, e =>
                        {
                            if (e is EX_IntConst ic && (uint)ic.Value == nOff) noNotifyFlow = false;
                        });
                    }
                }
                check(noNotifyFlow, "batch01 MarkedForHealing companion suppresses duplicate heal notification");
            }
        }

        // Marking Dance.
        {
            var bpPath = PictosCreateKit.FindAsset(modDir, "BP_LU_MarkingDance.uasset");
            if (bpPath is not null)
            {
                try
                {
                    var a = Open(bpPath);
                    var fn = Fn(a, "ProcessDealtRawDamages");
                    var stmts = fn.ScriptBytecode ?? Array.Empty<KismetExpression>();
                    var starts = PartyFiveKit.StatementStarts(a, stmts);
                    bool reason4 = false, ignore = false, isBuff = false, andOp = false, bookkeeping = false;
                    int gateIdx = -1;
                    for (int si = 0; si < stmts.Length; si++)
                    {
                        if (stmts[si] is EX_JumpIfNot jn
                            && jn.BooleanExpression is EX_LocalVariable lv
                            && PartyFiveKit.FieldName(lv.Variable) == "CallFunc_BooleanAND_ReturnValue")
                            gateIdx = si;
                        var st = stmts[si];
                        MayhemFixKit.Walk(new[] { st }, e =>
                        {
                            if (e is EX_CallMath cm && ImportName(a, cm.StackNode) == "EqualEqual_ByteByte"
                                && cm.Parameters is { Length: 2 }
                                && cm.Parameters[1] is EX_ByteConst bc && bc.Value == 4)
                                reason4 = true;
                            if (e is EX_LocalVirtualFunction vf
                                && vf.VirtualFunctionName.ToString() == "SetIgnoreMarkedRemoval")
                                ignore = true;
                            if (e is EX_LocalVirtualFunction bf
                                && bf.VirtualFunctionName.ToString() == "IsBuffTarget")
                                isBuff = true;
                            if (e is EX_CallMath am && ImportName(a, am.StackNode) == "BooleanAND")
                                andOp = true;
                            if (e is EX_CallMath gc && ImportName(a, gc.StackNode) == "GetFrameCount")
                                bookkeeping = true;
                            if (e is EX_InstanceVariable iv && PartyFiveKit.FieldName(iv.Variable) is
                                "HitCounter" or "FirstHitFrameCount" or "PreviousHitFrameCount")
                                bookkeeping = true;
                        });
                    }
                    int setIgnoreIdx = FindStmtWithVirtFn(a, stmts, "SetIgnoreMarkedRemoval");
                    int returnIdx = -1;
                    for (int si = stmts.Length - 1; si >= 0; si--)
                        if (stmts[si] is EX_Return) { returnIdx = si; break; }
                    bool gateExitsToReturn = false, hitPathUnconditional = setIgnoreIdx >= 0;
                    if (gateIdx >= 0 && returnIdx >= 0 && stmts[gateIdx] is EX_JumpIfNot gj)
                        gateExitsToReturn = gj.CodeOffset == starts[returnIdx];
                    if (hitPathUnconditional && gateIdx >= 0)
                    {
                        for (int si = gateIdx + 1; si < setIgnoreIdx; si++)
                        {
                            if (stmts[si] is EX_Jump or EX_JumpIfNot) hitPathUnconditional = false;
                        }
                    }
                    check(reason4, "batch01 MarkingDance gate is DamageReason 4 (BaseAttack)");
                    check(ignore, "batch01 MarkingDance keeps SetIgnoreMarkedRemoval");
                    check(isBuff && andOp, "batch01 MarkingDance keeps source/BuffTarget gate");
                    check(!bookkeeping, "batch01 MarkingDance dead counter/frame bookkeeping removed");
                    check(gateExitsToReturn, "batch01 MarkingDance failed gate exits to Return");
                    check(hitPathUnconditional && setIgnoreIdx == gateIdx + 1,
                        "batch01 MarkingDance hit path lands unconditionally on SetIgnoreMarkedRemoval");
                    PartyFiveKit.VerifyJumps(a, fn);
                    check(true, "batch01 MarkingDance jump targets valid");
                }
                catch (Exception e)
                {
                    check(false, "batch01 MarkingDance verify: " + e.Message);
                }
            }
        }

        // Marking Strikes I/II/III.
        foreach (var (id, chance) in new[]
                 {
                     ("MarkingStrikes1", 1.0), ("MarkingStrikes2", 2.0), ("MarkingStrikes3", 3.0),
                 })
        {
            var bpPath = PictosCreateKit.FindAsset(modDir, "BP_LU_" + id + ".uasset");
            if (bpPath is null) continue;
            try
            {
                var a = Open(bpPath);
                var fn = Fn(a, "ProcessDealtRawDamages");
                bool reason4 = false, hasIsBuff = false, hasAnd = false, rollRange = false;
                bool chanceOperandWired = false, reactive = false;
                foreach (var st in fn.ScriptBytecode ?? Array.Empty<KismetExpression>())
                    MayhemFixKit.Walk(new[] { st }, e =>
                    {
                        if (e is EX_CallMath cm)
                        {
                            var nm = ImportName(a, cm.StackNode);
                            if (nm == "EqualEqual_ByteByte" && cm.Parameters is { Length: 2 }
                                && cm.Parameters[1] is EX_ByteConst bc && bc.Value == 4)
                                reason4 = true;
                            if (nm == "BooleanAND") hasAnd = true;
                            if (nm == "RandomFloatInRange" && cm.Parameters is { Length: 2 }
                                && IsDoubleConst(cm.Parameters[0], 0) && IsDoubleConst(cm.Parameters[1], 100))
                                rollRange = true;
                            if (nm == "LessEqual_DoubleDouble" && cm.Parameters is { Length: 2 }
                                && IsLocalName(cm.Parameters[0], "CallFunc_RandomFloatInRange_ReturnValue")
                                && cm.Parameters[1] is EX_InstanceVariable iv
                                && PartyFiveKit.FieldName(iv.Variable) == "ChancePercentage")
                                chanceOperandWired = true;
                        }
                        if (e is EX_LocalVirtualFunction vf)
                        {
                            if (vf.VirtualFunctionName.ToString() == "IsBuffTarget") hasIsBuff = true;
                            if (vf.VirtualFunctionName.ToString() == "FreeAimShotReaction") reactive = true;
                        }
                    });
                check(reason4, $"batch01 {id} gate is BaseAttack (reason 4)");
                check(hasIsBuff && hasAnd, $"batch01 {id} IsBuffTarget + BooleanAND gating present");
                check(rollRange, $"batch01 {id} rolls RandomFloatInRange(0,100)");
                check(chanceOperandWired, $"batch01 {id} LessEqual compares roll to ChancePercentage operand");
                check(reactive, $"batch01 {id} FreeAimShotReaction present");
                check(Math.Abs(GetCdoDouble(a, "ChancePercentage") - chance) < 1e-9,
                    $"batch01 {id} CDO chance == {chance}");
                check(GetCdoInt(a, "BuffToApplyTurn") == 99,
                    $"batch01 {id} CDO Mark duration 99");
                check(GetCdoObjectClassName(a, "BuffToApply") == MarkedClass + "_C",
                    $"batch01 {id} CDO applies Mark");
                PartyFiveKit.VerifyJumps(a, fn);
                check(true, $"batch01 {id} jump targets valid");
            }
            catch (Exception e)
            {
                check(false, $"batch01 {id} verify: {e.Message}");
            }
        }

        // Luckless Mark.
        {
            var bpPath = PictosCreateKit.FindAsset(modDir, "BP_LU_LucklessMark.uasset");
            if (bpPath is not null)
            {
                try
                {
                    var a = Open(bpPath);
                    var fn = Fn(a, "ProcessDealtRawDamages");
                    var stmts = fn.ScriptBytecode ?? Array.Empty<KismetExpression>();
                    bool reason0 = false, reason6 = false, guardAnd = false;
                    bool getCritWired = false, strictLessWired = false, rollRange = false;
                    bool usesChanceProp = false, hasLessEqual = false;
                    foreach (var st in stmts)
                        MayhemFixKit.Walk(new[] { st }, e =>
                        {
                            if (e is EX_CallMath cm)
                            {
                                var nm = ImportName(a, cm.StackNode);
                                if (nm == "NotEqual_ByteByte" && cm.Parameters is { Length: 2 }
                                    && cm.Parameters[1] is EX_ByteConst bc)
                                {
                                    if (bc.Value == 0 && ExprContainsDamageReason(cm.Parameters[0])) reason0 = true;
                                    if (bc.Value == 6 && ExprContainsDamageReason(cm.Parameters[0])) reason6 = true;
                                }
                                if (nm == "BooleanAND" && cm.Parameters is { Length: 2 })
                                {
                                    bool p0_0 = SubtreeNotEqReason(a, cm.Parameters[0], 0);
                                    bool p0_6 = SubtreeNotEqReason(a, cm.Parameters[0], 6);
                                    bool p1_0 = SubtreeNotEqReason(a, cm.Parameters[1], 0);
                                    bool p1_6 = SubtreeNotEqReason(a, cm.Parameters[1], 6);
                                    if ((p0_0 && p1_6) || (p0_6 && p1_0)) guardAnd = true;
                                }
                                if (nm == "RandomFloatInRange" && cm.Parameters is { Length: 2 }
                                    && IsDoubleConst(cm.Parameters[0], 0) && IsDoubleConst(cm.Parameters[1], 100))
                                    rollRange = true;
                                if (nm == "Less_DoubleDouble" && cm.Parameters is { Length: 2 }
                                    && IsLocalName(cm.Parameters[0], "CallFunc_RandomFloatInRange_ReturnValue")
                                    && IsClampExpr(a, cm.Parameters[1], "LucklessCritRate"))
                                    strictLessWired = true;
                                if (nm == "LessEqual_DoubleDouble") hasLessEqual = true;
                            }
                            if (e is EX_LocalVirtualFunction vf)
                            {
                                if (vf.VirtualFunctionName.ToString() == "GetCriticalRollToBeat"
                                    && vf.Parameters is { Length: 1 }
                                    && IsLocalName(vf.Parameters[0], "LucklessCritRate"))
                                    getCritWired = true;
                            }
                            if (e is EX_InstanceVariable iv
                                && PartyFiveKit.FieldName(iv.Variable) == "ChancePercentage")
                                usesChanceProp = true;
                        });
                    check(reason0 && reason6, "batch01 LucklessMark excludes DamageReason 0 and Lumina 6");
                    check(guardAnd, "batch01 LucklessMark ANDs DamageReason != 0 with != 6");
                    check(getCritWired, "batch01 LucklessMark writes GetCriticalRollToBeat to LucklessCritRate");
                    check(rollRange && strictLessWired, "batch01 LucklessMark strict Less compares roll to clamp(11 - CritRate, 0, 100)");
                    check(!hasLessEqual && !usesChanceProp,
                        "batch01 LucklessMark uses strict < and no static ChancePercentage");
                    check(fn.LoadedProperties?.Any(p => p.Name.ToString() == "LucklessCritRate") == true,
                        "batch01 LucklessMark declares LucklessCritRate double local");
                    check(GetCdoInt(a, "BuffToApplyTurn") == 99,
                        "batch01 LucklessMark CDO Mark duration 99");
                    check(GetCdoObjectClassName(a, "BuffToApply") == MarkedClass + "_C",
                        "batch01 LucklessMark CDO applies Mark");
                    PartyFiveKit.VerifyJumps(a, fn);
                    check(true, "batch01 LucklessMark jump targets valid");
                }
                catch (Exception e)
                {
                    check(false, "batch01 LucklessMark verify: " + e.Message);
                }
            }
        }
    }

    // ───────────────────────────── helpers ─────────────────────────────

    private static string CloneBlueprint(string modDir, string donorBp, string newStem,
        IEnumerable<(string From, string To)>? replacements = null,
        Action<UAsset>? patch = null)
    {
        var src = FileCopy.FindTablesAsset(donorBp + ".uasset")
            ?? throw new FileNotFoundException(donorBp + ".uasset");
        var dest = Path.Combine(modDir, Pictos15Support.PassiveDir, newStem + ".uasset");
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        PictosCreateKit.CopyPair(src, dest);
        var asset = PictosCreateKit.OpenAsset(dest);
        PictosCreateKit.RetargetPackage(asset, dest, donorBp, newStem);
        if (replacements is not null)
        {
            var reps = replacements.Where(r => !string.IsNullOrEmpty(r.From) && r.From != r.To)
                .OrderByDescending(r => r.From.Length).ToList();
            var names = asset.GetNameMapIndexList();
            for (int i = 0; i < names.Count; i++)
            {
                var s = names[i]?.Value;
                if (string.IsNullOrEmpty(s)) continue;
                var next = s;
                foreach (var (from, to) in reps)
                    if (next.Contains(from, StringComparison.Ordinal))
                        next = next.Replace(from, to, StringComparison.Ordinal);
                if (next != s) asset.SetNameReference(i, FString.FromString(next));
            }
        }
        patch?.Invoke(asset);
        asset.Write(dest);
        return dest;
    }

    private static UAsset Open(string path)
    {
        var map = DataTableEditor.Mappings;
        return map != null
            ? new UAsset(path, EngineVersion.VER_UE5_4, map)
            : new UAsset(path, EngineVersion.VER_UE5_4);
    }

    private static FunctionExport Fn(UAsset asset, string name) =>
        asset.Exports.OfType<FunctionExport>().FirstOrDefault(f => f.ObjectName.ToString() == name)
        ?? throw new InvalidDataException($"function '{name}' not found");

    private static string ImportName(UAsset asset, FPackageIndex? idx) =>
        idx is not null && idx.IsImport() && Math.Abs(idx.Index) - 1 < asset.Imports.Count
            ? asset.Imports[Math.Abs(idx.Index) - 1].ObjectName.ToString()
            : "?";

    private static bool WalkHasFn(UAsset asset, KismetExpression expr, string fnName)
    {
        bool hit = false;
        MayhemFixKit.Walk(new[] { expr }, e =>
        {
            if (e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == fnName) hit = true;
            else if (e is EX_VirtualFunction v && v.VirtualFunctionName.ToString() == fnName) hit = true;
            else if (e is EX_FinalFunction f && ImportName(asset, f.StackNode) == fnName) hit = true;
        });
        return hit;
    }

    private static int FindStmtWithVirtFn(UAsset asset, IReadOnlyList<KismetExpression> stmts, string fnName)
    {
        for (int i = 0; i < stmts.Count; i++)
            if (WalkHasFn(asset, stmts[i], fnName)) return i;
        return -1;
    }

    private static int CountCalls(UAsset asset, IEnumerable<KismetExpression> stmts, string fnName)
    {
        int n = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == fnName) n++;
            });
        return n;
    }

    private static bool WalkHasNameConst(KismetExpression expr, string value)
    {
        bool hit = false;
        MayhemFixKit.Walk(new[] { expr }, e =>
        {
            if (e is EX_NameConst nc && nc.Value.ToString() == value) hit = true;
        });
        return hit;
    }

    private static int CountDoubleTypeModifiers(UAsset asset, IEnumerable<KismetExpression> stmts, byte type)
    {
        int n = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_Let let
                    && PartyFiveKit.FieldName(let.Value)?.StartsWith("Type_", StringComparison.Ordinal) == true
                    && let.Expression is EX_ByteConst bc && bc.Value == type)
                    n++;
            });
        return n;
    }

    private static bool WalkHasFieldName(KismetExpression expr, string field)
    {
        bool hit = false;
        MayhemFixKit.Walk(new[] { expr }, e =>
        {
            if (e is EX_Context ctx && PartyFiveKit.FieldName(ctx.RValuePointer) == field) hit = true;
            else if (e is EX_InstanceVariable iv && PartyFiveKit.FieldName(iv.Variable) == field) hit = true;
        });
        return hit;
    }

    private static int CountIntConstsInSetTurn(UAsset assetDummy, IEnumerable<KismetExpression> stmts, int value)
    {
        int n = 0;
        foreach (var st in stmts)
        {
            bool hasSet = false;
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "SetIntPropertyByName")
                    hasSet = true;
                if (e is EX_CallMath cm && ImportName(assetDummy, cm.StackNode) == "SetIntPropertyByName")
                    hasSet = true;
            });
            if (!hasSet) continue;
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_IntConst ic && ic.Value == value) n++;
            });
        }
        return n;
    }

    private static KismetPropertyPointer RenamePtr(UAsset asset, KismetPropertyPointer p, string name)
    {
        var path = p.New?.Path ?? Array.Empty<FName>();
        var renamed = path.Length == 0
            ? new[] { FName.FromString(asset, name) }
            : path.Take(path.Length - 1).Append(FName.FromString(asset, name)).ToArray();
        return new KismetPropertyPointer(new FFieldPath(renamed,
            p.New?.ResolvedOwner ?? FPackageIndex.FromRawIndex(0)));
    }

    private static KismetExpression? FindVariableExpression(UAsset asset, IReadOnlyList<KismetExpression> stmts, string name)
    {
        KismetExpression? hit = null;
        foreach (var st in stmts)
        {
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (hit is not null) return;
                if (e is EX_LocalOutVariable lov && PartyFiveKit.FieldName(lov.Variable) == name)
                    hit = MayhemFixKit.CloneKismet(e);
                else if (e is EX_LocalVariable lv && PartyFiveKit.FieldName(lv.Variable) == name)
                    hit = MayhemFixKit.CloneKismet(e);
            });
            if (hit is not null) break;
        }
        return hit;
    }

    private static KismetPropertyPointer AddLocalDouble(UAsset asset, FunctionExport fn, string name)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        if (!props.Any(p => p.Name.ToString() == name))
        {
            props.Add(new FGenericProperty
            {
                Name = FName.FromString(asset, name),
                SerializedType = FName.FromString(asset, "DoubleProperty"),
                ElementSize = 8,
                PropertyFlags = EPropertyFlags.CPF_None,
                ArrayDim = EArrayDim.TArray,
                RepIndex = 0,
            });
            fn.LoadedProperties = props.ToArray();
        }
        return new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, name) },
            FPackageIndex.FromExport(asset.Exports.IndexOf(fn))));
    }

    private static NormalExport? FindCdo(UAsset asset)
    {
        return asset.Exports.OfType<NormalExport>()
            .FirstOrDefault(e => e.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal));
    }

    private static void SetCdoDouble(UAsset asset, string propStarts, double value)
    {
        var cdo = FindCdo(asset) ?? throw new InvalidDataException("CDO export not found");
        var hit = cdo.Data.FirstOrDefault(p => DataTableEditor.CleanName(p.Name)
            .StartsWith(propStarts, StringComparison.Ordinal) && p is DoublePropertyData);
        if (hit is not DoublePropertyData dp)
            throw new InvalidDataException($"CDO double '{propStarts}' not found");
        dp.Value = value;
    }

    private static double GetCdoDouble(UAsset asset, string propStarts)
    {
        var cdo = FindCdo(asset) ?? throw new InvalidDataException("CDO export not found");
        var hit = cdo.Data.FirstOrDefault(p => DataTableEditor.CleanName(p.Name)
            .StartsWith(propStarts, StringComparison.Ordinal) && p is DoublePropertyData)
            as DoublePropertyData;
        return hit?.Value ?? double.NaN;
    }

    private static void SetCdoInt(UAsset asset, string propStarts, int value)
    {
        var cdo = FindCdo(asset) ?? throw new InvalidDataException("CDO export not found");
        var hit = cdo.Data.FirstOrDefault(p => DataTableEditor.CleanName(p.Name)
            .StartsWith(propStarts, StringComparison.Ordinal) && p is IntPropertyData);
        if (hit is not IntPropertyData ip)
            throw new InvalidDataException($"CDO int '{propStarts}' not found");
        ip.Value = value;
    }

    private static int GetCdoInt(UAsset asset, string propStarts)
    {
        var cdo = FindCdo(asset) ?? throw new InvalidDataException("CDO export not found");
        var hit = cdo.Data.FirstOrDefault(p => DataTableEditor.CleanName(p.Name)
            .StartsWith(propStarts, StringComparison.Ordinal) && p is IntPropertyData)
            as IntPropertyData;
        return hit?.Value ?? int.MinValue;
    }

    private static string GetCdoObjectClassName(UAsset asset, string propStarts)
    {
        var cdo = FindCdo(asset) ?? throw new InvalidDataException("CDO export not found");
        var hit = cdo.Data.FirstOrDefault(p => DataTableEditor.CleanName(p.Name)
            .StartsWith(propStarts, StringComparison.Ordinal) && p is ObjectPropertyData)
            as ObjectPropertyData;
        if (hit?.Value is null) return "";
        var idx = hit.Value;
        if (idx.IsImport() && Math.Abs(idx.Index) - 1 < asset.Imports.Count)
            return asset.Imports[Math.Abs(idx.Index) - 1].ObjectName.ToString();
        if (idx.IsExport() && idx.Index - 1 < asset.Exports.Count)
            return asset.Exports[idx.Index - 1].ObjectName.ToString();
        return "";
    }

    private static HashSet<string> CategorySet(JObject? row)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (row?["Categories"] is not JArray arr) return set;
        foreach (var item in arr)
        {
            var s = item?.ToString() ?? "";
            var i = s.LastIndexOf("::", StringComparison.Ordinal);
            set.Add(i >= 0 ? s[(i + 2)..] : s);
        }
        return set;
    }

    private static bool CdoDisplayRetargeted(UAsset asset)
    {
        foreach (var export in asset.Exports.OfType<NormalExport>())
        {
            if (!export.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal)) continue;
            foreach (var p in export.Data)
            {
                if (p is not TextPropertyData t) continue;
                var field = DataTableEditor.CleanName(t.Name);
                if (field is not ("Name" or "Description")) continue;
                if (t.HistoryType == TextHistoryType.Base) return false;
            }
        }
        return true;
    }

    private static bool IsLocalName(KismetExpression? e, string name) =>
        (e is EX_LocalVariable lv && PartyFiveKit.FieldName(lv.Variable) == name)
        || (e is EX_LocalOutVariable lov && PartyFiveKit.FieldName(lov.Variable) == name);

    private static bool IsDoubleConst(KismetExpression? e, double value) =>
        e is EX_DoubleConst dc && Math.Abs(dc.Value - value) < 1e-9;

    private static bool ExprContains(KismetExpression? expr, Func<KismetExpression, bool> pred)
    {
        if (expr is null) return false;
        bool hit = false;
        MayhemFixKit.Walk(new[] { expr }, e => { if (pred(e)) hit = true; });
        return hit;
    }

    private static bool ExprContainsLocal(KismetExpression? expr, string localName) =>
        ExprContains(expr, e => IsLocalName(e, localName));

    private static bool ExprContainsStructFloat(KismetExpression? expr) =>
        ExprContains(expr, e => e is EX_StructMemberContext sm
            && PartyFiveKit.FieldName(sm.StructMemberExpression)?.StartsWith("FloatValue_", StringComparison.Ordinal) == true);

    private static bool ExprContainsDamageReason(KismetExpression? expr) =>
        ExprContains(expr, e =>
            (e is EX_Context ctx && PartyFiveKit.FieldName(ctx.RValuePointer) == "DamageReason")
            || (e is EX_InstanceVariable iv && PartyFiveKit.FieldName(iv.Variable) == "DamageReason"));

    private static bool SubtreeNotEqReason(UAsset asset, KismetExpression? expr, int byteConst)
    {
        bool hit = false;
        MayhemFixKit.Walk(expr is null ? Array.Empty<KismetExpression>() : new[] { expr }, e =>
        {
            if (e is EX_CallMath cm && ImportName(asset, cm.StackNode) == "NotEqual_ByteByte"
                && cm.Parameters is { Length: 2 }
                && cm.Parameters[1] is EX_ByteConst bc && bc.Value == byteConst
                && ExprContainsDamageReason(cm.Parameters[0]))
                hit = true;
        });
        return hit;
    }

    private static bool IsClampExpr(UAsset asset, KismetExpression? expr, string critLocal)
    {
        if (expr is not EX_CallMath fmin || ImportName(asset, fmin.StackNode) != "FMin"
            || fmin.Parameters is not { Length: 2 }) return false;
        bool has100 = IsDoubleConst(fmin.Parameters[0], 100.0);
        var inner = has100 ? fmin.Parameters[1] : fmin.Parameters[0];
        if (!IsDoubleConst(has100 ? fmin.Parameters[0] : fmin.Parameters[1], 100.0)
            && !IsDoubleConst(has100 ? fmin.Parameters[1] : fmin.Parameters[0], 100.0)) return false;
        if (inner is not EX_CallMath fmax || ImportName(asset, fmax.StackNode) != "FMax"
            || fmax.Parameters is not { Length: 2 }) return false;
        bool has0a = IsDoubleConst(fmax.Parameters[0], 0.0);
        var subExpr = has0a ? fmax.Parameters[1] : fmax.Parameters[0];
        if (!IsDoubleConst(has0a ? fmax.Parameters[0] : fmax.Parameters[1], 0.0)) return false;
        if (subExpr is not EX_CallMath sub || ImportName(asset, sub.StackNode) != "Subtract_DoubleDouble"
            || sub.Parameters is not { Length: 2 }) return false;
        bool has11 = IsDoubleConst(sub.Parameters[0], 11.0);
        var crit = has11 ? sub.Parameters[1] : sub.Parameters[0];
        return IsDoubleConst(has11 ? sub.Parameters[0] : sub.Parameters[1], 11.0)
            && IsLocalName(crit, critLocal);
    }

    private static EX_Context? FindContextCalling(KismetExpression stmt, string fnName)
    {
        EX_Context? hit = null;
        MayhemFixKit.Walk(new[] { stmt }, e =>
        {
            if (hit is null && e is EX_Context ctx
                && ctx.ContextExpression is EX_LocalVirtualFunction vf
                && vf.VirtualFunctionName.ToString() == fnName)
                hit = ctx;
        });
        return hit;
    }
}
