using E33ModEditor.Core.Localization;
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
/// Batch 02 — Mark on-apply pictos (1.5 update, all [UNTESTED] and unplaced):
/// Lightning Mark I-III, Marked for Death, Return To Sender, Enraging Mark,
/// Riposte Mark. Tricky Mark is parked (see <see cref="Parked"/>).
/// </summary>
public static class Picto15Batch02Kit
{
    public const string BatchName = "Batch 02 — Mark on-apply";

    private const string TemplateRow = "MarkOnBreak";

    public static readonly Pictos15Support.PictoSpec[] Specs =
    {
        new("LightningMark1", "Lightning Mark I",
            "When a Mark is applied, trigger a 1x Lightning strike on the target. Works on both allies and enemies.",
            5, 1, new[] { "Mark", "Damage", "Element" }, "BP_LU_PowerlessOnMarking",
            DonorRow: TemplateRow, DonorIconRow: TemplateRow),
        new("LightningMark2", "Lightning Mark II",
            "When a Mark is applied, trigger a 2x Lightning strike on the target. Works on both allies and enemies.",
            10, 2, new[] { "Mark", "Damage", "Element" }, "BP_LU_PowerlessOnMarking",
            DonorRow: TemplateRow, DonorIconRow: TemplateRow),
        new("LightningMark3", "Lightning Mark III",
            "When a Mark is applied, trigger a 3x Lightning strike on the target. Works on both allies and enemies.",
            15, 3, new[] { "Mark", "Damage", "Element" }, "BP_LU_PowerlessOnMarking",
            DonorRow: TemplateRow, DonorIconRow: TemplateRow),
        new("MarkedForDeath", "Marked for Death",
            "Marking a regular enemy applies Curse for 3 turns. Does not affect bosses.",
            13, 4, new[] { "Mark", "Death", "Debuff", "StatusEffects" }, "BP_LU_PowerlessOnMarking",
            DonorRow: TemplateRow, DonorIconRow: TemplateRow),
        new("ReturnToSender", "Return To Sender",
            "When an enemy Marks you, that enemy is also Marked.",
            21, 3, new[] { "Mark", "Debuff", "StatusEffects" }, "BP_LU_PowerlessOnMarking",
            DonorRow: TemplateRow, DonorIconRow: TemplateRow),
        new("EnragingMark", "Enraging Mark",
            "Applying Mark to an enemy also grants that enemy Rush and Powerful for 1 turn. Deal 50% more damage to Marked enemies.",
            10, 3, new[] { "Mark", "Buff", "Damage", "StatusEffects" }, "BP_LU_RushOnPowerful",
            DonorRow: TemplateRow, DonorIconRow: TemplateRow),
        new("RiposteMark", "Riposte Mark",
            "Reapplies Mark after counterattacking a Marked enemy.",
            15, 3, new[] { "Mark", "Counter", "StatusEffects" }, "BP_LU_StayMarked",
            DonorRow: TemplateRow, DonorIconRow: TemplateRow),
    };

    public static IEnumerable<(string Id, string DisplayName)> CreatedPictos =>
        Specs.Select(s => (s.Id, s.DisplayName));

    public static readonly string[] Parked =
    {
        "Tricky Mark — parked: cancelling the just-applied Mark needs the PreventAddBuff replacement path (MarkIsBurn shape), which suppresses the original AddBuff action and makes on-apply ordering with Lightning/Enraging/Marked-for-Death uncertain; choosing a random living enemy needs new BattleManager/Enemies array + alive-filter graph surgery where the existing Enemies list is unfiltered, and re-applying a 2-hit Mark needs a re-entry guard. No safe donor combines cancel + random living target + SetHitCountToRemoveMark(2), so it is omitted rather than risking recursive/cross-picto Mark triggers.",
    };

    // DamageCapKit's EDamageReason counter reasons: Counter, GradientCounter,
    // RangeCounter, AoeCounter, JumpCounter (same set as vanilla CounterBurn /
    // APOnCounter passives).
    private static readonly byte[] CounterDamageReasons = { 5, 8, 9, 10, 11 };

    private const string EnragingDamageKey = "EnragingMark_DamageIncrease";
    private const string EnragingPowerfulStem = "BP_LU_EnragingMark_Powerful";
    private const string EnragingDamageStem = "BP_LU_EnragingMark_Damage";

    private static readonly (string Name, string Path)[] BossArchetypes =
    {
        ("Boss", "/Game/Gameplay/Battle/ScalingSystem/Content/BP_DataAsset_Archetype_Boss.BP_DataAsset_Archetype_Boss"),
        ("Boss_NoAchievement", "/Game/Gameplay/Battle/ScalingSystem/Content/BP_DataAsset_Archetype_Boss_NoAchievement.BP_DataAsset_Archetype_Boss_NoAchievement"),
        ("Alpha", "/Game/Gameplay/Battle/ScalingSystem/Content/BP_DataAsset_Archetype_Alpha.BP_DataAsset_Archetype_Alpha"),
        ("HardOnly_Boss", "/Game/Gameplay/Battle/ScalingSystem/Content/BP_DataAsset_Archetype_HardOnly_Boss.BP_DataAsset_Archetype_HardOnly_Boss"),
        ("HardOnly_OPBoss", "/Game/Gameplay/Battle/ScalingSystem/Content/BP_DataAsset_Archetype_HardOnly_OPBoss.BP_DataAsset_Archetype_HardOnly_OPBoss"),
        ("SuperBoss", "/Game/Gameplay/Battle/ScalingSystem/Content/BP_DataAsset_Archetype_SuperBoss.BP_DataAsset_Archetype_SuperBoss"),
        ("OPBoss", "/Game/Gameplay/Battle/ScalingSystem/Content/BP_DataAsset_Archetype_OPBoss.BP_DataAsset_Archetype_OPBoss"),
        ("Petank", "/Game/Gameplay/Battle/ScalingSystem/Content/BP_DataAsset_Archetype_Petank.BP_DataAsset_Archetype_Petank"),
    };

    public static int Apply(string modDir)
    {
        int n = 0;
        n += ApplyRiposteMark(modDir);
        n += ApplyLightningMarks(modDir);
        n += ApplyMarkedForDeath(modDir);
        n += ApplyReturnToSender(modDir);
        n += ApplyEnragingMark(modDir);
        return n;
    }

    private static Pictos15Support.PictoSpec Spec(string id) =>
        Specs.First(s => s.Id == id);

    // ── Riposte Mark ─────────────────────────────────────────────────────

    private static int ApplyRiposteMark(string modDir)
    {
        var spec = Spec("RiposteMark");
        Pictos15Support.Create(modDir, spec, patchBp: PatchRiposteMark);
        return 1;
    }

    /// <summary>
    /// Clone vanilla Stay Marked (Mark-removed delegate re-infliction) and retune
    /// it to counterattacks: ProcessDealtRawDamages schedules the re-infliction
    /// only for a counter DamageReason (Counter 5, GradientCounter 8,
    /// RangeCounter 9, AoeCounter 10, JumpCounter 11) on a Marked target, and
    /// the delayed delegate callback also requires the hit that actually removed
    /// Mark to be a counter. That keeps multi-hit / stale bindings from
    /// re-Marking on non-counter hits while covering every counter type.
    /// </summary>
    private static void PatchRiposteMark(UAsset asset)
    {
        const string id = "RiposteMark";
        var damagesClass = FindImport(asset, "BlueprintGeneratedClass", "BP_BattleDamages_C")
            ?? EnsureClassImport(asset, "/Game/Gameplay/Battle/BP_BattleDamages", "BP_BattleDamages_C");
        var dmgReasonPtr = PropPtr(asset, "DamageReason", damagesClass);
        var eqByte = LuneSkillsKit.EnsureKismetMathFn(asset, "EqualEqual_ByteByte");
        var boolAnd = LuneSkillsKit.EnsureKismetMathFn(asset, "BooleanAND");
        var boolOr = LuneSkillsKit.EnsureKismetMathFn(asset, "BooleanOR");
        byte[] counterReasons = CounterDamageReasons;

        KismetExpression MakeCounterReasonCheck(Func<KismetExpression> readDamages)
        {
            KismetExpression? acc = null;
            foreach (var reason in counterReasons)
            {
                var readReason = new EX_Context
                {
                    ObjectExpression = readDamages(),
                    Offset = 0,
                    RValuePointer = ClonePtr(dmgReasonPtr),
                    ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(dmgReasonPtr) },
                };
                var check = new EX_CallMath
                {
                    StackNode = eqByte,
                    Parameters = new KismetExpression[] { readReason, new EX_ByteConst { Value = reason } },
                };
                acc = acc is null
                    ? check
                    : new EX_CallMath
                    {
                        StackNode = boolOr,
                        Parameters = new KismetExpression[] { acc, check },
                    };
            }
            return acc!;
        }

        // 1. ProcessDealtRawDamages: replace the donor's 50% RandomBool with
        //    any counter DamageReason (5, 8, 9, 10, 11).
        var pdr = Pictos15Support.FindFunction(asset, "ProcessDealtRawDamages")
            ?? throw new InvalidDataException(id + ": ProcessDealtRawDamages not found");
        var pdrStmts = pdr.ScriptBytecode!.ToList();
        var pdrStarts = PartyFiveKit.StatementStarts(asset, pdrStmts);

        EX_LetBool? randomLet = null;
        foreach (var st in pdrStmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (randomLet is not null) return;
                if (e is EX_LetBool lb && lb.AssignmentExpression is EX_CallMath cm
                    && ImportName(asset, cm.StackNode) == "RandomBool")
                    randomLet = lb;
            });
        if (randomLet is null)
            throw new InvalidDataException(id + ": donor RandomBool gate not found");

        EX_LocalOutVariable? battleDamagesRef = null;
        MayhemFixKit.Walk(pdrStmts, e =>
        {
            if (battleDamagesRef is null && e is EX_LocalOutVariable lov
                && FieldName(lov.Variable) == "BattleDamages")
                battleDamagesRef = (EX_LocalOutVariable)MayhemFixKit.CloneKismet(lov);
        });
        if (battleDamagesRef is null)
            throw new InvalidDataException(id + ": BattleDamages out-variable not found");

        randomLet.AssignmentExpression = MakeCounterReasonCheck(() =>
            (EX_LocalOutVariable)MayhemFixKit.CloneKismet(battleDamagesRef));

        pdr.ScriptBytecode = pdrStmts.ToArray();
        PartyFiveKit.RemapFlowOffsets(asset, pdr, pdrStarts);
        MayhemFixKit.RecalcContextSkips(asset, pdr);
        PartyFiveKit.VerifyJumps(asset, pdr);

        // 2. Delegate callback uber: require the hit that removed Mark to have
        //    been a counter too, so a stale binding cannot re-Mark later.
        var uber = GetUber(asset);
        var uberStmts = uber.ScriptBytecode!.ToList();
        var uberStarts = PartyFiveKit.StatementStarts(asset, uberStmts);
        var andLet = uberStmts.OfType<EX_LetBool>()
            .FirstOrDefault(s => s.AssignmentExpression is EX_CallMath cm
                && ImportName(asset, cm.StackNode) == "BooleanAND")
            ?? throw new InvalidDataException(id + ": delegate BooleanAND gate not found");
        var removedDamageLocal = LocalPtr(asset, uber, "K2Node_CustomEvent_BattleDamage");
        var counterCheck = MakeCounterReasonCheck(() =>
            new EX_LocalVariable { Variable = ClonePtr(removedDamageLocal) });
        andLet.AssignmentExpression = new EX_CallMath
        {
            StackNode = boolAnd,
            Parameters = new KismetExpression[] { andLet.AssignmentExpression, counterCheck },
        };
        uber.ScriptBytecode = uberStmts.ToArray();
        PartyFiveKit.RemapFlowOffsets(asset, uber, uberStarts);
        MayhemFixKit.RecalcContextSkips(asset, uber);
        PartyFiveKit.VerifyJumps(asset, uber);
    }

    // ── Lightning Mark I / II / III ─────────────────────────────────────

    private static int ApplyLightningMarks(string modDir)
    {
        int n = 0;
        for (int tier = 1; tier <= 3; tier++)
        {
            var spec = Spec("LightningMark" + tier);
            double mult = tier;
            string dbg = spec.Id;
            Pictos15Support.Create(modDir, spec,
                patchBp: asset => PatchLightningMark(asset, mult, dbg));
            n++;
        }
        return n;
    }

    private static void PatchLightningMark(UAsset asset, double multiplier, string debugName)
    {
        var fn = GetUber(asset);
        var stmts = fn.ScriptBytecode!.ToList();
        var starts = PartyFiveKit.StatementStarts(asset, stmts);

        var targetFetch = stmts.OfType<EX_Context>()
            .FirstOrDefault(s => CallName(s.ContextExpression) == "GetTargetCharacter")
            ?? throw new InvalidDataException(debugName + ": GetTargetCharacter statement not found");
        var notifyStmt = stmts.OfType<EX_Context>()
            .FirstOrDefault(s => CallName(s.ContextExpression) == "NotifyLuminaPassiveEffectBuff")
            ?? throw new InvalidDataException(debugName + ": Notify statement not found");
        int applyStmtIdx = 1;
        var condJump = stmts.OfType<EX_Jump>()
            .FirstOrDefault(j => j.CodeOffset == starts[applyStmtIdx])
            ?? throw new InvalidDataException(debugName + ": apply-block jump not found");
        var sourceCheck = stmts.OfType<EX_JumpIfNot>()
            .FirstOrDefault(j => j.BooleanExpression is EX_LocalVariable lv
                && FieldName(lv.Variable) == "CallFunc_IsBuffTarget_IsTarget")
            ?? throw new InvalidDataException(debugName + ": IsBuffTarget gate not found");

        // "Both players and enemies": ignore who applied the Mark. Redirect the
        // failed source-check jump onto the following class check instead of
        // returning (keeps bytecode size/idempotent offsets unchanged).
        int sourceCheckIdx = stmts.IndexOf(sourceCheck);
        sourceCheck.CodeOffset = starts[sourceCheckIdx + 1];

        var targetLocal = FindLocalPtr(asset, fn, "CallFunc_GetTargetCharacter_TargetCharacter");
        var wearerStats = FindInstanceVarPtr(asset, fn, "TargetCharacterStats");

        var helperDefault = EnsureDefaultObjectImport(asset, "/Game/Gameplay/Battle/FL_BattleHelpers", "FL_BattleHelpers_C", "Default__FL_BattleHelpers_C");
        var builderClass = EnsureClassImport(asset, "/Game/Gameplay/Battle/BP_BattleDamageBuilder", "BP_BattleDamageBuilder_C");
        var damagesClass = EnsureClassImport(asset, "/Game/Gameplay/Battle/BP_BattleDamages", "BP_BattleDamages_C");
        var ifaceClass = EnsureClassImport(asset, "/Game/Gameplay/Battle/IBattleDamageSource", "IBattleDamageSource_C");

        var builderLocal = EnsureLocal(asset, fn, "CallFunc_MakeDamageBuilder_ReturnValue",
            p => p is FObjectProperty, p => ((FObjectProperty)p).PropertyClass = builderClass);
        var damagesLocal = EnsureLocal(asset, fn, "CallFunc_DealDamages_BattleDamages",
            p => p is FObjectProperty, p => ((FObjectProperty)p).PropertyClass = damagesClass);
        var hasHitLocal = EnsureLocal(asset, fn, "CallFunc_DealDamages_HasHit",
            p => p is FBoolProperty);
        var stackCountLocal = EnsureIntLocal(asset, fn, "CallFunc_Batch02StackGuardCount");
        var busyLocal = EnsureLocal(asset, fn, "CallFunc_Batch02LoopBusy", p => p is FBoolProperty);
        var allowedLocal = EnsureLocal(asset, fn, "CallFunc_Batch02LoopAllowed", p => p is FBoolProperty);
        var eqInt = LuneSkillsKit.EnsureKismetMathFn(asset, "EqualEqual_IntInt");
        var notBool = LuneSkillsKit.EnsureKismetMathFn(asset, "Not_PreBool");
        var setStackInt = EnsureKismetObjectFn(asset, "KismetSystemLibrary", "SetIntPropertyByName");

        int retIdx = stmts.FindIndex(s => s is EX_Return);
        int endIdx = stmts.FindIndex(s => s is EX_EndOfScript);
        if (retIdx < 0 || endIdx != retIdx + 1)
            throw new InvalidDataException(debugName + ": unexpected ubergraph tail");
        uint retOff = starts[retIdx];
        uint newOff = starts[endIdx];
        condJump.CodeOffset = newOff;

        KismetExpression SetPassiveStack(int value) => new EX_CallMath
        {
            StackNode = setStackInt,
            Parameters = new KismetExpression[]
            {
                new EX_Self(),
                new EX_NameConst { Value = FName.FromString(asset, "StackCount") },
                new EX_IntConst { Value = value },
            },
        };
        // GetStackCount is void GetStackCount(out int StackCount): pass the
        // output local as its single parameter and leave the context result
        // empty. Calling it with zero arguments corrupts the Kismet VM frame
        // and crashes as soon as a Mark is applied (e.g. Clock Mark at turn start).
        var readStack = new EX_Context
        {
            ObjectExpression = new EX_Self(),
            Offset = 0,
            RValuePointer = EmptyPtr(),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetStackCount"),
                Parameters = new KismetExpression[] { LVar(stackCountLocal) },
            },
        };

        var block = new List<KismetExpression>
        {
            // Re-entrancy guard: if a Lumina strike from this passive triggers
            // another Mark application (e.g. Batch01 Luckless Mark), the nested
            // ProcessAddBuffAction sees StackCount == 2 and returns immediately.
            readStack,
            new EX_LetBool
            {
                VariableExpression = LVar(busyLocal),
                AssignmentExpression = new EX_CallMath
                {
                    StackNode = eqInt,
                    Parameters = new KismetExpression[] { LVar(stackCountLocal), new EX_IntConst { Value = 2 } },
                },
            },
            new EX_LetBool
            {
                VariableExpression = LVar(allowedLocal),
                AssignmentExpression = new EX_CallMath
                {
                    StackNode = notBool,
                    Parameters = new KismetExpression[] { LVar(busyLocal) },
                },
            },
            new EX_JumpIfNot
            {
                BooleanExpression = LVar(allowedLocal),
                CodeOffset = retOff,
            },
            SetPassiveStack(2),
            MayhemFixKit.CloneKismet(targetFetch),
            new EX_LetObj
            {
                VariableExpression = LVar(builderLocal),
                AssignmentExpression = new EX_Context
                {
                    ObjectExpression = new EX_ObjectConst { Value = helperDefault },
                    Offset = 0,
                    RValuePointer = ClonePtr(builderLocal),
                    ContextExpression = new EX_LocalVirtualFunction
                    {
                        VirtualFunctionName = FName.FromString(asset, "MakeDamageBuilder"),
                        Parameters = new KismetExpression[]
                        {
                            LVar(targetLocal),
                            new EX_ByteConst { Value = 4 }, // Lightning
                            new EX_DoubleConst { Value = multiplier },
                            new EX_DoubleConst { Value = 0.1 },
                            new EX_ObjToInterfaceCast
                            {
                                ClassPtr = ifaceClass,
                                Target = new EX_InstanceVariable { Variable = ClonePtr(wearerStats) },
                            },
                            new EX_ByteConst { Value = 6 }, // Lumina
                            new EX_StringConst { Value = debugName },
                            new EX_Self(),
                        },
                    },
                },
            },
            new EX_Context
            {
                ObjectExpression = LVar(builderLocal),
                Offset = 0,
                RValuePointer = EmptyPtr(),
                ContextExpression = new EX_LocalVirtualFunction
                {
                    VirtualFunctionName = FName.FromString(asset, "DealDamages"),
                    Parameters = new KismetExpression[]
                    {
                        LVar(hasHitLocal),
                        LVar(damagesLocal),
                    },
                },
            },
            MayhemFixKit.CloneKismet(notifyStmt),
            SetPassiveStack(1),
        };

        AppendBlock(asset, fn, block, retOff);
    }

    // ── Marked for Death ────────────────────────────────────────────────

    private static int ApplyMarkedForDeath(string modDir)
    {
        var spec = Spec("MarkedForDeath");
        Pictos15Support.Create(modDir, spec, patchBp: PatchMarkedForDeath);
        return 1;
    }

    private static void PatchMarkedForDeath(UAsset asset)
    {
        const string id = "MarkedForDeath";
        var fn = GetUber(asset);
        var stmts = fn.ScriptBytecode!.ToList();
        var starts = PartyFiveKit.StatementStarts(asset, stmts);

        var targetFetch = stmts.OfType<EX_Context>()
            .FirstOrDefault(s => CallName(s.ContextExpression) == "GetTargetCharacter")
            ?? throw new InvalidDataException(id + ": GetTargetCharacter not found");
        var spawnStmt = stmts.OfType<EX_LetObj>()
            .FirstOrDefault(s => ContainsCall(asset, s, "SpawnObject"))
            ?? throw new InvalidDataException(id + ": SpawnObject not found");
        var activateStmt = stmts.OfType<EX_Context>()
            .FirstOrDefault(s => CallName(s.ContextExpression) == "ActivateBuff")
            ?? throw new InvalidDataException(id + ": ActivateBuff not found");
        var notifyStmt = stmts.OfType<EX_Context>()
            .FirstOrDefault(s => CallName(s.ContextExpression) == "NotifyLuminaPassiveEffectBuff")
            ?? throw new InvalidDataException(id + ": Notify not found");
        var condJump = stmts.OfType<EX_Jump>()
            .FirstOrDefault(j => j.CodeOffset == starts[1])
            ?? throw new InvalidDataException(id + ": apply jump not found");

        var targetLocal = FindLocalPtr(asset, fn, "CallFunc_GetTargetCharacter_TargetCharacter");
        var cursedClass = EnsureClassImport(asset, "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Cursed", "BP_BattleBuff_Cursed_C");
        EnsureDefaultObjectImport(asset, "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Cursed", "BP_BattleBuff_Cursed_C", "Default__BP_BattleBuff_Cursed_C");

        var spawnLocal = EnsureLocal(asset, fn, "CallFunc_Batch02CursedSpawn",
            p => p is FObjectProperty, p => ((FObjectProperty)p).PropertyClass = cursedClass);

        var spawnClone = (EX_LetObj)MayhemFixKit.CloneKismet(spawnStmt);
        ((EX_LocalVariable)spawnClone.VariableExpression).Variable = ClonePtr(spawnLocal);
        MayhemFixKit.Walk(new[] { spawnClone }, e =>
        {
            if (e is EX_CallMath cm && ImportName(asset, cm.StackNode) == "SpawnObject"
                && cm.Parameters.Length >= 2)
            {
                if (cm.Parameters[0] is EX_ObjectConst oc) oc.Value = cursedClass;
                // Target stats as outer matches the vanilla AutoCurse spawn shape.
                cm.Parameters[1] = LVar(targetLocal);
            }
        });

        var setInt = EnsureKismetObjectFn(asset, "KismetSystemLibrary", "SetIntPropertyByName");
        var setDuration = new EX_CallMath
        {
            StackNode = setInt,
            Parameters = new KismetExpression[]
            {
                LVar(spawnLocal),
                new EX_NameConst { Value = FName.FromString(asset, "TurnDuration") },
                // Cursed decrements at turn start and dies at <=1; vanilla AutoCurse
                // uses 4 so the target dies on the third turn.
                new EX_IntConst { Value = 4 },
            },
        };

        var activateClone = (EX_Context)MayhemFixKit.CloneKismet(activateStmt);
        var activateVf = (EX_LocalVirtualFunction)activateClone.ContextExpression;
        if (activateVf.Parameters.Length < 4 || activateVf.Parameters[0] is not EX_LocalVariable spawnArg)
            throw new InvalidDataException(id + ": unexpected ActivateBuff shape");
        spawnArg.Variable = ClonePtr(spawnLocal);

        int retIdx = stmts.FindIndex(s => s is EX_Return);
        int endIdx = stmts.FindIndex(s => s is EX_EndOfScript);
        uint retOff = starts[retIdx];
        uint newOff = starts[endIdx];
        condJump.CodeOffset = newOff;

        var block = new List<KismetExpression> { MayhemFixKit.CloneKismet(targetFetch) };
        block.AddRange(BuildEnemyGate(asset, fn, targetLocal, retOff, id));
        block.AddRange(BuildBossGate(asset, fn, targetLocal, retOff, id));
        block.AddRange(BuildSkipIfHasBuff(asset, fn, targetLocal, cursedClass, retOff, id));
        block.Add(spawnClone);
        block.Add(setDuration);
        block.Add(activateClone);
        block.Add(MayhemFixKit.CloneKismet(notifyStmt));

        AppendBlock(asset, fn, block, retOff);
    }

    // ── Return To Sender ────────────────────────────────────────────────

    private static int ApplyReturnToSender(string modDir)
    {
        var spec = Spec("ReturnToSender");
        Pictos15Support.Create(modDir, spec, patchBp: PatchReturnToSender);
        return 1;
    }

    private static void PatchReturnToSender(UAsset asset)
    {
        const string id = "ReturnToSender";
        var fn = GetUber(asset);
        var stmts = fn.ScriptBytecode!.ToList();
        var starts = PartyFiveKit.StatementStarts(asset, stmts);

        var sourceFetchStmt = stmts.OfType<EX_Context>()
            .FirstOrDefault(s => CallName(s.ContextExpression) == "GetSourceCharacter")
            ?? throw new InvalidDataException(id + ": GetSourceCharacter not found");
        var sourceFetchClone = MayhemFixKit.CloneKismet(sourceFetchStmt);
        var targetFetchStmt = stmts.OfType<EX_Context>()
            .FirstOrDefault(s => CallName(s.ContextExpression) == "GetTargetCharacter")
            ?? throw new InvalidDataException(id + ": GetTargetCharacter not found");
        var spawnStmt = stmts.OfType<EX_LetObj>()
            .FirstOrDefault(s => ContainsCall(asset, s, "SpawnObject"))
            ?? throw new InvalidDataException(id + ": SpawnObject not found");
        var activateStmt = stmts.OfType<EX_Context>()
            .FirstOrDefault(s => CallName(s.ContextExpression) == "ActivateBuff")
            ?? throw new InvalidDataException(id + ": ActivateBuff not found");
        var notifyStmt = stmts.OfType<EX_Context>()
            .FirstOrDefault(s => CallName(s.ContextExpression) == "NotifyLuminaPassiveEffectBuff")
            ?? throw new InvalidDataException(id + ": Notify not found");
        var condJump = stmts.OfType<EX_Jump>()
            .FirstOrDefault(j => j.CodeOffset == starts[1])
            ?? throw new InvalidDataException(id + ": apply jump not found");
        var sourceCheck = stmts.OfType<EX_LocalVirtualFunction>()
            .FirstOrDefault(vf => vf.VirtualFunctionName.ToString() == "IsBuffTarget")
            ?? throw new InvalidDataException(id + ": IsBuffTarget call not found");
        if (sourceCheck.Parameters.Length < 2 || sourceCheck.Parameters[0] is not EX_LocalVariable srcArg)
            throw new InvalidDataException(id + ": IsBuffTarget shape unexpected");

        var targetLocal = FindLocalPtr(asset, fn, "CallFunc_GetTargetCharacter_TargetCharacter");
        var sourceLocal = FindLocalPtr(asset, fn, "CallFunc_GetSourceCharacter_SourceCharacter");
        var wearerStats = FindInstanceVarPtr(asset, fn, "TargetCharacterStats");
        var markedClass = FindImport(asset, "BlueprintGeneratedClass", "BP_BattleBuff_Marked_C")
            ?? EnsureClassImport(asset, "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Marked", "BP_BattleBuff_Marked_C");

        // Condition: target of the added Mark is the wearer (not source == wearer).
        var condVf = (EX_LocalVirtualFunction)sourceFetchStmt.ContextExpression;
        condVf.VirtualFunctionName = FName.FromString(asset, "GetTargetCharacter");
        ((EX_LocalVariable)condVf.Parameters[0]).Variable = ClonePtr(targetLocal);
        srcArg.Variable = ClonePtr(targetLocal);
        _ = targetFetchStmt;

        var spawnLocal = EnsureLocal(asset, fn, "CallFunc_Batch02ReflectMarkSpawn",
            p => p is FObjectProperty, p => ((FObjectProperty)p).PropertyClass = markedClass);
        var spawnClone = (EX_LetObj)MayhemFixKit.CloneKismet(spawnStmt);
        ((EX_LocalVariable)spawnClone.VariableExpression).Variable = ClonePtr(spawnLocal);
        MayhemFixKit.Walk(new[] { spawnClone }, e =>
        {
            if (e is EX_CallMath cm && ImportName(asset, cm.StackNode) == "SpawnObject"
                && cm.Parameters.Length >= 1 && cm.Parameters[0] is EX_ObjectConst oc)
                oc.Value = markedClass;
        });

        var activateClone = (EX_Context)MayhemFixKit.CloneKismet(activateStmt);
        ((EX_LocalVariable)activateClone.ObjectExpression).Variable = ClonePtr(sourceLocal);
        var activateVf = (EX_LocalVirtualFunction)activateClone.ContextExpression;
        if (activateVf.Parameters.Length < 4 || activateVf.Parameters[0] is not EX_LocalVariable spawnArg)
            throw new InvalidDataException(id + ": ActivateBuff shape unexpected");
        spawnArg.Variable = ClonePtr(spawnLocal);
        // Keep caster = wearer stats in arg 2 (InstanceVariable TargetCharacterStats).
        _ = wearerStats;

        // Resize check: condition edits should be size-neutral. Remap if not.
        RemapIfResized(asset, fn, starts);

        var curStmts = fn.ScriptBytecode!.ToList();
        var curStarts = PartyFiveKit.StatementStarts(asset, curStmts);
        int retIdx = curStmts.FindIndex(s => s is EX_Return);
        int endIdx = curStmts.FindIndex(s => s is EX_EndOfScript);
        uint retOff = curStarts[retIdx];
        uint newOff = curStarts[endIdx];
        condJump.CodeOffset = newOff;

        var block = new List<KismetExpression> { sourceFetchClone };
        block.AddRange(BuildEnemyGate(asset, fn, sourceLocal, retOff, id));
        block.Add(spawnClone);
        block.Add(activateClone);
        block.Add(MayhemFixKit.CloneKismet(notifyStmt));
        AppendBlock(asset, fn, block, retOff);
    }

    // ── Enraging Mark ───────────────────────────────────────────────────

    private static int ApplyEnragingMark(string modDir)
    {
        var spec = Spec("EnragingMark");
        Pictos15Support.Create(modDir, spec, patchBp: asset => PatchBuffOnMark(asset, spawnPowerful: false));

        // Second passive: Powerful for 1 turn on the same Mark.
        ClonePictoBp(modDir, "BP_LU_RushOnPowerful", EnragingPowerfulStem,
            asset => PatchBuffOnMark(asset, spawnPowerful: true),
            cdoId: "EnragingMark", cdoName: spec.DisplayName, cdoDesc: spec.Description);

        // Third passive: +50% damage against Marked enemies.
        ClonePictoBp(modDir, "BP_LU_25PercentMoreDamageOnBurnEnemies", EnragingDamageStem,
            PatchEnragingDamage, cdoId: "EnragingMark", cdoName: spec.DisplayName, cdoDesc: spec.Description);

        AddBalancingRow(modDir, "BurnAffinity_DamageIncrease", EnragingDamageKey, 0.5f);

        var pePath = PictosCreateKit.FindAsset(modDir, "DT_PassiveEffects.uasset")
            ?? throw new FileNotFoundException("DT_PassiveEffects");
        var pe = new DataTableEditor(pePath);
        if (!pe.TryGetRow("EnragingMark", out var row))
            throw new InvalidDataException("EnragingMark passive row missing");
        Pictos15Support.SetBattleBuffs(pe, row, new[]
        {
            ($"{Pictos15Support.PassiveGameDir}/BP_LU_EnragingMark", "BP_LU_EnragingMark_C"),
            ($"{Pictos15Support.PassiveGameDir}/{EnragingPowerfulStem}", EnragingPowerfulStem + "_C"),
            ($"{Pictos15Support.PassiveGameDir}/{EnragingDamageStem}", EnragingDamageStem + "_C"),
        });
        DedupeSoftObjectPaths(pe.Asset);
        pe.Save(pePath);
        return 1;
    }

    private static void PatchBuffOnMark(UAsset asset, bool spawnPowerful)
    {
        const string id = "EnragingMark";
        var fn = GetUber(asset);
        var stmts = fn.ScriptBytecode!.ToList();
        var oldStarts = PartyFiveKit.StatementStarts(asset, stmts);

        var markedClass = EnsureClassImport(asset, "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Marked", "BP_BattleBuff_Marked_C");
        var powerfulClass = FindImport(asset, "BlueprintGeneratedClass", "BP_BattleBuff_Powerful_125_C")
            ?? EnsureClassImport(asset, "/Game/Gameplay/Buffs/StatsBuffs/BP_BattleBuff_Powerful_125", "BP_BattleBuff_Powerful_125_C");
        var speedClass = FindImport(asset, "BlueprintGeneratedClass", "BP_BattleBuff_Speed_C")
            ?? EnsureClassImport(asset, "/Game/Gameplay/Buffs/ParentClasses/BP_BattleBuff_Speed", "BP_BattleBuff_Speed_C");

        // Trigger class: Marked.
        int classSwaps = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_CallMath cm && ImportName(asset, cm.StackNode) == "EqualEqual_ClassClass"
                    && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_ObjectConst oc)
                {
                    oc.Value = markedClass;
                    classSwaps++;
                }
            });
        if (classSwaps != 1)
            throw new InvalidDataException($"{id}: expected 1 class check, patched {classSwaps}");

        // Spawn class: Rush or Powerful.
        int spawnSwaps = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_CallMath cm && ImportName(asset, cm.StackNode) == "SpawnObject"
                    && cm.Parameters.Length >= 1 && cm.Parameters[0] is EX_ObjectConst oc)
                {
                    oc.Value = spawnPowerful ? powerfulClass : speedClass;
                    spawnSwaps++;
                }
            });
        if (spawnSwaps != 1)
            throw new InvalidDataException($"{id}: expected 1 SpawnObject, patched {spawnSwaps}");

        // Bypass the outer-action-chain guard: Mark may be applied inside a skill action chain.
        var chainGate = stmts.OfType<EX_JumpIfNot>()
            .FirstOrDefault(j => j.BooleanExpression is EX_LocalVariable lv
                && FieldName(lv.Variable) == "CallFunc_Not_PreBool_ReturnValue")
            ?? throw new InvalidDataException(id + ": chain gate not found");
        int chainIdx = stmts.IndexOf(chainGate);
        chainGate.CodeOffset = oldStarts[chainIdx + 1];

        // TurnDuration = 1 (was copied from the triggering buff's duration).
        EX_CallMath? setInt = null;
        foreach (var st in stmts)
        {
            if (st is EX_CallMath cm && ImportName(asset, cm.StackNode) == "SetIntPropertyByName"
                && cm.Parameters.Length == 3 && cm.Parameters[1] is EX_NameConst nc
                && nc.Value.ToString() == "TurnDuration")
            {
                setInt = cm;
                break;
            }
        }
        if (setInt is null) throw new InvalidDataException(id + ": SetIntPropertyByName(TurnDuration) not found");
        setInt.Parameters[2] = new EX_IntConst { Value = 1 };

        fn.ScriptBytecode = stmts.ToArray();
        // The TurnDuration argument shrank (Context -> IntConst): remap existing jumps.
        PartyFiveKit.RemapFlowOffsets(asset, fn, oldStarts);
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);

        // Enemy-only gate before ActivateBuff: target.GetCharacterBattleBase().Enemy?
        var curStmts = fn.ScriptBytecode!.ToList();
        var curStarts = PartyFiveKit.StatementStarts(asset, curStmts);
        var activateStmt = curStmts.OfType<EX_Context>()
            .FirstOrDefault(s => CallName(s.ContextExpression) == "ActivateBuff")
            ?? throw new InvalidDataException(id + ": ActivateBuff not found");
        int activateIdx = curStmts.IndexOf(activateStmt);
        var targetLocal = FindLocalPtr(asset, fn, "CallFunc_GetTargetCharacter_TargetCharacter");
        int retIdx = curStmts.FindIndex(s => s is EX_Return);
        uint retOff = curStarts[retIdx];
        var gate = BuildEnemyGate(asset, fn, targetLocal, retOff, id).ToList();
        if (gate.Count == 0) throw new InvalidDataException(id + ": empty enemy gate");

        uint insertSize = (uint)gate.Sum(x => x.GetSize(asset));
        curStmts.InsertRange(activateIdx, gate);
        fn.ScriptBytecode = curStmts.ToArray();
        PartyFiveKit.RemapOffsetsForInsertion(asset, fn, curStarts, activateIdx, insertSize, gate.Count);
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    private static void PatchEnragingDamage(UAsset asset)
    {
        var names = asset.GetNameMapIndexList();
        for (int i = 0; i < names.Count; i++)
        {
            var s = names[i]?.Value;
            if (string.IsNullOrEmpty(s)) continue;
            var next = s
                .Replace("BurnAffinity_DamageIncrease", EnragingDamageKey, StringComparison.Ordinal)
                .Replace("BP_BattleBuff_Burn", "BP_BattleBuff_Marked", StringComparison.Ordinal);
            if (next != s) asset.SetNameReference(i, FString.FromString(next));
        }
    }

    // ── shared bytecode helpers ─────────────────────────────────────────

    private static void AppendBlock(UAsset asset, FunctionExport fn, List<KismetExpression> block, uint returnOffset)
    {
        var stmts = fn.ScriptBytecode!.ToList();
        int endIdx = stmts.FindIndex(s => s is EX_EndOfScript);
        if (endIdx < 0) throw new InvalidDataException("EndOfScript not found");
        if (endIdx == 0 || stmts[endIdx - 1] is not EX_Return)
            throw new InvalidDataException("EndOfScript is not preceded by Return");
        var full = new List<KismetExpression>(block) { new EX_Jump { CodeOffset = returnOffset } };
        stmts.InsertRange(endIdx, full);
        fn.ScriptBytecode = stmts.ToArray();
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    private static void RemapIfResized(UAsset asset, FunctionExport fn, List<uint> oldStarts)
    {
        var newStmts = fn.ScriptBytecode!.ToList();
        var newStarts = PartyFiveKit.StatementStarts(asset, newStmts);
        bool same = oldStarts.Count == newStarts.Count
            && Enumerable.Range(0, oldStarts.Count).All(i => oldStarts[i] == newStarts[i]);
        if (same) return;
        if (oldStarts.Count != newStarts.Count)
            throw new InvalidDataException("statement count changed unexpectedly");
        PartyFiveKit.RemapFlowOffsets(asset, fn, oldStarts);
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    /// <summary>Gate statements: continue only if statsLocal belongs to the enemy team.</summary>
    private static List<KismetExpression> BuildEnemyGate(UAsset asset, FunctionExport fn,
        KismetPropertyPointer statsLocal, uint returnOffset, string tag)
    {
        var battleBaseClass = EnsureClassImport(asset,
            "/Game/jRPGTemplate/Blueprints/Basics/BP_jRPG_Character_Battle_Base",
            "BP_jRPG_Character_Battle_Base_C");
        var battleBaseLocal = EnsureLocal(asset, fn, "CallFunc_Batch02BattleBase",
            p => p is FObjectProperty, p => ((FObjectProperty)p).PropertyClass = battleBaseClass);
        var validLocal = EnsureLocal(asset, fn, "CallFunc_Batch02BattleBaseValid", p => p is FBoolProperty);
        var flagLocal = EnsureLocal(asset, fn, "CallFunc_Batch02GateFlag", p => p is FBoolProperty);

        var enemyProp = PropPtr(asset, "Enemy?", battleBaseClass);
        return new List<KismetExpression>
        {
            new EX_Context
            {
                ObjectExpression = LVar(statsLocal),
                Offset = 0,
                RValuePointer = EmptyPtr(),
                ContextExpression = new EX_LocalVirtualFunction
                {
                    VirtualFunctionName = FName.FromString(asset, "GetCharacterBattleBase"),
                    Parameters = new KismetExpression[]
                    {
                        LVar(battleBaseLocal),
                        LVar(validLocal),
                    },
                },
            },
            new EX_JumpIfNot
            {
                BooleanExpression = LVar(validLocal),
                CodeOffset = returnOffset,
            },
            BoolPropertyReadLet(asset, flagLocal, battleBaseLocal, enemyProp),
            // Continue only when Enemy? == true; players/allies jump to Return.
            new EX_JumpIfNot
            {
                BooleanExpression = LVar(flagLocal),
                CodeOffset = returnOffset,
            },
        };
    }

    /// <summary>Gate statements: skip bosses (IsBoss flag + boss archetypes).</summary>
    private static List<KismetExpression> BuildBossGate(UAsset asset, FunctionExport fn,
        KismetPropertyPointer statsLocal, uint returnOffset, string tag)
    {
        var statsClass = EnsureClassImport(asset,
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats",
            "AC_jRPG_CharacterBattleStats_C");
        var flagLocal = EnsureLocal(asset, fn, "CallFunc_Batch02GateFlag", p => p is FBoolProperty);
        var allowedLocal = EnsureLocal(asset, fn, "CallFunc_Batch02GateAllowed", p => p is FBoolProperty);
        var notBool = LuneSkillsKit.EnsureKismetMathFn(asset, "Not_PreBool");
        var block = new List<KismetExpression>();

        // IsBoss CDO flag.
        var isBossProp = PropPtr(asset, "IsBoss", statsClass);
        block.Add(BoolPropertyReadLet(asset, flagLocal, statsLocal, isBossProp));
        block.AddRange(NotAndJump(flagLocal, allowedLocal, notBool, returnOffset));

        // Boss-like archetypes.
        var isOfArchetype = FName.FromString(asset, "IsOfArchetype");
        foreach (var (name, path) in BossArchetypes)
        {
            block.Add(new EX_LetBool
            {
                VariableExpression = LVar(flagLocal),
                AssignmentExpression = new EX_Context
                {
                    ObjectExpression = LVar(statsLocal),
                    Offset = 0,
                    RValuePointer = ClonePtr(flagLocal),
                    ContextExpression = new EX_LocalVirtualFunction
                    {
                        VirtualFunctionName = isOfArchetype,
                        Parameters = new KismetExpression[]
                        {
                            new EX_SoftObjectConst { Value = new EX_StringConst { Value = path } },
                        },
                    },
                },
            });
            block.AddRange(NotAndJump(flagLocal, allowedLocal, notBool, returnOffset));
        }
        return block;
    }

    /// <summary>Skip if target already has the given buff class (refresh/stacking guard).</summary>
    private static List<KismetExpression> BuildSkipIfHasBuff(UAsset asset, FunctionExport fn,
        KismetPropertyPointer statsLocal, FPackageIndex buffClass,
        uint returnOffset, string tag)
    {
        var statsClass = EnsureClassImport(asset,
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats",
            "AC_jRPG_CharacterBattleStats_C");
        var hasLocal = EnsureLocal(asset, fn, "CallFunc_Batch02HasBuff", p => p is FBoolProperty);
        var allowedLocal = EnsureLocal(asset, fn, "CallFunc_Batch02GateAllowed", p => p is FBoolProperty);
        var notBool = LuneSkillsKit.EnsureKismetMathFn(asset, "Not_PreBool");
        var buffCompProp = PropPtr(asset, "BattleBuffComponent", statsClass);
        var buffCompRead = new EX_Context
        {
            ObjectExpression = LVar(statsLocal),
            Offset = 0,
            RValuePointer = ClonePtr(buffCompProp),
            ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(buffCompProp) },
        };
        var hasCall = new EX_Context
        {
            ObjectExpression = buffCompRead,
            Offset = 0,
            RValuePointer = ClonePtr(hasLocal),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "HasBuffOfClass"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = buffClass } },
            },
        };
        var result = new List<KismetExpression>
        {
            new EX_LetBool
            {
                VariableExpression = LVar(hasLocal),
                AssignmentExpression = hasCall,
            },
        };
        result.AddRange(NotAndJump(hasLocal, allowedLocal, notBool, returnOffset));
        return result;
    }

    private static EX_LetBool BoolPropertyReadLet(UAsset asset, KismetPropertyPointer dest,
        KismetPropertyPointer objLocal, KismetPropertyPointer prop)
    {
        return new EX_LetBool
        {
            VariableExpression = LVar(dest),
            AssignmentExpression = new EX_Context
            {
                ObjectExpression = LVar(objLocal),
                Offset = 0,
                RValuePointer = ClonePtr(prop),
                ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(prop) },
            },
        };
    }

    private static IEnumerable<KismetExpression> NotAndJump(KismetPropertyPointer flag,
        KismetPropertyPointer allowed, FPackageIndex notBool, uint returnOffset)
    {
        yield return new EX_LetBool
        {
            VariableExpression = LVar(allowed),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = notBool,
                Parameters = new KismetExpression[] { LVar(flag) },
            },
        };
        yield return new EX_JumpIfNot
        {
            BooleanExpression = LVar(allowed),
            CodeOffset = returnOffset,
        };
    }

    private static KismetExpression LVar(KismetPropertyPointer ptr) =>
        new EX_LocalVariable { Variable = ClonePtr(ptr) };

    private static bool ContainsCall(UAsset asset, KismetExpression stmt, string funcName)
    {
        bool found = false;
        MayhemFixKit.Walk(new[] { stmt }, e =>
        {
            if (found) return;
            if (e is EX_FinalFunction ff && ff.StackNode.IsImport()
                && ImportName(asset, ff.StackNode) == funcName)
                found = true;
            else if (e is EX_LocalVirtualFunction lvf && lvf.VirtualFunctionName.ToString() == funcName)
                found = true;
            else if (e is EX_VirtualFunction vf && vf.VirtualFunctionName.ToString() == funcName)
                found = true;
        });
        return found;
    }

    private static string? CallName(KismetExpression? e) =>
        e is EX_LocalVirtualFunction vf ? vf.VirtualFunctionName.ToString()
        : e is EX_VirtualFunction v ? v.VirtualFunctionName.ToString()
        : null;

    private static string ImportName(UAsset asset, FPackageIndex? idx) =>
        idx is not null && idx.IsImport() && Math.Abs(idx.Index) - 1 < asset.Imports.Count
            ? asset.Imports[Math.Abs(idx.Index) - 1].ObjectName.ToString()
            : "";

    private static FunctionExport GetUber(UAsset asset) =>
        Pictos15Support.FindUbergraph(asset)
        ?? throw new InvalidDataException("ubergraph function not found");

    private static string? FieldName(KismetPropertyPointer? p) =>
        PartyFiveKit.FieldName(p);

    private static KismetPropertyPointer ClonePtr(KismetPropertyPointer ptr)
    {
        if (ptr?.New is null)
            return EmptyPtr();
        return new KismetPropertyPointer(new FFieldPath(
            ptr.New.Path.Select(n => n).ToArray(), ptr.New.ResolvedOwner));
    }

    private static KismetPropertyPointer EmptyPtr() =>
        new(new FFieldPath(Array.Empty<FName>(), FPackageIndex.FromRawIndex(0)));

    private static KismetPropertyPointer LocalPtr(UAsset asset, FunctionExport fn, string name) =>
        new(new FFieldPath(new[] { FName.FromString(asset, name) },
            FPackageIndex.FromExport(asset.Exports.IndexOf(fn))));

    private static KismetPropertyPointer PropPtr(UAsset asset, string name, FPackageIndex owner) =>
        new(new FFieldPath(new[] { FName.FromString(asset, name) }, owner));

    private static KismetPropertyPointer FindLocalPtr(UAsset asset, FunctionExport fn, string name)
    {
        KismetPropertyPointer? hit = null;
        if (fn.ScriptBytecode is not null)
            MayhemFixKit.Walk(fn.ScriptBytecode, e =>
            {
                if (hit is null && e is EX_LocalVariable lv && FieldName(lv.Variable) == name)
                    hit = ClonePtr(lv.Variable);
            });
        return hit ?? LocalPtr(asset, fn, name);
    }

    private static KismetPropertyPointer FindInstanceVarPtr(UAsset asset, FunctionExport fn, string name)
    {
        KismetPropertyPointer? hit = null;
        if (fn.ScriptBytecode is not null)
            MayhemFixKit.Walk(fn.ScriptBytecode, e =>
            {
                if (hit is null && e is EX_InstanceVariable iv && FieldName(iv.Variable) == name)
                    hit = ClonePtr(iv.Variable);
            });
        return hit ?? throw new InvalidDataException("instance variable not found: " + name);
    }

    private static object ShallowClone(object o) =>
        o.GetType().GetMethod("MemberwiseClone",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(o, null)!;

    private static KismetPropertyPointer EnsureLocal(UAsset asset, FunctionExport fn, string name,
        Func<FProperty, bool> matches, Action<FProperty>? configure = null)
    {
        var ptr = LocalPtr(asset, fn, name);
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        if (props.Any(p => p.Name.ToString() == name))
        {
            var existing = props.First(p => p.Name.ToString() == name);
            configure?.Invoke(existing);
            return ptr;
        }
        FProperty? tpl = props.FirstOrDefault(p => matches(p) && (p.PropertyFlags & EPropertyFlags.CPF_Parm) == 0);
        if (tpl is null)
            foreach (var f in asset.Exports.OfType<FunctionExport>())
            {
                tpl = (f.LoadedProperties ?? Array.Empty<FProperty>())
                    .FirstOrDefault(p => matches(p) && (p.PropertyFlags & EPropertyFlags.CPF_Parm) == 0);
                if (tpl is not null) break;
            }
        tpl ??= props.FirstOrDefault(matches)
            ?? asset.Exports.OfType<FunctionExport>()
                .SelectMany(f => f.LoadedProperties ?? Array.Empty<FProperty>())
                .FirstOrDefault(matches)
            ?? throw new InvalidDataException($"no local template for {name} in {fn.ObjectName}");
        var prop = (FProperty)ShallowClone(tpl);
        prop.Name = FName.FromString(asset, name);
        prop.PropertyFlags = EPropertyFlags.CPF_None;
        prop.RepIndex = 0;
        configure?.Invoke(prop);
        props.Add(prop);
        fn.LoadedProperties = props.ToArray();
        return ptr;
    }

    private static KismetPropertyPointer EnsureIntLocal(UAsset asset, FunctionExport fn, string name)
    {
        var ptr = LocalPtr(asset, fn, name);
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        if (props.Any(p => p.Name.ToString() == name)) return ptr;
        FProperty? tpl = props.FirstOrDefault(p =>
            p is FGenericProperty gp && gp.SerializedType.ToString() == "IntProperty"
            && (p.PropertyFlags & EPropertyFlags.CPF_Parm) == 0);
        FProperty prop;
        if (tpl is not null)
        {
            prop = (FProperty)ShallowClone(tpl);
        }
        else
        {
            prop = new FGenericProperty
            {
                SerializedType = FName.FromString(asset, "IntProperty"),
                ElementSize = 4,
            };
        }
        prop.Name = FName.FromString(asset, name);
        prop.PropertyFlags = EPropertyFlags.CPF_None;
        prop.RepIndex = 0;
        props.Add(prop);
        fn.LoadedProperties = props.ToArray();
        return ptr;
    }

    private static void DedupeSoftObjectPaths(UAsset asset)
    {
        if (asset.SoftObjectPathList is not { Count: > 0 } list) return;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var kept = new List<FSoftObjectPath>();
        foreach (var p in list)
        {
            var key = $"{p.AssetPath.PackageName}|{p.AssetPath.AssetName}|{p.SubPathString}";
            if (seen.Add(key)) kept.Add(p);
        }
        if (kept.Count == list.Count) return;
        list.Clear();
        list.AddRange(kept);
    }

    private static FPackageIndex EnsurePackageImport(UAsset asset, string packagePath)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == packagePath && imp.ClassName.ToString() == "Package")
                return FPackageIndex.FromImport(i);
        }
        return asset.AddImport(new Import("/Script/CoreUObject", "Package",
            FPackageIndex.FromRawIndex(0), packagePath, false, asset));
    }

    private static FPackageIndex EnsureClassImport(UAsset asset, string packagePath, string className)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == className && imp.ClassName.ToString() == "BlueprintGeneratedClass")
                return FPackageIndex.FromImport(i);
        }
        var pkg = EnsurePackageImport(asset, packagePath);
        return asset.AddImport(new Import("/Script/Engine", "BlueprintGeneratedClass",
            pkg, className, false, asset));
    }

    private static FPackageIndex EnsureDefaultObjectImport(UAsset asset, string packagePath,
        string className, string defaultName)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == defaultName && imp.ClassName.ToString() == className)
                return FPackageIndex.FromImport(i);
        }
        var pkg = EnsurePackageImport(asset, packagePath);
        return asset.AddImport(new Import(packagePath, className, pkg, defaultName, false, asset));
    }

    private static FPackageIndex? FindImport(UAsset asset, string className, string objectName)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
            if (asset.Imports[i].ObjectName.ToString() == objectName
                && asset.Imports[i].ClassName.ToString() == className)
                return FPackageIndex.FromImport(i);
        return null;
    }

    private static FPackageIndex EnsureKismetObjectFn(UAsset asset, string libraryName, string funcName)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() != funcName) continue;
            if (imp.OuterIndex is { } oi && oi.IsImport()
                && asset.Imports[Math.Abs(oi.Index) - 1].ObjectName.ToString() == libraryName)
                return FPackageIndex.FromImport(i);
        }
        FPackageIndex libIdx = FPackageIndex.FromRawIndex(0);
        bool foundLib = false;
        for (int i = 0; i < asset.Imports.Count; i++)
            if (asset.Imports[i].ObjectName.ToString() == libraryName
                && asset.Imports[i].ClassName.ToString() == "Class")
            {
                libIdx = FPackageIndex.FromImport(i);
                foundLib = true;
                break;
            }
        if (!foundLib)
        {
            var pkg = EnsurePackageImport(asset, "/Script/Engine");
            libIdx = asset.AddImport(new Import("/Script/CoreUObject", "Class",
                pkg, libraryName, false, asset));
        }
        return asset.AddImport(new Import("/Script/CoreUObject", "Object",
            libIdx, funcName, false, asset));
    }

    private static void ClonePictoBp(string modDir, string donorName, string newStem,
        Action<UAsset> patch, string? cdoId = null, string? cdoName = null, string? cdoDesc = null)
    {
        PictosCreateKit.EnsureExtracted(donorName);
        var src = FileCopy.FindTablesAsset(donorName + ".uasset")
            ?? throw new FileNotFoundException("donor BP not found: " + donorName);
        var dest = Path.Combine(modDir, Pictos15Support.PassiveDir, newStem + ".uasset");
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        PictosCreateKit.CopyPair(src, dest);
        var asset = PictosCreateKit.OpenAsset(dest);
        PictosCreateKit.RetargetPackage(asset, dest, donorName, newStem);
        patch(asset);
        if (cdoId is not null)
            Pictos15Support.RetargetCdoDisplay(asset, cdoId, cdoName ?? "", cdoDesc ?? "");
        asset.Write(dest);
    }

    private static void AddBalancingRow(string modDir, string cloneFrom, string key, float value)
    {
        var path = PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset")
            ?? throw new FileNotFoundException("DT_Balancing_Luminas");
        var ed = new DataTableEditor(path);
        if (!ed.HasRow(key))
        {
            if (!ed.HasRow(cloneFrom))
                throw new InvalidDataException("balancing template row missing: " + cloneFrom);
            ed.CloneRow(cloneFrom, key);
        }
        ed.Apply(new JObject { [key] = new JObject { ["FloatValue"] = value } }.ToString());
        ed.Save(path);
    }

    private static string BpPath(string modDir, string stem) =>
        Path.Combine(modDir, Pictos15Support.PassiveDir, stem + ".uasset");

    private static UAsset OpenBp(string modDir, string stem) =>
        PictosCreateKit.OpenAsset(BpPath(modDir, stem));

    private static IEnumerable<FunctionExport> Fns(UAsset asset) =>
        asset.Exports.OfType<FunctionExport>().Where(f => f.ScriptBytecode is not null);

    private static bool HasExpr(UAsset asset, FunctionExport fn, Predicate<KismetExpression> pred)
    {
        bool hit = false;
        MayhemFixKit.Walk(fn.ScriptBytecode!, e => { if (!hit && pred(e)) hit = true; });
        return hit;
    }

    private static bool JumpsValid(UAsset asset)
    {
        try
        {
            foreach (var fn in Fns(asset)) PartyFiveKit.VerifyJumps(asset, fn);
            return true;
        }
        catch { return false; }
    }

    private static bool HasImport(UAsset asset, string objName, string? cls = null) =>
        asset.Imports.Any(i => i.ObjectName.ToString() == objName
            && (cls is null || i.ClassName.ToString() == cls));

    private static bool HasLocal(FunctionExport fn, string name) =>
        (fn.LoadedProperties ?? Array.Empty<FProperty>()).Any(p => p.Name.ToString() == name);

    private static bool EntryOffsetsValid(UAsset asset)
    {
        try
        {
            var uber = GetUber(asset);
            int uberExport = asset.Exports.IndexOf(uber);
            var starts = new HashSet<uint>(PartyFiveKit.StatementStarts(asset, uber.ScriptBytecode!));
            foreach (var fn in asset.Exports.OfType<FunctionExport>())
            {
                if (ReferenceEquals(fn, uber) || fn.ScriptBytecode is null) continue;
                bool bad = false;
                MayhemFixKit.Walk(fn.ScriptBytecode, e =>
                {
                    if (e is EX_LocalFinalFunction lf && lf.StackNode is not null
                        && !lf.StackNode.IsImport() && lf.StackNode.Index - 1 == uberExport)
                        foreach (var p in lf.Parameters)
                            if (p is EX_IntConst ic && !starts.Contains((uint)ic.Value)) bad = true;
                });
                if (bad) return false;
            }
            return true;
        }
        catch { return false; }
    }

    private static List<uint> FlowTargets(UAsset asset, FunctionExport fn)
    {
        var targets = new List<uint>();
        MayhemFixKit.Walk(fn.ScriptBytecode ?? Array.Empty<KismetExpression>(), e =>
        {
            switch (e)
            {
                case EX_Jump j: targets.Add(j.CodeOffset); break;
                case EX_JumpIfNot jn: targets.Add(jn.CodeOffset); break;
                case EX_PushExecutionFlow pf: targets.Add(pf.PushingAddress); break;
                case EX_SwitchValue sv:
                    targets.Add(sv.EndGotoOffset);
                    foreach (var c in sv.Cases ?? Array.Empty<FKismetSwitchCase>()) targets.Add(c.NextOffset);
                    break;
            }
        });
        return targets;
    }

    private static string LocalExprName(KismetExpression? e) =>
        e switch
        {
            EX_LocalVariable lv => FieldName(lv.Variable) ?? "",
            EX_InstanceVariable iv => FieldName(iv.Variable) ?? "",
            EX_LocalOutVariable lov => FieldName(lov.Variable) ?? "",
            _ => "",
        };

    private static bool IsLocalRef(KismetExpression? e, string name) =>
        e is EX_LocalVariable lv && FieldName(lv.Variable) == name;

    private static bool IsCallMath(UAsset asset, KismetExpression? e, string fnName) =>
        e is EX_CallMath cm && ImportName(asset, cm.StackNode) == fnName;

    private static bool IsPropertyRead(UAsset asset, KismetExpression? e, string propName)
    {
        if (e is not EX_Context ctx) return false;
        if (ctx.ContextExpression is EX_InstanceVariable iv
            && FieldName(iv.Variable) == propName) return true;
        return false;
    }

    private static bool IsCallLocal(KismetExpression? e, string name) =>
        e is EX_LocalVirtualFunction lv && lv.VirtualFunctionName.ToString() == name;

    private static bool HasCallExpr(UAsset asset, KismetExpression e, string name)
    {
        bool hit = false;
        MayhemFixKit.Walk(new[] { e }, x =>
        {
            if (hit) return;
            if (x is EX_CallMath cm && ImportName(asset, cm.StackNode) == name) hit = true;
            else if (x is EX_FinalFunction ff && ff.StackNode.IsImport() && ImportName(asset, ff.StackNode) == name) hit = true;
            else if (x is EX_LocalVirtualFunction lvf && lvf.VirtualFunctionName.ToString() == name) hit = true;
            else if (x is EX_VirtualFunction vf && vf.VirtualFunctionName.ToString() == name) hit = true;
        });
        return hit;
    }

    private static bool HasContextCallExpr(UAsset asset, KismetExpression e, string name)
    {
        bool hit = false;
        MayhemFixKit.Walk(new[] { e }, x =>
        {
            if (hit) return;
            if (x is EX_LocalVirtualFunction lvf && lvf.VirtualFunctionName.ToString() == name) hit = true;
            else if (x is EX_VirtualFunction vf && vf.VirtualFunctionName.ToString() == name) hit = true;
        });
        return hit;
    }

    private static bool HasDamageReasonCompare(UAsset asset, FunctionExport fn, byte expected)
    {
        bool hit = false;
        foreach (var st in fn.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (hit) return;
                if (e is not EX_CallMath cm || ImportName(asset, cm.StackNode) != "EqualEqual_ByteByte") return;
                if (cm.Parameters.Length != 2 || cm.Parameters[1] is not EX_ByteConst bc || bc.Value != expected) return;
                var p0 = cm.Parameters[0];
                if (p0 is EX_Context ctx && ctx.ContextExpression is EX_InstanceVariable iv
                    && FieldName(iv.Variable) == "DamageReason")
                    hit = true;
            });
        return hit;
    }

    private static bool EnemyGateEdgesOk(UAsset asset, FunctionExport fn,
        string statsLocalName, uint returnOffset, int? maxIndex = null)
    {
        var stmts = fn.ScriptBytecode!.ToList();
        var starts = PartyFiveKit.StatementStarts(asset, stmts);
        var enemyLetIdx = -1; var enemyFlag = "";
        for (int i = 0; i < stmts.Count; i++)
        {
            if (maxIndex is int m && i >= m) break;
            if (stmts[i] is EX_LetBool lb && IsPropertyRead(asset, lb.AssignmentExpression, "Enemy?"))
            {
                enemyLetIdx = i;
                enemyFlag = LocalExprName(lb.VariableExpression);
                break;
            }
        }
        if (enemyLetIdx < 0 || string.IsNullOrEmpty(enemyFlag)) return false;
        // Enemy? gate must jump to Return when false; continue only when true.
        if (enemyLetIdx + 1 >= stmts.Count) return false;
        if (stmts[enemyLetIdx + 1] is not EX_JumpIfNot gateJn) return false;
        if (!IsLocalRef(gateJn.BooleanExpression, enemyFlag)) return false;
        if (gateJn.CodeOffset != returnOffset) return false;

        // Preceding GetCharacterBattleBase validity check must also skip to Return.
        bool validSkip = false;
        var baseLocal = "";
        var validLocal = "";
        for (int i = 0; i < enemyLetIdx; i++)
        {
            if (stmts[i] is EX_Context ctx && ctx.ContextExpression is EX_LocalVirtualFunction vf
                && vf.VirtualFunctionName.ToString() == "GetCharacterBattleBase"
                && LocalExprName(ctx.ObjectExpression) == statsLocalName
                && vf.Parameters.Length == 2
                && vf.Parameters[0] is EX_LocalVariable b
                && vf.Parameters[1] is EX_LocalVariable v)
            {
                baseLocal = FieldName(b.Variable) ?? "";
                validLocal = FieldName(v.Variable) ?? "";
                if (i + 1 < stmts.Count && stmts[i + 1] is EX_JumpIfNot vjn
                    && IsLocalRef(vjn.BooleanExpression, validLocal)
                    && vjn.CodeOffset == returnOffset)
                    validSkip = !string.IsNullOrEmpty(baseLocal);
            }
        }
        // Enemy? read's object must be the valid BattleBase local from the call.
        if (stmts[enemyLetIdx] is EX_LetBool enLet && enLet.AssignmentExpression is EX_Context ectx
            && LocalExprName(ectx.ObjectExpression) != baseLocal) return false;
        return validSkip;
    }

    private static bool BossGateEdgesOk(UAsset asset, FunctionExport fn,
        string statsLocalName, uint returnOffset, out int bossChecks)
    {
        bossChecks = 0;
        var stmts = fn.ScriptBytecode!.ToList();
        var seenPaths = new HashSet<string>(StringComparer.Ordinal);
        bool isBoss = false;
        for (int i = 0; i + 2 < stmts.Count; i++)
        {
            if (stmts[i] is not EX_LetBool forbidden) continue;
            var assign = forbidden.AssignmentExpression;
            string? archPath = null;
            bool thisIsBoss = IsPropertyRead(asset, assign, "IsBoss");
            if (!thisIsBoss)
            {
                if (assign is not EX_Context ctx || ctx.ContextExpression is not EX_LocalVirtualFunction vf
                    || vf.VirtualFunctionName.ToString() != "IsOfArchetype") continue;
                if (LocalExprName(ctx.ObjectExpression) != statsLocalName) continue;
                if (vf.Parameters.Length != 1 || vf.Parameters[0] is not EX_SoftObjectConst sc
                    || sc.Value is not EX_StringConst strc) continue;
                archPath = strc.Value;
            }
            var flagName = LocalExprName(forbidden.VariableExpression);
            if (string.IsNullOrEmpty(flagName)) continue;
            // Next: allowed = Not(flag); then JumpIfNot allowed -> Return.
            if (stmts[i + 1] is not EX_LetBool allowed || allowed.AssignmentExpression is not EX_CallMath cm
                || ImportName(asset, cm.StackNode) != "Not_PreBool"
                || cm.Parameters.Length != 1 || !IsLocalRef(cm.Parameters[0], flagName)) continue;
            var allowedName = LocalExprName(allowed.VariableExpression);
            if (stmts[i + 2] is not EX_JumpIfNot jn || !IsLocalRef(jn.BooleanExpression, allowedName)
                || jn.CodeOffset != returnOffset) continue;
            bossChecks++;
            if (thisIsBoss) isBoss = true;
            if (archPath is not null) seenPaths.Add(archPath);
        }
        bool allArch = BossArchetypes.All(a => seenPaths.Contains(a.Path));
        return isBoss && allArch;
    }

    private static bool HasSkipIfHasBuffEdge(UAsset asset, FunctionExport fn,
        string expectedBuffClass, uint returnOffset)
    {
        var stmts = fn.ScriptBytecode!.ToList();
        for (int i = 0; i < stmts.Count; i++)
        {
            if (stmts[i] is not EX_LetBool hasLet) continue;
            if (hasLet.AssignmentExpression is not EX_Context hc
                || hc.ContextExpression is not EX_LocalVirtualFunction hv
                || hv.VirtualFunctionName.ToString() != "HasBuffOfClass") continue;
            if (hv.Parameters.Length != 1 || hv.Parameters[0] is not EX_ObjectConst oc
                || ImportName(asset, oc.Value) != expectedBuffClass) continue;
            var hasName = LocalExprName(hasLet.VariableExpression);
            if (i + 2 >= stmts.Count) continue;
            if (stmts[i + 1] is not EX_LetBool allowed || allowed.AssignmentExpression is not EX_CallMath cm
                || ImportName(asset, cm.StackNode) != "Not_PreBool"
                || cm.Parameters.Length != 1 || !IsLocalRef(cm.Parameters[0], hasName)) continue;
            var allowedName = LocalExprName(allowed.VariableExpression);
            if (stmts[i + 2] is EX_JumpIfNot jn && IsLocalRef(jn.BooleanExpression, allowedName)
                && jn.CodeOffset == returnOffset)
                return true;
        }
        return false;
    }

    private static int FindActivateStmt(List<KismetExpression> stmts, string? objectLocal = null)
    {
        for (int i = 0; i < stmts.Count; i++)
        {
            if (stmts[i] is not EX_Context ctx || !IsCallLocal(ctx.ContextExpression, "ActivateBuff")) continue;
            if (objectLocal is not null && LocalExprName(ctx.ObjectExpression) != objectLocal) continue;
            return i;
        }
        return -1;
    }

    private static bool HasDormantOldPath(UAsset asset, FunctionExport fn, uint oldApplyOffset,
        uint expectedBlockStart, out bool condRedirect)
    {
        var stmts = fn.ScriptBytecode!.ToList();
        var starts = PartyFiveKit.StatementStarts(asset, stmts);
        var targets = FlowTargets(asset, fn);
        bool targetsOld = targets.Any(t => t == oldApplyOffset);
        condRedirect = targets.Any(t => t == expectedBlockStart);
        return !targetsOld && condRedirect;
    }

    private static List<KismetExpression> BlockAfterReturn(FunctionExport fn)
    {
        var stmts = fn.ScriptBytecode!.ToList();
        int ret = stmts.FindIndex(s => s is EX_Return);
        int end = stmts.FindIndex(s => s is EX_EndOfScript);
        if (ret < 0 || end <= ret) return new List<KismetExpression>();
        return stmts.GetRange(ret + 1, end - ret - 1);
    }

    private static bool SetStackStmt(UAsset asset, KismetExpression st, int value, out bool ok)
    {
        ok = false;
        if (st is not EX_CallMath cm || ImportName(asset, cm.StackNode) != "SetIntPropertyByName") return false;
        if (cm.Parameters.Length != 3 || !(cm.Parameters[1] is EX_NameConst nc) || nc.Value.ToString() != "StackCount") return false;
        if (cm.Parameters[2] is not EX_IntConst ic || ic.Value != value) return false;
        if (cm.Parameters[0] is not EX_Self) return false;
        ok = true;
        return true;
    }

    public static void Verify(string modDir, Action<bool, string> check)
    {
        var pePath = PictosCreateKit.FindAsset(modDir, "DT_PassiveEffects.uasset");
        var pe = pePath is null ? null : JObject.Parse(new DataTableEditor(pePath).Dump());
        var itemsPath = PictosCreateKit.FindAsset(modDir, "DT_jRPG_Items.uasset");
        var items = itemsPath is null ? null : JObject.Parse(new DataTableEditor(itemsPath).Dump());
        var defsPath = PictosCreateKit.FindAsset(modDir, "DT_PictosDefinitions.uasset");
        var defs = defsPath is null ? null : JObject.Parse(new DataTableEditor(defsPath).Dump());
        var balPath = PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset");
        var bal = balPath is null ? null : JObject.Parse(new DataTableEditor(balPath).Dump());

        check(pe is not null && items is not null && defs is not null && bal is not null,
            "B02 tables present (passive/items/definitions/balancing)");

        foreach (var spec in Specs)
        {
            var stem = "BP_LU_" + spec.Id;
            var path = BpPath(modDir, stem);
            bool exists = File.Exists(path);
            check(exists, $"B02 {spec.Id} BP written");
            if (!exists) continue;
            var asset = OpenBp(modDir, stem);
            var names = asset.GetNameMapIndexList().Select(n => n?.Value ?? "").ToHashSet();
            check(names.Contains(stem + "_C"), $"B02 {spec.Id} defines class {stem}_C");
            check(JumpsValid(asset), $"B02 {spec.Id} kismet jumps valid");
            if (spec.SourceBp is "BP_LU_PowerlessOnMarking" or "BP_LU_RushOnPowerful" or "BP_LU_StayMarked")
                check(EntryOffsetsValid(asset), $"B02 {spec.Id} ubergraph entry offsets valid");
            check(pe?[spec.Id] is JObject row && (int?)row["LuminaCost"] == spec.LuminaCost,
                $"B02 {spec.Id} LuminaCost == {spec.LuminaCost}");
            var cats = new HashSet<string>();
            if (pe?[spec.Id]?["Categories"] is JArray arr)
                foreach (var t in arr)
                {
                    var str = t?.ToString() ?? "";
                    var i = str.LastIndexOf("::", StringComparison.Ordinal);
                    cats.Add(i >= 0 ? str[(i + 2)..] : str);
                }
            var expectedTags = spec.Tags.Select(Pictos15Support.TagEnum).ToHashSet();
            check(cats.SetEquals(expectedTags) && cats.Count > 0,
                $"B02 {spec.Id} carries tags [{string.Join(",", spec.Tags)}]");
            check(items?.Properties().Any(p => p.Name == spec.Id) == true, $"B02 {spec.Id} item row present");
            check(defs?.Properties().Any(p => p.Name == spec.Id) == true, $"B02 {spec.Id} definition row present");
        }

        // Riposte Mark: real re-infliction via MarkRemoved delegate, gated by
        // Counter reason on both the scheduling hit and the removing hit.
        {
            var asset = OpenBp(modDir, "BP_LU_RiposteMark");
            var pdr = Pictos15Support.FindFunction(asset, "ProcessDealtRawDamages");
            var uber = GetUber(asset);
            bool pdrCounter = pdr is not null && CounterDamageReasons.All(r =>
                HasDamageReasonCompare(asset, pdr, r));
            bool pdrNoRandom = pdr is not null && !HasCallExpr(asset, pdr.ScriptBytecode![0], "RandomBool")
                && !pdr.ScriptBytecode.Any(st => HasCallExpr(asset, st, "RandomBool"));
            bool pdrSchedules = pdr is not null && HasExpr(asset, pdr, e =>
                (e is EX_BindDelegate) || (e is EX_AddMulticastDelegate));
            bool pdrTargetsMark = pdr is not null && HasExpr(asset, pdr, e =>
                e is EX_Context ctx && ctx.ContextExpression is EX_LocalVirtualFunction vf
                && vf.VirtualFunctionName.ToString() == "HasBuffOfClass"
                && vf.Parameters.Length == 1 && vf.Parameters[0] is EX_ObjectConst oc
                && ImportName(asset, oc.Value) == "BP_BattleBuff_Marked_C");
            bool uberCounter = CounterDamageReasons.All(r =>
                HasDamageReasonCompare(asset, uber, r));
            bool uberReapplies = HasExpr(asset, uber, e => e is EX_CallMath cm
                    && ImportName(asset, cm.StackNode) == "SpawnObject"
                    && cm.Parameters.Length >= 1 && cm.Parameters[0] is EX_ObjectConst oc
                    && ImportName(asset, oc.Value) == "BP_BattleBuff_Marked_C")
                && HasExpr(asset, uber, e => e is EX_Context ctx
                    && IsCallLocal(ctx.ContextExpression, "ActivateBuff"));
            bool noPreserve = !asset.Exports.OfType<FunctionExport>().Any(fn =>
                fn.ScriptBytecode is not null && HasExpr(asset, fn, e =>
                    e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "SetIgnoreMarkedRemoval"));
            bool autoGen = asset.Exports.OfType<FunctionExport>()
                .Any(fn => fn.ObjectName.ToString().EndsWith("_AutoGenFunc", StringComparison.Ordinal));
            check(pdrCounter && pdrNoRandom && pdrSchedules && pdrTargetsMark,
                "B02 RiposteMark schedules re-infliction only on counter hits against Marked targets");
            check(uberCounter && uberReapplies && autoGen && noPreserve,
                "B02 RiposteMark re-applies fresh Mark after the counter hit via MarkRemoved delegate");
        }

        // Lightning Mark I-III: strike + StackCount loop guard + dormant donor path.
        for (int tier = 1; tier <= 3; tier++)
        {
            var id = "LightningMark" + tier;
            var asset = OpenBp(modDir, "BP_LU_" + id);
            var fn = GetUber(asset);
            var all = fn.ScriptBytecode!.ToList();
            var starts = PartyFiveKit.StatementStarts(asset, all);
            int retIdx = all.FindIndex(s => s is EX_Return);
            int endIdx = all.FindIndex(s => s is EX_EndOfScript);
            uint retOff = starts[retIdx];
            uint applyBlkOff = starts[1];
            uint newBlkOff = starts[retIdx + 1];
            var block = BlockAfterReturn(fn);

            bool mdb = HasExpr(asset, fn, e => e is EX_LocalVirtualFunction vf
                && vf.VirtualFunctionName.ToString() == "MakeDamageBuilder"
                && vf.Parameters.Length == 8
                && vf.Parameters[1] is EX_ByteConst el && el.Value == 4
                && vf.Parameters[2] is EX_DoubleConst dc && Math.Abs(dc.Value - tier) < 1e-6
                && vf.Parameters[5] is EX_ByteConst reason && reason.Value == 6
                && vf.Parameters[6] is EX_StringConst sc && sc.Value == id);
            bool deal = HasExpr(asset, fn, e => e is EX_LocalVirtualFunction vf
                && vf.VirtualFunctionName.ToString() == "DealDamages");
            check(mdb && deal && HasImport(asset, "IBattleDamageSource_C", "BlueprintGeneratedClass")
                && HasImport(asset, "Default__FL_BattleHelpers_C"),
                $"B02 {id} Lightning strike x{tier} via MakeDamageBuilder/DealDamages");
            var stmts = all;
            int gateIdx = stmts.FindIndex(s => s is EX_JumpIfNot j && j.BooleanExpression is EX_LocalVariable lv
                && FieldName(lv.Variable) == "CallFunc_IsBuffTarget_IsTarget");
            bool bypassed = gateIdx >= 0 && gateIdx + 1 < stmts.Count
                && stmts[gateIdx] is EX_JumpIfNot gj && gj.CodeOffset == starts[gateIdx + 1];
            check(bypassed, $"B02 {id} reacts to Marks on both players and enemies");
            check(HasLocal(fn, "CallFunc_MakeDamageBuilder_ReturnValue")
                && HasLocal(fn, "CallFunc_DealDamages_BattleDamages")
                && HasLocal(fn, "CallFunc_DealDamages_HasHit")
                && HasLocal(fn, "CallFunc_Batch02StackGuardCount"),
                $"B02 {id} damage and guard locals declared");
            bool dormant = HasDormantOldPath(asset, fn, applyBlkOff, newBlkOff, out bool redirected);
            check(dormant && endIdx == retIdx + block.Count + 1,
                $"B02 {id} donor apply path dormant and condition redirected to new block");

            bool getStack = block.Any(s => HasContextCallExpr(asset, s, "GetStackCount"));
            int getIdx = block.FindIndex(s => HasContextCallExpr(asset, s, "GetStackCount"));
            int getStackCalls = 0, getStackBad = 0;
            MayhemFixKit.Walk(block, e =>
            {
                if (e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "GetStackCount")
                {
                    getStackCalls++;
                    if (vf.Parameters is not { Length: 1 }
                        || vf.Parameters[0] is not EX_LocalVariable lv
                        || FieldName(lv.Variable) != "CallFunc_Batch02StackGuardCount")
                        getStackBad++;
                }
            });
            bool eq2 = block.Any(s => HasCallExpr(asset, s, "EqualEqual_IntInt")
                && s is EX_LetBool lb && lb.AssignmentExpression is EX_CallMath eq
                && eq.Parameters.Length == 2 && eq.Parameters[1] is EX_IntConst ic && ic.Value == 2);
            bool notBool = block.Any(s => HasCallExpr(asset, s, "Not_PreBool"));
            var guardJumps = block.OfType<EX_JumpIfNot>().Where(j => j.CodeOffset == retOff).ToList();
            int guardIdx = block.FindIndex(s => s is EX_JumpIfNot j && j.CodeOffset == retOff
                && j.BooleanExpression is EX_LocalVariable lv
                && FieldName(lv.Variable) == "CallFunc_Batch02LoopAllowed");
            int set2Idx = block.FindIndex(s => SetStackStmt(asset, s, 2, out _));
            int set1Idx = block.FindIndex(s => SetStackStmt(asset, s, 1, out _));
            int mdbIdx = block.FindIndex(s => HasCallExpr(asset, s, "MakeDamageBuilder"));
            int dealIdx = block.FindIndex(s => HasCallExpr(asset, s, "DealDamages"));
            bool guardOk = getStack && getIdx >= 0 && guardIdx > getIdx
                && getStackCalls == 1 && getStackBad == 0
                && eq2 && notBool
                && set2Idx > guardIdx && mdbIdx > set2Idx && dealIdx > mdbIdx
                && set1Idx > dealIdx && guardJumps.Count >= 1;
            check(guardOk, $"B02 {id} StackCount re-entrancy guard wraps strike (set2 -> strike -> reset1)");
        }

        // Marked for Death: duration 4 = 3 turns, enemy/boss gates with real
        // jump edges, existing-Curse skip, target-outer spawn, dormant donor path.
        {
            var asset = OpenBp(modDir, "BP_LU_MarkedForDeath");
            var fn = GetUber(asset);
            var stmts = fn.ScriptBytecode!.ToList();
            var starts = PartyFiveKit.StatementStarts(asset, stmts);
            int retIdx = stmts.FindIndex(s => s is EX_Return);
            int endIdx = stmts.FindIndex(s => s is EX_EndOfScript);
            uint retOff = starts[retIdx];
            uint oldApplyOff = starts[1];
            uint newBlockOff = starts[retIdx + 1];
            var block = BlockAfterReturn(fn);
            var targetLocalName = "CallFunc_GetTargetCharacter_TargetCharacter";

            bool cursedSpawn = block.Any(s => s is EX_LetObj lo
                && lo.AssignmentExpression is EX_CallMath cm
                && ImportName(asset, cm.StackNode) == "SpawnObject"
                && cm.Parameters.Length >= 2
                && cm.Parameters[0] is EX_ObjectConst oc
                && ImportName(asset, oc.Value) == "BP_BattleBuff_Cursed_C"
                && IsLocalRef(cm.Parameters[1], targetLocalName) && cm.Parameters[1] is not EX_Self);
            bool dur4 = block.Any(s => s is EX_CallMath cm
                && ImportName(asset, cm.StackNode) == "SetIntPropertyByName"
                && cm.Parameters.Length == 3
                && cm.Parameters[1] is EX_NameConst nc && nc.Value.ToString() == "TurnDuration"
                && cm.Parameters[2] is EX_IntConst ic && ic.Value == 4);
            bool enemyEdges = EnemyGateEdgesOk(asset, fn, targetLocalName, retOff);
            bool bossEdges = BossGateEdgesOk(asset, fn, targetLocalName, retOff, out int bossChecks);
            bool curseGuard = HasSkipIfHasBuffEdge(asset, fn, "BP_BattleBuff_Cursed_C", retOff);
            bool dormant = HasDormantOldPath(asset, fn, oldApplyOff, newBlockOff, out _);
            bool cursedSpawnPresent = HasExpr(asset, fn, e => e is EX_CallMath cm
                && ImportName(asset, cm.StackNode) == "SpawnObject"
                && cm.Parameters.Length >= 1 && cm.Parameters[0] is EX_ObjectConst oc
                && ImportName(asset, oc.Value) == "BP_BattleBuff_Cursed_C");
            check(cursedSpawn && cursedSpawnPresent && dur4,
                "B02 MarkedForDeath applies Curse with TurnDuration 4 (dies on third turn)");
            check(enemyEdges && bossEdges && bossChecks >= BossArchetypes.Length + 1,
                $"B02 MarkedForDeath enemy + {BossArchetypes.Length} boss gate jump edges target Return");
            check(curseGuard, "B02 MarkedForDeath skips when target already has Curse");
            check(dormant, "B02 MarkedForDeath donor apply path dormant");
            check(pe?.Properties().Any(p => p.Name == "TrickyMark") != true
                && !File.Exists(BpPath(modDir, "BP_LU_TrickyMark")),
                "B02 TrickyMark parked (no rows/assets)");
        }

        // Return To Sender: trigger edges, enemy source gate, reflection wiring.
        {
            var asset = OpenBp(modDir, "BP_LU_ReturnToSender");
            var fn = GetUber(asset);
            var stmts = fn.ScriptBytecode!.ToList();
            var starts = PartyFiveKit.StatementStarts(asset, stmts);
            int retIdx = stmts.FindIndex(s => s is EX_Return);
            uint retOff = starts[retIdx];
            uint oldApplyOff = starts[1];
            uint newBlockOff = starts[retIdx + 1];
            var block = BlockAfterReturn(fn);
            var targetLocal = "CallFunc_GetTargetCharacter_TargetCharacter";
            var sourceLocal = "CallFunc_GetSourceCharacter_SourceCharacter";

            bool condTarget = HasExpr(asset, fn, e => e is EX_LocalVirtualFunction vf
                && vf.VirtualFunctionName.ToString() == "IsBuffTarget"
                && vf.Parameters.Length == 2 && IsLocalRef(vf.Parameters[0], targetLocal));
            bool condMarked = HasExpr(asset, fn, e => e is EX_CallMath cm
                && ImportName(asset, cm.StackNode) == "EqualEqual_ClassClass"
                && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_ObjectConst oc
                && ImportName(asset, oc.Value) == "BP_BattleBuff_Marked_C");
            bool enemyEdges = EnemyGateEdgesOk(asset, fn, sourceLocal, retOff);

            // Spawn + receiver + instigator wiring in the appended block.
            string spawnLocal = "";
            bool spawnMarked = false;
            int spawnIdx = -1;
            for (int i = 0; i < block.Count; i++)
            {
                if (block[i] is EX_LetObj lo && lo.AssignmentExpression is EX_CallMath cm
                    && ImportName(asset, cm.StackNode) == "SpawnObject"
                    && cm.Parameters.Length >= 1 && cm.Parameters[0] is EX_ObjectConst oc
                    && ImportName(asset, oc.Value) == "BP_BattleBuff_Marked_C")
                {
                    spawnLocal = LocalExprName(lo.VariableExpression);
                    spawnMarked = true;
                    spawnIdx = i;
                    break;
                }
            }
            bool activateOk = false;
            var actIdx = FindActivateStmt(block, sourceLocal);
            if (spawnMarked && actIdx >= 0 && block[actIdx] is EX_Context act)
            {
                var vf = (EX_LocalVirtualFunction)act.ContextExpression;
                activateOk = vf.Parameters.Length >= 4
                    && IsLocalRef(vf.Parameters[0], spawnLocal)
                    && vf.Parameters[1] is EX_ByteConst bc4 && bc4.Value == 4
                    && vf.Parameters[2] is EX_InstanceVariable iv
                    && FieldName(iv.Variable) == "TargetCharacterStats";
            }
            bool dormant = HasDormantOldPath(asset, fn, oldApplyOff, newBlockOff, out _);
            check(condTarget && condMarked,
                "B02 ReturnToSender triggers when a Mark lands on the wearer");
            check(enemyEdges, "B02 ReturnToSender enemy source gate continues only for enemies");
            check(spawnMarked && activateOk && spawnIdx >= 0 && actIdx > spawnIdx,
                "B02 ReturnToSender receiver=source enemy, instigator=wearer stats, fresh Mark");
            check(dormant, "B02 ReturnToSender donor apply path dormant");
        }

        // Enraging Mark: Rush + Powerful gates/spawn/duration + 50% damage wiring.
        {
            var main = OpenBp(modDir, "BP_LU_EnragingMark");
            var pow = OpenBp(modDir, "BP_LU_EnragingMark_Powerful");
            var dmg = OpenBp(modDir, "BP_LU_EnragingMark_Damage");
            check(main.GetNameMapIndexList().Any(n => n?.Value == "BP_LU_EnragingMark_C")
                && pow.GetNameMapIndexList().Any(n => n?.Value == "BP_LU_EnragingMark_Powerful_C")
                && dmg.GetNameMapIndexList().Any(n => n?.Value == "BP_LU_EnragingMark_Damage_C"),
                "B02 EnragingMark three BPs define their own classes");
            var targetLocal = "CallFunc_GetTargetCharacter_TargetCharacter";
            foreach (var (asset, spawnObj, label) in new[]
                     {
                         (main, "BP_BattleBuff_Speed_C", "Rush"),
                         (pow, "BP_BattleBuff_Powerful_125_C", "Powerful"),
                     })
            {
                var fn = GetUber(asset);
                var stmts = fn.ScriptBytecode!.ToList();
                var starts = PartyFiveKit.StatementStarts(asset, stmts);
                int retIdx = stmts.FindIndex(s => s is EX_Return);
                uint retOff = starts[retIdx];
                bool markTrigger = HasExpr(asset, fn, e => e is EX_CallMath cm
                    && ImportName(asset, cm.StackNode) == "EqualEqual_ClassClass"
                    && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_ObjectConst oc
                    && ImportName(asset, oc.Value) == "BP_BattleBuff_Marked_C");
                bool spawn = HasExpr(asset, fn, e => e is EX_CallMath cm
                    && ImportName(asset, cm.StackNode) == "SpawnObject"
                    && cm.Parameters.Length >= 1 && cm.Parameters[0] is EX_ObjectConst oc
                    && ImportName(asset, oc.Value) == spawnObj);
                bool dur1 = HasExpr(asset, fn, e => e is EX_CallMath cm
                    && ImportName(asset, cm.StackNode) == "SetIntPropertyByName"
                    && cm.Parameters.Length == 3
                    && cm.Parameters[1] is EX_NameConst nc && nc.Value.ToString() == "TurnDuration"
                    && cm.Parameters[2] is EX_IntConst ic && ic.Value == 1);
                bool enemyEdges = EnemyGateEdgesOk(asset, fn, targetLocal, retOff);
                int actIdx = FindActivateStmt(stmts, targetLocal);
                bool actWiring = false;
                if (actIdx >= 0 && stmts[actIdx] is EX_Context act)
                {
                    var vf = (EX_LocalVirtualFunction)act.ContextExpression;
                    actWiring = vf.Parameters.Length >= 4
                        && IsLocalRef(vf.Parameters[0], "CallFunc_SpawnObject_ReturnValue")
                        && vf.Parameters[1] is EX_ByteConst b4 && b4.Value == 4
                        && IsLocalRef(vf.Parameters[2], "CallFunc_GetSourceCharacter_SourceCharacter");
                }
                bool chainBypass = false;
                var chainGate = stmts.OfType<EX_JumpIfNot>().FirstOrDefault(j =>
                    j.BooleanExpression is EX_LocalVariable lv
                    && FieldName(lv.Variable) == "CallFunc_Not_PreBool_ReturnValue");
                if (chainGate is not null)
                {
                    int ci = stmts.IndexOf(chainGate);
                    chainBypass = ci + 1 < stmts.Count && chainGate.CodeOffset == starts[ci + 1];
                }
                // Gate must run before ActivateBuff.
                int enemyIdx = stmts.FindIndex(s => s is EX_LetBool lb
                    && IsPropertyRead(asset, lb.AssignmentExpression, "Enemy?"));
                bool gateBeforeAct = enemyIdx >= 0 && actIdx > enemyIdx;
                check(markTrigger && spawn && dur1 && enemyEdges && actWiring
                    && chainBypass && gateBeforeAct && JumpsValid(asset),
                    $"B02 EnragingMark applies {label} for 1 turn to a Marked enemy (edges/wiring ok)");
            }
            var dmgFn = Pictos15Support.FindFunction(dmg, "ProcessDealtRawDamages");
            bool dmgKey = dmgFn is not null && HasExpr(dmg, dmgFn, e => e is EX_NameConst nc
                && nc.Value.ToString() == EnragingDamageKey);
            bool markedGate = dmgFn is not null && HasExpr(dmg, dmgFn, e =>
                e is EX_Context ctx && ctx.ContextExpression is EX_LocalVirtualFunction vf
                && vf.VirtualFunctionName.ToString() == "HasBuffOfClass"
                && vf.Parameters.Length == 1 && vf.Parameters[0] is EX_ObjectConst oc
                && ImportName(dmg, oc.Value) == "BP_BattleBuff_Marked_C");
            bool addMod = dmgFn is not null && HasExpr(dmg, dmgFn, e =>
                e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "AddDamageModifier");
            bool noBurn = !dmg.Imports.Any(i => i.ObjectName.ToString().Contains("BP_BattleBuff_Burn"));
            check(dmgKey && markedGate && addMod && noBurn && JumpsValid(dmg),
                "B02 EnragingMark +50% damage vs Marked uses own key and Marked buff gate");
            check(bal?[EnragingDamageKey]?["FloatValue"]?.Value<float?>() == 0.5f,
                "B02 EnragingMark balancing row = 0.5");
            var buffs = pe?["EnragingMark"]?["BattleBuffs"] as JArray;
            check(buffs is { Count: 3 }, "B02 EnragingMark passive lists all 3 effect BPs");

            // SoftObjectPathList dedupe check after overriding BattleBuffs.
            if (pePath is not null)
            {
                var peAsset = PictosCreateKit.OpenAsset(pePath);
                if (peAsset.SoftObjectPathList is { Count: > 0 } sl)
                {
                    var keys = sl.Select(p => $"{p.AssetPath.PackageName}|{p.AssetPath.AssetName}|{p.SubPathString}").ToList();
                    check(keys.Count == keys.Distinct(StringComparer.Ordinal).Count(),
                        "B02 DT_PassiveEffects SoftObjectPathList deduplicated");
                }
            }
        }
    }
}
