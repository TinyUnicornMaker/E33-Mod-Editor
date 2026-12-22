using System.Reflection;
using Newtonsoft.Json.Linq;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.FieldTypes;
using UAssetAPI.Kismet.Bytecode;
using UAssetAPI.Kismet.Bytecode.Expressions;
using UAssetAPI.PropertyTypes.Objects;
using UAssetAPI.UnrealTypes;
using UAssetAPI.Unversioned;

namespace E33ModEditor.Core;

/// <summary>
/// 1.5 Update Batch 06 — Tint / Items pictos + Liquid Courage ladder.
/// <para>
/// Corrupting Shield binds the wearer's own CharacterBattleStats.OnShieldPointsChanged
/// event (the only shield-decrease hook available; there is no party-wide manager
/// event for shield loss), so it is deliberately wearer-only: "When you lose a Shield,
/// gain 1 Blight."
/// </para>
/// <para>
/// Liquid Courage buffs clone BP_BattleBuff_Powerful_125 (parent BP_BattleBuff_Power),
/// so their damage modifier inherits Powerful's damage-reason gate: it modifies the
/// standard damage sources Powerful can modify and excludes non-attack damage such as
/// BuffEffect/Lumina ticks. Each tier gets its own BuffFamily self-reference so tiers
/// do not replace/stack onto vanilla Powerful or each other. The clones are silent
/// hidden BattleModifier buffs (Type=NewEnumerator5, no Icon, no ubergraph) so the
/// damage boost applies without any visible Powerful buff stack/icon/sound/popup.
/// </para>
/// </summary>
public static class Picto15Batch06Kit
{
    public const string BatchName = "Batch 06 — Tint / Items pictos + Liquid Courage";

    private static readonly string[] TintShards =
    {
        "HealingTint_Shard", "EnergyTint_Shard", "ReviveTint_Shard",
    };

    private static readonly Pictos15Support.PictoSpec[] LiquidSpecs = BuildLiquidSpecs();

    private static Pictos15Support.PictoSpec[] BuildLiquidSpecs()
    {
        var costs = new[] { 1, 3, 5, 10, 20 };
        var pcts = new[] { 3, 5, 10, 20, 30 };
        var roman = new[] { "I", "II", "III", "IV", "V" };
        var specs = new Pictos15Support.PictoSpec[5];
        for (int i = 0; i < 5; i++)
        {
            int tier = i + 1;
            specs[i] = new Pictos15Support.PictoSpec(
                "LiquidCourage" + tier,
                "Liquid Courage " + roman[i],
                $"Using a Tint grants +{pcts[i]}% damage for your next turn and applies Dizzy.",
                costs[i], tier,
                new[] { "Items", "Damage", "StatusEffects" },
                "BP_LU_EffectivSupport");
        }
        return specs;
    }

    public static readonly Pictos15Support.PictoSpec[] Specs =
        new Pictos15Support.PictoSpec[]
    {
        new("CorruptingShield", "Corrupting Shield",
            "When you lose a Shield, gain 1 Blight.",
            5, 3, new[] { "Shield", "StatusEffects", "Defense" },
            "BP_LU_SosStatusEffect"),
        new("QuickPockets", "Quick Pockets",
            "Using a Tint grants 1 extra turn.",
            10, 2, new[] { "Items", "Speed" },
            "BP_LU_EffectivSupport"),
        new("GradientTonic", "Gradient Tonic",
            "Using an Energy Tint also grants 1 Gradient Charge.",
            25, 3, new[] { "Items", "Gradient" },
            "BP_LU_GRadientTint"),
        new("VolatileTint", "Volatile Tint",
            "Using any Tint also applies a random buff to all allies.",
            15, 2, new[] { "Items", "Buff", "StatusEffects", "Luck" },
            "BP_LU_PowerfulTint"),
    }
    .Concat(LiquidSpecs)
    .ToArray();

    public static IEnumerable<(string Id, string DisplayName)> CreatedPictos =>
        Specs.Select(s => (s.Id, s.DisplayName));

    public static readonly string[] Parked =
    {
        "SOS Energy Tint — no exact Skill-AP-to-0 hook; the game only broadcasts generic OnAPChanged without source/skill context, and the SOS auto-consumable flow needs the full SosHealingTint graph.",
        "Second Helping — no safe hook to intercept/refund inventory consumption after a Tint use without editing the item-skill/inventory flow.",
    };

    private static readonly Dictionary<string, float> LiquidPct = new()
    {
        ["LiquidCourage1"] = 0.03f,
        ["LiquidCourage2"] = 0.05f,
        ["LiquidCourage3"] = 0.10f,
        ["LiquidCourage4"] = 0.20f,
        ["LiquidCourage5"] = 0.30f,
    };

    public static int Apply(string modDir)
    {
        int n = 0;
        foreach (var spec in Specs)
        {
            if (spec.Id == "CorruptingShield")
            {
                Pictos15Support.Create(modDir, spec, patchBp: PatchCorruptingShield);
                EnsureCorruptingShieldBalancing(modDir);
                n++;
            }
            else if (spec.Id == "QuickPockets")
            {
                Pictos15Support.Create(modDir, spec, patchBp: PatchQuickPockets);
                n++;
            }
            else if (spec.Id == "GradientTonic")
            {
                Pictos15Support.Create(modDir, spec, patchBp: PatchGradientTonic);
                n++;
            }
            else if (spec.Id == "VolatileTint")
            {
                Pictos15Support.Create(modDir, spec, patchBp: PatchVolatileTint);
                n++;
            }
            else if (spec.Id.StartsWith("LiquidCourage", StringComparison.Ordinal))
            {
                int tier = int.Parse(spec.Id.Substring("LiquidCourage".Length));
                StageLiquidBuff(modDir, tier);
                Pictos15Support.Create(modDir, spec, patchBp: a => PatchLiquidCourage(a, tier));
                n++;
            }
        }
        return n;
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Corrupting Shield
    // ─────────────────────────────────────────────────────────────────────

    private static void PatchCorruptingShield(UAsset asset)
    {
        var uber = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal))
            ?? throw new InvalidDataException("CorruptingShield: no ubergraph");
        var stmts = uber.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("CorruptingShield: no bytecode");
        var oldStarts = Starts(asset, stmts);

        // Retarget the AddMulticastDelegate binding from OnHPChanged -> OnShieldPointsChanged.
        // Leave the RemoveMulticastDelegate targeting OnHPChanged (harmless) so the new binding
        // is never removed and the passive can fire on every shield loss.
        var add = stmts.OfType<EX_AddMulticastDelegate>().LastOrDefault()
            ?? throw new InvalidDataException("CorruptingShield: AddMulticastDelegate not found");
        if (add.Delegate is not EX_Context bctx)
            throw new InvalidDataException("CorruptingShield: binding context not found");
        RenamePtr(asset, bctx.RValuePointer, "OnShieldPointsChanged");
        if (bctx.ContextExpression is EX_InstanceVariable biv)
            RenamePtr(asset, biv.Variable, "OnShieldPointsChanged");

        // Spawn vanilla Blight instead of the unset StatusToApply class property.
        // Wearer-only scope: this binds the owner's CharacterBattleStats.OnShieldPointsChanged
        // (no party-wide shield-loss delegate exists on BattleManager).
        var blightIdx = EnsureClassImport(asset,
            "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Blight", "BP_BattleBuff_Blight_C");
        var spawn = stmts.OfType<EX_LetObj>().FirstOrDefault(lo =>
            lo.AssignmentExpression is EX_CallMath cm && ImportName(asset, cm.StackNode) == "SpawnObject")
            ?? throw new InvalidDataException("CorruptingShield: SpawnObject let not found");
        ((EX_CallMath)spawn.AssignmentExpression).Parameters[0] = new EX_ObjectConst { Value = blightIdx };

        // Decouple from SosShell_Duration: the inherited CustomEvent stub reads a balancing
        // key, so point it at our own cloned row and pin the spawned Blight duration to 3.
        var cNames = asset.GetNameMapIndexList();
        for (int i = 0; i < cNames.Count; i++)
        {
            var n = cNames[i]?.Value;
            if (!string.IsNullOrEmpty(n) && n.Contains("SosShell_Duration", StringComparison.Ordinal))
                asset.SetNameReference(i, FString.FromString(
                    n.Replace("SosShell_Duration", "CorruptingShield_BuffDuration", StringComparison.Ordinal)));
        }
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_NameConst nc && nc.Value.ToString() == "SosShell_Duration")
                    nc.Value = FName.FromString(asset, "CorruptingShield_BuffDuration");
            });
        var setDuration = stmts.OfType<EX_CallMath>().FirstOrDefault(cm =>
            ImportName(asset, cm.StackNode) == "SetIntPropertyByName")
            ?? throw new InvalidDataException("CorruptingShield: SetIntPropertyByName missing");
        if (setDuration.Parameters.Length < 3)
            throw new InvalidDataException("CorruptingShield: SetIntPropertyByName params missing");
        setDuration.Parameters[1] = new EX_NameConst { Value = FName.FromString(asset, "TurnDuration") };
        setDuration.Parameters[2] = new EX_IntConst { Value = 3 };

        // Callback signature becomes (int CurrentValue, int PreviousValue).
        ConvertPropToInt(asset, uber, "K2Node_CustomEvent_NewHP");
        ConvertPropToInt(asset, uber, "K2Node_CustomEvent_PreviousHP");
        var cb = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "Apply Buff on Low HP")
            ?? throw new InvalidDataException("CorruptingShield: callback function missing");
        ConvertPropToInt(asset, cb, "NewHP");
        ConvertPropToInt(asset, cb, "PreviousHP");

        var lessInt = EnsureNativeFunction(asset, "KismetMathLibrary", "Less_IntInt");
        var geInt = EnsureNativeFunction(asset, "KismetMathLibrary", "GreaterEqual_IntInt");

        // #9 (was NewHP > 0) -> NewPoints >= 0; #12 (was NewHP < MaxHP*0.5) -> NewPoints < PreviousPoints.
        var cond9 = stmts.OfType<EX_LetBool>().FirstOrDefault(lb =>
            lb.VariableExpression is EX_LocalVariable lv
            && PtrName(lv.Variable) == "CallFunc_Greater_DoubleDouble_ReturnValue")
            ?? throw new InvalidDataException("CorruptingShield: condition #9 missing");
        cond9.AssignmentExpression = new EX_CallMath
        {
            StackNode = geInt,
            Parameters = new KismetExpression[]
            {
                LocalVar(asset, uber, "K2Node_CustomEvent_NewHP"),
                new EX_IntConst { Value = 0 },
            },
        };
        var cond12 = stmts.OfType<EX_LetBool>().FirstOrDefault(lb =>
            lb.VariableExpression is EX_LocalVariable lv
            && PtrName(lv.Variable) == "CallFunc_Less_DoubleDouble_ReturnValue")
            ?? throw new InvalidDataException("CorruptingShield: condition #12 missing");
        cond12.AssignmentExpression = new EX_CallMath
        {
            StackNode = lessInt,
            Parameters = new KismetExpression[]
            {
                LocalVar(asset, uber, "K2Node_CustomEvent_NewHP"),
                LocalVar(asset, uber, "K2Node_CustomEvent_PreviousHP"),
            },
        };

        // After applying Blight, jump straight to Return instead of running the sound/notify/
        // MarkBuffForRemoval block so the passive stays alive and can trigger every time.
        int retIdx = stmts.FindIndex(s => s is EX_Return);
        if (retIdx < 0) throw new InvalidDataException("CorruptingShield: Return missing");
        var postApplyJump = stmts.OfType<EX_Jump>().LastOrDefault(j => j.CodeOffset == oldStarts[5])
            ?? throw new InvalidDataException("CorruptingShield: post-apply jump missing");
        postApplyJump.CodeOffset = oldStarts[retIdx];

        // In-place relayout: same statement order/count, some statement sizes changed.
        var newStarts = Starts(asset, stmts);
        var map = new Dictionary<uint, uint>();
        for (int i = 0; i < oldStarts.Count; i++) map[oldStarts[i]] = newStarts[i];
        RemapTargetsByOffset(asset, stmts, map);
        RemapExternalEntryPoints(asset, uber, map);
        uber.ScriptBytecode = stmts.ToArray();
        foreach (var fn in asset.Exports.OfType<FunctionExport>())
            if (fn.ScriptBytecode is not null) MayhemFixKit.RecalcContextSkips(asset, fn);
        Pictos15Support.SetCdoText(asset, "Corrupting Shield",
            "When you lose a Shield, gain 1 Blight.");
    }

    private static void EnsureCorruptingShieldBalancing(string modDir)
    {
        var path = PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset")
            ?? throw new FileNotFoundException("DT_Balancing_Luminas");
        var ed = new DataTableEditor(path);
        ed.CloneRow("SosShell_Duration", "CorruptingShield_BuffDuration");
        ed.Apply(new JObject
        {
            ["CorruptingShield_BuffDuration"] = new JObject { ["FloatValue"] = 3.0f },
        }.ToString());
        ed.Save(path);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Quick Pockets
    // ─────────────────────────────────────────────────────────────────────

    private static void PatchQuickPockets(UAsset asset)
    {
        var fn = Pictos15Support.FindUbergraph(asset)
            ?? throw new InvalidDataException("QuickPockets: no ubergraph");
        var oldStmts = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("QuickPockets: no bytecode");
        int idx = oldStmts.FindIndex(s => HasVirtualCall(s, "GainAP"));
        if (idx < 0) throw new InvalidDataException("QuickPockets: GainAP statement not found");

        var gate = MakeAnyTintGate(asset, fn, skipTarget: 0);
        var outPtr = AddBoolLocal(asset, fn, "E33QuickPocketsApplied");
        var forceCall = new EX_Context
        {
            ObjectExpression = LocalVar(asset, fn, "K2Node_CustomEvent_SourceCharacterStats"),
            RValuePointer = (oldStmts[idx] as EX_Context)?.RValuePointer
                ?? new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "Force Play Again"),
                Parameters = new KismetExpression[]
                {
                    new EX_True(), new EX_True(),
                    new EX_LocalVariable { Variable = outPtr },
                },
            },
        };
        // Only notify when the bonus turn actually applied; if the gate or Force Play Again
        // failed, jump straight to the ubergraph Return (no spurious proc banner).
        var notifyGate = new EX_JumpIfNot
        {
            BooleanExpression = new EX_LocalVariable { Variable = outPtr },
            CodeOffset = 0,
        };
        ReplaceStatementWithBlock(asset, fn, oldStmts, idx,
            new List<KismetExpression> { gate, forceCall, notifyGate }, gate, notifyGate);
        Pictos15Support.SetCdoText(asset, "Quick Pockets",
            "Using a Tint grants 1 extra turn.");
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Gradient Tonic
    // ─────────────────────────────────────────────────────────────────────

    private static void PatchGradientTonic(UAsset asset)
    {
        var fn = Pictos15Support.FindUbergraph(asset)
            ?? throw new InvalidDataException("GradientTonic: no ubergraph");
        var oldStmts = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("GradientTonic: no bytecode");
        int idx = oldStmts.FindIndex(s => HasVirtualCall(s, "ChangeGradientGauge"));
        if (idx < 0) throw new InvalidDataException("GradientTonic: ChangeGradientGauge not found");
        var oldStarts = Starts(asset, oldStmts);
        int retIdx = oldStmts.FindIndex(s => s is EX_Return);
        if (retIdx < 0) throw new InvalidDataException("GradientTonic: Return missing");

        // One full Gradient Charge instead of the donor's 5%.
        foreach (var st in oldStmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_DoubleConst dc && Math.Abs(dc.Value - 0.05) < 1e-9) dc.Value = 1.0;
            });

        var eq = EnsureNativeFunction(asset, "KismetMathLibrary", "EqualEqual_NameName");
        var gate = new EX_JumpIfNot
        {
            BooleanExpression = new EX_CallMath
            {
                StackNode = eq,
                Parameters = new KismetExpression[]
                {
                    LocalVar(asset, fn, "K2Node_CustomEvent_ShardID"),
                    new EX_NameConst { Value = FName.FromString(asset, "EnergyTint_Shard") },
                },
            },
            CodeOffset = 0,
        };

        uint point = oldStarts[idx];
        long delta = gate.GetSize(asset);
        ShiftTargetsStrict(asset, oldStmts, point, delta);
        ShiftExternalEntries(asset, fn, point, delta);
        gate.CodeOffset = (uint)(oldStarts[retIdx] + delta);
        var newStmts = oldStmts.Take(idx).Concat(new[] { gate }).Concat(oldStmts.Skip(idx)).ToList();
        fn.ScriptBytecode = newStmts.ToArray();
        MayhemFixKit.RecalcContextSkips(asset, fn);
        Pictos15Support.SetCdoText(asset, "Gradient Tonic",
            "Using an Energy Tint also grants 1 Gradient Charge.");
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Volatile Tint
    // ─────────────────────────────────────────────────────────────────────

    private static void PatchVolatileTint(UAsset asset)
    {
        var fn = Pictos15Support.FindUbergraph(asset)
            ?? throw new InvalidDataException("VolatileTint: no ubergraph");
        var oldStmts = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("VolatileTint: no bytecode");
        var oldStarts = Starts(asset, oldStmts);

        // New locals: array of living allies + selected buff class (object ptr).
        var alliesPtr = AddArrayLocal(asset, fn, "E33VolatileAllies");
        var selectedPtr = AddObjectLocal(asset, fn, "E33VolatileSelectedClass");
        // Type the selected-class local as Object/Class rather than the cloned stats class.
        {
            var classObj = EnsureCdoImport(asset, "/Script/CoreUObject", "Class", "Class");
            foreach (var p in fn.LoadedProperties ?? Array.Empty<FProperty>())
                if (p.Name.ToString() == "E33VolatileSelectedClass" && p is FObjectProperty op)
                    op.PropertyClass = classObj;
        }

        // Callback gate becomes any of the three Tint shards (reuse the donor's bool local).
        var eq = EnsureNativeFunction(asset, "KismetMathLibrary", "EqualEqual_NameName");
        var or = EnsureNativeFunction(asset, "KismetMathLibrary", "BooleanOR");
        KismetExpression Eq(string shard) => new EX_CallMath
        {
            StackNode = eq,
            Parameters = new KismetExpression[]
            {
                LocalVar(asset, fn, "K2Node_CustomEvent_ShardID"),
                new EX_NameConst { Value = FName.FromString(asset, shard) },
            },
        };
        KismetExpression Or(KismetExpression a, KismetExpression b) => new EX_CallMath
        {
            StackNode = or,
            Parameters = new KismetExpression[] { a, b },
        };
        var anyTint = Or(Eq(TintShards[0]), Or(Eq(TintShards[1]), Eq(TintShards[2])));
        var tintCheck = oldStmts.OfType<EX_LetBool>().FirstOrDefault(lb =>
            lb.VariableExpression is EX_LocalVariable lv
            && PtrName(lv.Variable) == "CallFunc_EqualEqual_NameName_ReturnValue")
            ?? throw new InvalidDataException("VolatileTint: donor tint check missing");
        tintCheck.AssignmentExpression = anyTint;

        // Redirect the loop's array source from item targets to all living heroes.
        foreach (var st in oldStmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_LocalVariable lv && PtrName(lv.Variable) == "K2Node_CustomEvent_TargetCharacterBases")
                    lv.Variable = alliesPtr;
            });

        // Select a random buff class once per Tint use: 2 random bools -> 1 of 4 classes.
        var selectObject = EnsureNativeFunction(asset, "KismetMathLibrary", "SelectObject");
        var randomBool = EnsureNativeFunction(asset, "KismetMathLibrary", "RandomBool");
        var powerfulIdx = EnsureClassImport(asset,
            "/Game/Gameplay/Buffs/StatsBuffs/BP_BattleBuff_Powerful_125", "BP_BattleBuff_Powerful_125_C");
        var shellIdx = EnsureClassImport(asset,
            "/Game/Gameplay/Buffs/StatsBuffs/BP_BattleBuff_Defense15", "BP_BattleBuff_Defense15_C");
        var rushIdx = EnsureClassImport(asset,
            "/Game/Gameplay/Buffs/ParentClasses/BP_BattleBuff_Speed", "BP_BattleBuff_Speed_C");
        var regenIdx = EnsureClassImport(asset,
            "/Game/Gameplay/Buffs/UniqueBuffs/BP_BattleBuff_Regen", "BP_BattleBuff_Regen_C");
        KismetExpression Rand() => new EX_CallMath
        {
            StackNode = randomBool,
            Parameters = Array.Empty<KismetExpression>(),
        };
        KismetExpression Select(FPackageIndex a, FPackageIndex b, KismetExpression cond) => new EX_CallMath
        {
            StackNode = selectObject,
            Parameters = new KismetExpression[]
            {
                new EX_ObjectConst { Value = a },
                new EX_ObjectConst { Value = b },
                cond,
            },
        };
        KismetExpression SelectMix(KismetExpression a, KismetExpression b, KismetExpression cond) => new EX_CallMath
        {
            StackNode = selectObject,
            Parameters = new KismetExpression[] { a, b, cond },
        };
        var low = Select(powerfulIdx, shellIdx, Rand());
        var high = Select(rushIdx, regenIdx, Rand());
        var selectLet = new EX_LetObj
        {
            VariableExpression = new EX_LocalVariable { Variable = selectedPtr },
            AssignmentExpression = SelectMix(low, high, Rand()),
        };

        // Point the spawned buff at the selected class.
        var spawn = oldStmts.OfType<EX_LetObj>().FirstOrDefault(lo =>
            lo.AssignmentExpression is EX_CallMath cm && ImportName(asset, cm.StackNode) == "SpawnObject")
            ?? throw new InvalidDataException("VolatileTint: SpawnObject let not found");
        int spawnIdx = oldStmts.IndexOf(spawn);
        ((EX_CallMath)spawn.AssignmentExpression).Parameters[0] =
            new EX_LocalVariable { Variable = selectedPtr };

        // Enforce one duration across the whole random pool (Powerful/Shell/Rush/Regen):
        // set TurnDuration=3 on the spawned buff before ActivateBuff, every loop iteration.
        var setIntFn = EnsureNativeFunction(asset, "KismetSystemLibrary", "SetIntPropertyByName");
        var setDuration = new EX_CallMath
        {
            StackNode = setIntFn,
            Parameters = new KismetExpression[]
            {
                new EX_LocalVariable { Variable = LocalPtr(asset, fn, "CallFunc_SpawnObject_ReturnValue") },
                new EX_NameConst { Value = FName.FromString(asset, "TurnDuration") },
                new EX_IntConst { Value = 3 },
            },
        };

        // Insert selectedClass=random + GetAllAliveHeroes before loop init (#16), and
        // SetIntPropertyByName(TurnDuration=3) immediately after SpawnObject (#8).
        var targetingCdo = EnsureCdoImport(asset,
            "/Game/Gameplay/Battle/Targeting/FL_TargetingHelpers",
            "FL_TargetingHelpers_C", "Default__FL_TargetingHelpers_C");
        var fetchAllies = new EX_Context
        {
            ObjectExpression = new EX_ObjectConst { Value = targetingCdo },
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetAllAliveHeroes"),
                Parameters = new KismetExpression[]
                {
                    new EX_Self(),
                    new EX_LocalVariable { Variable = alliesPtr },
                },
            },
        };
        var preBlock = new List<KismetExpression> { selectLet, fetchAllies };

        const int loopInitIdx = 16;
        if (spawnIdx >= loopInitIdx)
            throw new InvalidDataException("VolatileTint: spawn statement moved past loop init");
        var newStmts = new List<KismetExpression>();
        var oldToNewIndex = new int[oldStmts.Count];
        int preBlockStartIdx = -1;
        for (int i = 0; i < oldStmts.Count; i++)
        {
            if (i == loopInitIdx)
            {
                preBlockStartIdx = newStmts.Count;
                newStmts.AddRange(preBlock);
            }
            oldToNewIndex[i] = newStmts.Count;
            newStmts.Add(oldStmts[i]);
            if (i == spawnIdx)
                newStmts.Add(setDuration);
        }
        if (preBlockStartIdx < 0)
            throw new InvalidDataException("VolatileTint: loop init statement missing");
        var newStarts = Starts(asset, newStmts);
        var map = new Dictionary<uint, uint>();
        for (int i = 0; i < oldStarts.Count; i++)
        {
            int newIdx = i == loopInitIdx ? preBlockStartIdx : oldToNewIndex[i];
            map[oldStarts[i]] = newStarts[newIdx];
        }
        RemapTargetsByOffset(asset, newStmts, map);
        RemapExternalEntryPoints(asset, fn, map);
        fn.ScriptBytecode = newStmts.ToArray();
        MayhemFixKit.RecalcContextSkips(asset, fn);
        Pictos15Support.SetCdoText(asset, "Volatile Tint",
            "Using any Tint also applies a random buff to all allies.");
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Liquid Courage
    // ─────────────────────────────────────────────────────────────────────

    private const string LiquidBuffSharedRootName = "LiquidCourageBuffDonor";

    private static string GetLiquidBuffSharedRoot() =>
        PictosCreateKit.EnsureExtractedShared(LiquidBuffSharedRootName,
            "BP_BattleBuff_Powerful_125", "BP_BattleBuff_Power", "BP_BattleBuffInstance");

    private static void StageLiquidBuff(string modDir, int tier)
    {
        var root = GetLiquidBuffSharedRoot();
        var src = PictosCreateKit.FindAsset(root, "BP_BattleBuff_Powerful_125.uasset")
            ?? throw new FileNotFoundException("BP_BattleBuff_Powerful_125.uasset");
        var stem = $"BP_LU_LiquidCourage{tier}_Buff";
        var dest = Path.Combine(modDir, "Sandfall/Content/Gameplay/Buffs/StatsBuffs", stem + ".uasset");
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        // Open the SOURCE from the shared donor+parent extraction root where the schema
        // chain (Powerful_125 -> Power -> BattleBuffInstance) resolves standalone.
        var asset = PictosCreateKit.OpenAsset(src);
        PictosCreateKit.RetargetPackage(asset, dest, "BP_BattleBuff_Powerful_125", stem);

        // Retarget the FName.Number trap leftovers: the donor's ubergraph FName Value is
        // ExecuteUbergraph_BP_BattleBuff_Powerful with Number=125 (not spelled in the name
        // map), and the package path string lacks the _125 suffix. Sweep both forms, clear
        // stale Numbers, and make the cloned ubergraph name match the new class.
        var newUber = "ExecuteUbergraph_" + stem;
        var names = asset.GetNameMapIndexList();
        for (int i = 0; i < names.Count; i++)
        {
            var s = names[i]?.Value;
            if (string.IsNullOrEmpty(s)) continue;
            var next = s.Replace("BP_BattleBuff_Powerful_125", stem, StringComparison.Ordinal)
                .Replace("BP_BattleBuff_Powerful", stem, StringComparison.Ordinal);
            if (next != s) asset.SetNameReference(i, FString.FromString(next));
        }
        foreach (var exp in asset.Exports)
        {
            var val = exp.ObjectName.Value?.ToString() ?? "";
            if (val.Contains("BP_BattleBuff_Powerful", StringComparison.Ordinal))
                exp.ObjectName = FName.FromString(asset, val.Replace("BP_BattleBuff_Powerful_125", stem)
                    .Replace("BP_BattleBuff_Powerful", stem));
            if (exp.ObjectName.Number != 0 && (exp.ObjectName.Value?.ToString().Contains(stem, StringComparison.Ordinal) == true
                || exp.ObjectName.Value?.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal) == true))
                exp.ObjectName.Number = 0;
        }
        foreach (var imp in asset.Imports)
        {
            var val = imp.ObjectName.Value?.ToString() ?? "";
            if (val.Contains("BP_BattleBuff_Powerful", StringComparison.Ordinal))
                imp.ObjectName = FName.FromString(asset, val.Replace("BP_BattleBuff_Powerful_125", stem)
                    .Replace("BP_BattleBuff_Powerful", stem));
            if (imp.ObjectName.Number != 0 && (imp.ObjectName.Value?.ToString().Contains(stem, StringComparison.Ordinal) == true
                || imp.ObjectName.Value?.ToString().Contains("Powerful", StringComparison.Ordinal) == true))
                imp.ObjectName.Number = 0;
        }
        foreach (var cls in asset.Exports.OfType<ClassExport>())
        {
            var items = new List<KeyValuePair<FName, FPackageIndex>>();
            for (int i = 0; i < cls.FuncMap.Count; i++) items.Add(cls.FuncMap.GetItem(i));
            cls.FuncMap.Clear();
            foreach (var kv in items)
            {
                var k = kv.Key;
                var val = k.Value?.ToString() ?? "";
                if (val.Contains("BP_BattleBuff_Powerful", StringComparison.Ordinal))
                    k = FName.FromString(asset, val.Replace("BP_BattleBuff_Powerful_125", stem)
                        .Replace("BP_BattleBuff_Powerful", stem));
                if (val.Contains("ExecuteUbergraph_", StringComparison.Ordinal))
                    k = new FName(asset, FString.FromString(newUber), 0);
                else if (k.Number != 0) k.Number = 0;
                cls.FuncMap.Add(k, kv.Value);
            }
        }
        // Name the ubergraph explicitly for the clone (Number=0).
        var uberFn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.Value?.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal) == true);
        if (uberFn is null)
            throw new InvalidDataException("LiquidCourage buff clone: ubergraph function not found");
        uberFn.ObjectName = new FName(asset, FString.FromString(newUber), 0);

        var classExport = asset.Exports.OfType<ClassExport>().FirstOrDefault()
            ?? throw new InvalidDataException("LiquidCourage buff clone: ClassExport not found");
        var selfClass = FPackageIndex.FromExport(asset.Exports.IndexOf(classExport));
        var classExportName = classExport.ObjectName.ToString();
        if (!classExportName.Contains(stem, StringComparison.Ordinal))
            throw new InvalidDataException(
                $"LiquidCourage buff clone: class export {classExportName} does not match {stem}");

        double mult = 1.0 + LiquidPct[$"LiquidCourage{tier}"];
        bool patched = false, familyPatched = false, typePatched = false, iconPatched = false;
        foreach (var export in asset.Exports.OfType<NormalExport>())
        {
            if (!export.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal)) continue;
            foreach (var p in export.Data)
            {
                var n = DataTableEditor.CleanName(p.Name);
                if (n == "DamageMultiplier" && p is DoublePropertyData d)
                {
                    d.Value = mult;
                    patched = true;
                }
                else if (n == "BuffFamily" && p is ObjectPropertyData fam)
                {
                    // Independent family per tier: self class export, never vanilla Power_C.
                    fam.Value = selfClass;
                    familyPatched = true;
                }
                else if (n == "Type")
                {
                    // Hidden BattleModifier: WBP_BattleEffectsBox.ShouldBuffBeAdded hides it
                    // from both status/stat-modifier bars and ActivateBuff skips the
                    // CharacterReactionSystem OnCharacterBuffed callback for Type == 5.
                    if (p is EnumPropertyData ep)
                    {
                        ep.Value = FName.FromString(asset, "NewEnumerator5");
                        typePatched = true;
                    }
                    else if (p is BytePropertyData bp)
                    {
                        bp.ByteType = BytePropertyType.FName;
                        bp.EnumValue = FName.FromString(asset, "NewEnumerator5");
                        typePatched = true;
                    }
                }
                else if (n == "Icon" && p is ObjectPropertyData icon)
                {
                    icon.Value = FPackageIndex.FromRawIndex(0);
                    iconPatched = true;
                }
                else if ((n == "SoundActivation" || n == "BuffActivationSound")
                    && p is UAssetAPI.PropertyTypes.Structs.StructPropertyData sound)
                {
                    // Clear the DataTableRowHandle (DataTable/RowName) so no activation SFX.
                    foreach (var f in sound.Value)
                    {
                        var fn = DataTableEditor.CleanName(f.Name);
                        if (fn == "DataTable" && f is ObjectPropertyData dt)
                            dt.Value = FPackageIndex.FromRawIndex(0);
                        else if (fn == "RowName" && f is NamePropertyData rn)
                            rn.Value = FName.FromString(asset, "None");
                    }
                }
            }
        }
        if (!patched)
            throw new InvalidDataException("LiquidCourage buff clone: DamageMultiplier field not found");
        if (!familyPatched)
            throw new InvalidDataException("LiquidCourage buff clone: BuffFamily field not found");
        if (!typePatched)
            throw new InvalidDataException("LiquidCourage buff clone: Type field not found");
        if (!iconPatched)
            throw new InvalidDataException("LiquidCourage buff clone: Icon field not found");

        // The donor's ubergraph shows the Powerful tutorial card, plays
        // SFX_FB_Effect_Powerfull_Activate and calls the parent ActivateBuff
        // (which spawns the "Powerful" feedback popup). The damage modifier lives
        // entirely in the inherited BP_BattleBuff_Power.ProcessDealtRawDamages, so
        // the clone's presentation graph can be a pure no-op return.
        var noop = new KismetExpression[]
        {
            new EX_Return { ReturnExpression = new EX_Nothing() },
            new EX_EndOfScript(),
        };
        uint noopSize = 0;
        foreach (var st in noop) noopSize += (uint)st.GetSize(asset);
        uberFn.ScriptBytecode = noop;
        uberFn.ScriptBytecodeSize = (int)noopSize;

        Pictos15Support.SetCdoText(asset,
            "Liquid Courage " + Roman(tier),
            $"+{LiquidPct[$"LiquidCourage{tier}"] * 100:0}% damage for your next turn.");
        asset.Write(dest);
    }

    private static void PatchLiquidCourage(UAsset asset, int tier)
    {
        var fn = Pictos15Support.FindUbergraph(asset)
            ?? throw new InvalidDataException("LiquidCourage: no ubergraph");
        var oldStmts = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("LiquidCourage: no bytecode");
        int idx = oldStmts.FindIndex(s => HasVirtualCall(s, "GainAP"));
        if (idx < 0) throw new InvalidDataException("LiquidCourage: GainAP statement not found");

        var gate = MakeAnyTintGate(asset, fn, skipTarget: 0);
        var buffPtr = AddObjectLocal(asset, fn, "E33LiquidBuff");
        var dizzyPtr = AddObjectLocal(asset, fn, "E33LiquidDizzyBuff");
        var okPtr = AddBoolLocal(asset, fn, "E33LiquidActivateOk");

        var spawnFn = EnsureNativeFunction(asset, "GameplayStatics", "SpawnObject");
        var setIntFn = EnsureNativeFunction(asset, "KismetSystemLibrary", "SetIntPropertyByName");
        var buffClass = EnsureClassImport(asset,
            $"/Game/Gameplay/Buffs/StatsBuffs/BP_LU_LiquidCourage{tier}_Buff",
            $"BP_LU_LiquidCourage{tier}_Buff_C");
        var dizzyClass = EnsureClassImport(asset,
            "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Dizzy",
            "BP_BattleBuff_Dizzy_C");

        KismetExpression SourceStats() => LocalVar(asset, fn, "K2Node_CustomEvent_SourceCharacterStats");
        EX_LocalVariable BuffLocal(KismetPropertyPointer p) => new EX_LocalVariable { Variable = p };

        void AddBuff(KismetPropertyPointer objPtr, FPackageIndex cls, List<KismetExpression> block)
        {
            block.Add(new EX_LetObj
            {
                VariableExpression = BuffLocal(objPtr),
                AssignmentExpression = new EX_CallMath
                {
                    StackNode = spawnFn,
                    Parameters = new KismetExpression[]
                    {
                        new EX_ObjectConst { Value = cls },
                        SourceStats(),
                    },
                },
            });
            block.Add(new EX_CallMath
            {
                StackNode = setIntFn,
                Parameters = new KismetExpression[]
                {
                    BuffLocal(objPtr),
                    new EX_NameConst { Value = FName.FromString(asset, "TurnDuration") },
                    // BattleBuffComponent.ActivateBuff adds +1 to TurnDuration when
                    // the owner is the current character (using a Tint happens on
                    // the owner's turn), so 1 becomes 2 -> survives the end-of-turn
                    // tick -> active for the next turn -> expires at its end.
                    new EX_IntConst { Value = 1 },
                },
            });
            block.Add(new EX_Context
            {
                ObjectExpression = SourceStats(),
                RValuePointer = new KismetPropertyPointer(new FFieldPath()),
                ContextExpression = new EX_LocalVirtualFunction
                {
                    VirtualFunctionName = FName.FromString(asset, "ActivateBuff"),
                    Parameters = new KismetExpression[]
                    {
                        BuffLocal(objPtr),
                        new EX_ByteConst { Value = 4 },
                        SourceStats(),
                        new EX_LocalVariable { Variable = okPtr },
                    },
                },
            });
        }

        var block = new List<KismetExpression> { gate };
        AddBuff(buffPtr, buffClass, block);
        AddBuff(dizzyPtr, dizzyClass, block);
        ReplaceStatementWithBlock(asset, fn, oldStmts, idx, block, gate);
        var pct = (int)Math.Round(LiquidPct[$"LiquidCourage{tier}"] * 100);
        Pictos15Support.SetCdoText(asset, "Liquid Courage " + Roman(tier),
            $"Using a Tint grants +{pct}% damage for your next turn and applies Dizzy.");
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Shared bytecode helpers
    // ─────────────────────────────────────────────────────────────────────

    private static EX_JumpIfNot MakeAnyTintGate(UAsset asset, FunctionExport fn, uint skipTarget)
    {
        var eq = EnsureNativeFunction(asset, "KismetMathLibrary", "EqualEqual_NameName");
        var or = EnsureNativeFunction(asset, "KismetMathLibrary", "BooleanOR");
        KismetExpression Eq(string shard) => new EX_CallMath
        {
            StackNode = eq,
            Parameters = new KismetExpression[]
            {
                LocalVar(asset, fn, "K2Node_CustomEvent_ShardID"),
                new EX_NameConst { Value = FName.FromString(asset, shard) },
            },
        };
        KismetExpression Or(KismetExpression a, KismetExpression b) => new EX_CallMath
        {
            StackNode = or,
            Parameters = new KismetExpression[] { a, b },
        };
        KismetExpression cond = Eq(TintShards[0]);
        for (int i = 1; i < TintShards.Length; i++) cond = Or(cond, Eq(TintShards[i]));
        return new EX_JumpIfNot { BooleanExpression = cond, CodeOffset = skipTarget };
    }

    private static void ReplaceStatementWithBlock(UAsset asset, FunctionExport fn,
        List<KismetExpression> oldStmts, int idx, List<KismetExpression> block, EX_JumpIfNot gate,
        EX_JumpIfNot? secondReturnGate = null)
    {
        var oldStarts = Starts(asset, oldStmts);
        uint point = oldStarts[idx];
        long blockSize = block.Sum(s => (long)s.GetSize(asset));
        long delta = blockSize - oldStmts[idx].GetSize(asset);
        if (delta < 0)
            throw new InvalidDataException("ReplaceStatementWithBlock: block smaller than replaced statement");
        int retIdx = oldStmts.FindIndex(s => s is EX_Return);
        if (retIdx < 0 || retIdx < idx)
            throw new InvalidDataException("ReplaceStatementWithBlock: Return after callback not found");
        ShiftTargetsStrict(asset, oldStmts, point, delta);
        ShiftExternalEntries(asset, fn, point, delta);
        // Failed gate / failed action goes straight to Return (skips the donor notify banner).
        uint newReturnOffset = (uint)(oldStarts[retIdx] + delta);
        gate.CodeOffset = newReturnOffset;
        if (secondReturnGate is not null) secondReturnGate.CodeOffset = newReturnOffset;
        var newStmts = oldStmts.Take(idx).Concat(block).Concat(oldStmts.Skip(idx + 1)).ToList();
        fn.ScriptBytecode = newStmts.ToArray();
        MayhemFixKit.RecalcContextSkips(asset, fn);
    }

    private static void ShiftTargetsStrict(UAsset asset, IEnumerable<KismetExpression> stmts,
        uint point, long delta)
    {
        if (delta == 0) return;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                switch (e)
                {
                    case EX_Jump j when j.CodeOffset > point:
                        j.CodeOffset = (uint)((long)j.CodeOffset + delta); break;
                    case EX_JumpIfNot jn when jn.CodeOffset > point:
                        jn.CodeOffset = (uint)((long)jn.CodeOffset + delta); break;
                    case EX_PushExecutionFlow pf when pf.PushingAddress > point:
                        pf.PushingAddress = (uint)((long)pf.PushingAddress + delta); break;
                    case EX_SwitchValue sv:
                        if (sv.EndGotoOffset > point) sv.EndGotoOffset = (uint)((long)sv.EndGotoOffset + delta);
                        for (int i = 0; i < sv.Cases.Length; i++)
                            if (sv.Cases[i].NextOffset > point)
                                sv.Cases[i].NextOffset = (uint)((long)sv.Cases[i].NextOffset + delta);
                        break;
                }
            });
    }

    private static void ShiftExternalEntries(UAsset asset, FunctionExport uber, uint point, long delta)
    {
        if (delta == 0) return;
        foreach (var other in asset.Exports.OfType<FunctionExport>())
        {
            if (ReferenceEquals(other, uber) || other.ScriptBytecode is null) continue;
            MayhemFixKit.Walk(other.ScriptBytecode, e =>
            {
                if (e is EX_IntConst ic && ic.Value > point)
                    ic.Value = (int)(ic.Value + delta);
            });
        }
    }

    private static void RemapTargetsByOffset(UAsset asset, IEnumerable<KismetExpression> stmts,
        Dictionary<uint, uint> map)
    {
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                switch (e)
                {
                    case EX_Jump j when map.TryGetValue(j.CodeOffset, out var t1): j.CodeOffset = t1; break;
                    case EX_JumpIfNot jn when map.TryGetValue(jn.CodeOffset, out var t2): jn.CodeOffset = t2; break;
                    case EX_PushExecutionFlow pf when map.TryGetValue(pf.PushingAddress, out var t3): pf.PushingAddress = t3; break;
                    case EX_SwitchValue sv:
                        if (map.TryGetValue(sv.EndGotoOffset, out var t4)) sv.EndGotoOffset = t4;
                        for (int i = 0; i < sv.Cases.Length; i++)
                            if (map.TryGetValue(sv.Cases[i].NextOffset, out var t5)) sv.Cases[i].NextOffset = t5;
                        break;
                }
            });
    }

    private static void RemapExternalEntryPoints(UAsset asset, FunctionExport uber, Dictionary<uint, uint> map)
    {
        foreach (var other in asset.Exports.OfType<FunctionExport>())
        {
            if (ReferenceEquals(other, uber) || other.ScriptBytecode is null) continue;
            MayhemFixKit.Walk(other.ScriptBytecode, e =>
            {
                if (e is EX_IntConst ic && map.TryGetValue((uint)ic.Value, out var nt))
                    ic.Value = (int)nt;
            });
        }
    }

    private static List<uint> Starts(UAsset asset, IReadOnlyList<KismetExpression> stmts)
    {
        var list = new List<uint>(stmts.Count);
        uint p = 0;
        foreach (var s in stmts) { list.Add(p); p += (uint)s.GetSize(asset); }
        return list;
    }

    private static void RenamePtr(UAsset asset, KismetPropertyPointer? ptr, string newName)
    {
        if (ptr?.New?.Path is { Length: > 0 } path)
            path[0] = FName.FromString(asset, newName);
    }

    private static string PtrName(KismetPropertyPointer? p) =>
        p?.New?.Path?.FirstOrDefault()?.ToString() ?? "";

    private static string ImportName(UAsset asset, FPackageIndex? idx) =>
        idx is not null && idx.IsImport() && Math.Abs(idx.Index) - 1 < asset.Imports.Count
            ? asset.Imports[Math.Abs(idx.Index) - 1].ObjectName.ToString()
            : "";

    private static KismetPropertyPointer LocalPtr(UAsset asset, FunctionExport fn, string name) =>
        new(new FFieldPath(new[] { FName.FromString(asset, name) },
            FPackageIndex.FromExport(asset.Exports.IndexOf(fn))));

    private static EX_LocalVariable LocalVar(UAsset asset, FunctionExport fn, string name) =>
        new() { Variable = LocalPtr(asset, fn, name) };

    private static bool HasVirtualCall(KismetExpression stmt, string name)
    {
        bool hit = false;
        MayhemFixKit.Walk(new[] { stmt }, e =>
        {
            if (hit) return;
            if (e is EX_LocalVirtualFunction lv && lv.VirtualFunctionName.ToString() == name) hit = true;
            else if (e is EX_VirtualFunction vf && vf.VirtualFunctionName.ToString() == name) hit = true;
        });
        return hit;
    }

    private static object ShallowClone(object o) =>
        o.GetType().GetMethod("MemberwiseClone",
            BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(o, null)!;

    private static void ConvertPropToInt(UAsset asset, FunctionExport fn, string name)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        for (int i = 0; i < props.Count; i++)
        {
            if (props[i].Name.ToString() != name) continue;
            var neu = (FProperty)ShallowClone(props[i]);
            neu.SerializedType = FName.FromString(asset, "IntProperty");
            neu.ElementSize = 4;
            neu.ArrayDim = EArrayDim.TArray;
            props[i] = neu;
            fn.LoadedProperties = props.ToArray();
            return;
        }
        throw new InvalidDataException($"{fn.ObjectName}: property {name} not found");
    }

    private static KismetPropertyPointer AddBoolLocal(UAsset asset, FunctionExport fn, string name)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        if (props.Any(p => p.Name.ToString() == name)) return LocalPtr(asset, fn, name);
        var tpl = props.OfType<FBoolProperty>().FirstOrDefault()
            ?? asset.Exports.OfType<FunctionExport>().SelectMany(f => f.LoadedProperties ?? Array.Empty<FProperty>())
                .OfType<FBoolProperty>().FirstOrDefault()
            ?? throw new InvalidDataException("No FBoolProperty template in " + fn.ObjectName);
        var prop = (FBoolProperty)ShallowClone(tpl);
        prop.Name = FName.FromString(asset, name);
        prop.PropertyFlags = EPropertyFlags.CPF_None;
        prop.RepIndex = 0;
        prop.ArrayDim = EArrayDim.TArray;
        prop.ElementSize = 1; prop.FieldSize = 1; prop.ByteOffset = 0; prop.ByteMask = 1; prop.FieldMask = 255;
        props.Add(prop);
        fn.LoadedProperties = props.ToArray();
        return LocalPtr(asset, fn, name);
    }

    private static KismetPropertyPointer AddObjectLocal(UAsset asset, FunctionExport fn, string name)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        if (props.Any(p => p.Name.ToString() == name)) return LocalPtr(asset, fn, name);
        var tpl = props.OfType<FObjectProperty>().FirstOrDefault()
            ?? asset.Exports.OfType<FunctionExport>().SelectMany(f => f.LoadedProperties ?? Array.Empty<FProperty>())
                .OfType<FObjectProperty>().FirstOrDefault()
            ?? throw new InvalidDataException("No FObjectProperty template in " + fn.ObjectName);
        var prop = (FObjectProperty)ShallowClone(tpl);
        prop.Name = FName.FromString(asset, name);
        prop.PropertyFlags = EPropertyFlags.CPF_None;
        prop.RepIndex = 0;
        prop.ArrayDim = EArrayDim.TArray;
        prop.ElementSize = 8;
        props.Add(prop);
        fn.LoadedProperties = props.ToArray();
        return LocalPtr(asset, fn, name);
    }

    private static KismetPropertyPointer AddArrayLocal(UAsset asset, FunctionExport fn, string name)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        if (props.Any(p => p.Name.ToString() == name)) return LocalPtr(asset, fn, name);
        var tpl = props.OfType<FArrayProperty>().FirstOrDefault(p => p.Inner is FObjectProperty)
            ?? asset.Exports.OfType<FunctionExport>().SelectMany(f => f.LoadedProperties ?? Array.Empty<FProperty>())
                .OfType<FArrayProperty>().FirstOrDefault(p => p.Inner is FObjectProperty)
            ?? throw new InvalidDataException("No FArrayProperty<FObjectProperty> template in " + fn.ObjectName);
        var inner = (FProperty)ShallowClone(tpl.Inner!);
        inner.ArrayDim = EArrayDim.TArray;
        var prop = new FArrayProperty
        {
            SerializedType = tpl.SerializedType,
            Name = FName.FromString(asset, name),
            Flags = tpl.Flags,
            PropertyFlags = EPropertyFlags.CPF_None,
            RepIndex = 0,
            ArrayDim = EArrayDim.TArray,
            ElementSize = tpl.ElementSize,
            Inner = inner,
        };
        props.Add(prop);
        fn.LoadedProperties = props.ToArray();
        return LocalPtr(asset, fn, name);
    }

    private static FPackageIndex EnsureCdoImport(UAsset asset, string packagePath,
        string className, string cdoName)
    {
        var existing = FindImport(asset, cdoName);
        if (existing is not null) return existing;
        var pkg = EnsurePackageImport(asset, packagePath);
        return asset.AddImport(new Import(packagePath, className, pkg, cdoName, false, asset));
    }

    private static FPackageIndex? FindImport(UAsset asset, string objectName)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
            if (asset.Imports[i].ObjectName.ToString() == objectName)
                return FPackageIndex.FromImport(i);
        return null;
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

    private static FPackageIndex EnsureNativeFunction(UAsset asset, string library, string functionName)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() != functionName) continue;
            if (imp.ClassName.ToString() != "Object") continue;
            if (!imp.OuterIndex.IsImport()) continue;
            var outer = asset.Imports[Math.Abs(imp.OuterIndex.Index) - 1];
            if (outer.ObjectName.ToString() == library) return FPackageIndex.FromImport(i);
        }
        var enginePkg = EnsurePackageImport(asset, "/Script/Engine");
        FPackageIndex? lib = null;
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == library && imp.ClassName.ToString() == "Class"
                && imp.OuterIndex.IsImport() && asset.Imports[Math.Abs(imp.OuterIndex.Index) - 1]
                    .ObjectName.ToString() == "/Script/Engine")
            {
                lib = FPackageIndex.FromImport(i); break;
            }
        }
        lib ??= asset.AddImport(new Import("/Script/CoreUObject", "Class", enginePkg, library, false, asset));
        return asset.AddImport(new Import("/Script/CoreUObject", "Object", lib, functionName, false, asset));
    }

    private static FPackageIndex? FindClassImport(UAsset asset, string className)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == className && imp.ClassName.ToString() == "BlueprintGeneratedClass")
                return FPackageIndex.FromImport(i);
        }
        return null;
    }

    private static FPackageIndex EnsureClassImport(UAsset asset, string packagePath, string className)
    {
        var existing = FindClassImport(asset, className);
        if (existing is not null) return existing;
        var pkg = EnsurePackageImport(asset, packagePath);
        return asset.AddImport(new Import("/Script/Engine", "BlueprintGeneratedClass", pkg, className, false, asset));
    }

    private static string Roman(int n) => n switch
    {
        1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", _ => n.ToString(),
    };

    public static void Verify(string modDir, Action<bool, string> check)
    {
        foreach (var spec in Specs)
        {
            var bp = PictosCreateKit.FindAsset(modDir, "BP_LU_" + spec.Id + ".uasset");
            check(bp is not null, $"{spec.Id} BP written");
            if (bp is null) continue;
            var asset = PictosCreateKit.OpenAsset(bp);
            var names = asset.GetNameMapIndexList().Select(n => n?.Value ?? "").ToHashSet();
            check(names.Contains("BP_LU_" + spec.Id + "_C"), $"{spec.Id} defines its own class");
            CheckJumps(asset, check, spec.Id, checkEntryStubs: true);

            var uber = PictosSupportFn(asset, "ExecuteUbergraph_");
            var code = uber?.ScriptBytecode?.ToList() ?? new List<KismetExpression>();
            var starts = uber?.ScriptBytecode is not null ? Starts(asset, uber.ScriptBytecode) : new List<uint>();
            int retIdx = code.FindIndex(s => s is EX_Return);
            uint retOff = retIdx >= 0 ? starts[retIdx] : uint.MaxValue;

            if (spec.Id == "CorruptingShield")
                VerifyCorruptingShield(modDir, asset, uber, code, starts, retOff, check);
            if (spec.Id == "QuickPockets")
                VerifyQuickPockets(asset, uber, code, retOff, check);
            if (spec.Id == "GradientTonic")
                VerifyGradientTonic(asset, uber, code, retOff, check);
            if (spec.Id == "VolatileTint")
                VerifyVolatileTint(asset, uber, code, check);
            if (spec.Id.StartsWith("LiquidCourage", StringComparison.Ordinal))
            {
                int tier = int.Parse(spec.Id.Substring("LiquidCourage".Length));
                VerifyLiquidCourage(modDir, asset, uber, code, retOff, tier, spec.Id, check);
            }
        }
    }

    private static void VerifyCorruptingShield(string modDir, UAsset asset, FunctionExport? uber,
        List<KismetExpression> code, List<uint> starts, uint retOff, Action<bool, string> check)
    {
        if (uber is null) { check(false, "CorruptingShield ubergraph present"); return; }
        var names = asset.GetNameMapIndexList().Select(n => n?.Value ?? "").ToHashSet();
        var cb = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "Apply Buff on Low HP");
        bool cbInts = cb?.LoadedProperties is { } cprops
            && cprops.Any(p => p.Name.ToString() == "NewHP" && p.SerializedType.ToString() == "IntProperty")
            && cprops.Any(p => p.Name.ToString() == "PreviousHP" && p.SerializedType.ToString() == "IntProperty");
        var uprops = uber.LoadedProperties ?? Array.Empty<FProperty>();
        bool uberInts = uprops.Any(p => p.Name.ToString() == "K2Node_CustomEvent_NewHP" && p.SerializedType.ToString() == "IntProperty")
            && uprops.Any(p => p.Name.ToString() == "K2Node_CustomEvent_PreviousHP" && p.SerializedType.ToString() == "IntProperty");
        check(cbInts && uberInts, "CorruptingShield callback + event params are int");

        bool bindOk = false;
        foreach (var add in code.OfType<EX_AddMulticastDelegate>())
            if (add.Delegate is EX_Context bctx && PtrName(bctx.RValuePointer) == "OnShieldPointsChanged"
                && bctx.ContextExpression is EX_InstanceVariable biv && PtrName(biv.Variable) == "OnShieldPointsChanged")
                bindOk = true;
        check(bindOk, "CorruptingShield binds OnShieldPointsChanged");

        bool lessOk = false, geOk = false, andOk = false, oldCmp = false;
        MayhemFixKit.Walk(code, e =>
        {
            if (e is not EX_CallMath cm) return;
            var fn = ImportName(asset, cm.StackNode);
            if (fn is "Less_DoubleDouble" or "Greater_DoubleDouble") oldCmp = true;
            if (fn == "Less_IntInt" && cm.Parameters.Length == 2
                && cm.Parameters[0] is EX_LocalVariable a1 && PtrName(a1.Variable) == "K2Node_CustomEvent_NewHP"
                && cm.Parameters[1] is EX_LocalVariable a2 && PtrName(a2.Variable) == "K2Node_CustomEvent_PreviousHP")
                lessOk = true;
            if (fn == "GreaterEqual_IntInt" && cm.Parameters.Length == 2
                && cm.Parameters[0] is EX_LocalVariable g1 && PtrName(g1.Variable) == "K2Node_CustomEvent_NewHP"
                && cm.Parameters[1] is EX_IntConst gi && gi.Value == 0)
                geOk = true;
            if (fn == "BooleanAND" && cm.Parameters.Length == 2) andOk = true;
        });
        check(lessOk && geOk && andOk, "CorruptingShield condition is NewPoints<PreviousPoints (ints)");
        check(!oldCmp, "CorruptingShield donor double HP comparisons removed");

        var topJumps = code.OfType<EX_Jump>().ToList();
        var lastJump = topJumps.LastOrDefault();
        check(lastJump is not null && lastJump.CodeOffset == retOff,
            "CorruptingShield post-apply jump skips removal/notify to Return");

        bool spawnBlight = false;
        foreach (var lo in code.OfType<EX_LetObj>())
            if (lo.AssignmentExpression is EX_CallMath sc && ImportName(asset, sc.StackNode) == "SpawnObject"
                && sc.Parameters.Length >= 1 && sc.Parameters[0] is EX_ObjectConst oc
                && ImportName(asset, oc.Value) == "BP_BattleBuff_Blight_C"
                && ImportPackagePath(asset, oc.Value) == "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Blight")
                spawnBlight = true;
        check(spawnBlight, "CorruptingShield spawns vanilla BP_BattleBuff_Blight");

        int durationCalls = 0; bool durationOk = false;
        MayhemFixKit.Walk(code, e =>
        {
            if (e is not EX_CallMath cm || ImportName(asset, cm.StackNode) != "SetIntPropertyByName") return;
            durationCalls++;
            if (cm.Parameters.Length >= 3
                && cm.Parameters[1] is EX_NameConst tn && tn.Value.ToString() == "TurnDuration"
                && cm.Parameters[2] is EX_IntConst ti && ti.Value == 3)
                durationOk = true;
        });
        check(durationCalls == 1 && durationOk, "CorruptingShield pins Blight TurnDuration = 3");
        check(!names.Any(n => n.Contains("SosShell_Duration")),
            "CorruptingShield no longer references SosShell_Duration");
        check(names.Contains("CorruptingShield_BuffDuration"),
            "CorruptingShield uses own duration balancing key");

        var balPath = PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset");
        if (balPath is not null)
        {
            var ed = new DataTableEditor(balPath);
            check(ed.HasRow("CorruptingShield_BuffDuration"),
                "DT_Balancing_Luminas has CorruptingShield_BuffDuration");
        }
    }

    private static void VerifyQuickPockets(UAsset asset, FunctionExport? uber,
        List<KismetExpression> code, uint retOff, Action<bool, string> check)
    {
        if (uber is null) { check(false, "QuickPockets ubergraph present"); return; }
        int gateN = 0;
        bool gateReturn = false;
        foreach (var jn in code.OfType<EX_JumpIfNot>())
        {
            if (!CheckAnyTintCondition(asset, jn.BooleanExpression, "K2Node_CustomEvent_ShardID")) continue;
            gateN++;
            gateReturn = jn.CodeOffset == retOff;
        }
        check(gateN == 1 && gateReturn, "QuickPockets tint gate targets Return");

        int forceN = 0; bool forceOk = false;
        MayhemFixKit.Walk(code, e =>
        {
            if (e is not EX_Context ctx) return;
            if (ctx.ContextExpression is not EX_LocalVirtualFunction lv || lv.VirtualFunctionName.ToString() != "Force Play Again") return;
            forceN++;
            if (ctx.ObjectExpression is EX_LocalVariable ov
                && PtrName(ov.Variable) == "K2Node_CustomEvent_SourceCharacterStats"
                && lv.Parameters.Length == 3
                && lv.Parameters[0] is EX_True && lv.Parameters[1] is EX_True
                && lv.Parameters[2] is EX_LocalVariable outv
                && PtrName(outv.Variable) == "E33QuickPocketsApplied")
                forceOk = true;
        });
        check(forceN == 1 && forceOk, "QuickPockets calls Force Play Again(True,True,out applied) on SourceCharacterStats");
        bool notifySuccessOnly = code.OfType<EX_JumpIfNot>().Any(jn =>
            jn.CodeOffset == retOff && jn.BooleanExpression is EX_LocalVariable lv
            && PtrName(lv.Variable) == "E33QuickPocketsApplied");
        check(notifySuccessOnly, "QuickPockets skips notify unless Force Play Again applied");
    }

    private static void VerifyGradientTonic(UAsset asset, FunctionExport? uber,
        List<KismetExpression> code, uint retOff, Action<bool, string> check)
    {
        if (uber is null) { check(false, "GradientTonic ubergraph present"); return; }
        int gateN = 0; bool gateReturn = false;
        foreach (var jn in code.OfType<EX_JumpIfNot>())
            if (EqualsNameNameGate(asset, jn.BooleanExpression, "K2Node_CustomEvent_ShardID", "EnergyTint_Shard"))
            {
                gateN++;
                gateReturn = jn.CodeOffset == retOff;
            }
        check(gateN == 1 && gateReturn, "GradientTonic EnergyTint gate targets Return");
        int changeN = 0; bool chargeOne = false; bool hasTiny = false;
        MayhemFixKit.Walk(code, e =>
        {
            if (e is EX_DoubleConst dc && Math.Abs(dc.Value - 0.05) < 1e-9) hasTiny = true;
            if (e is EX_LocalVirtualFunction lv && lv.VirtualFunctionName.ToString() == "ChangeGradientGauge")
            {
                changeN++;
                if (lv.Parameters.Length >= 1 && lv.Parameters[0] is EX_DoubleConst d1 && Math.Abs(d1.Value - 1.0) < 1e-9)
                    chargeOne = true;
            }
        });
        check(changeN == 1 && chargeOne, "GradientTonic ChangeGradientGauge uses 1.0 charge");
        check(!hasTiny, "GradientTonic donor 0.05 charge removed");
    }

    private static void VerifyVolatileTint(UAsset asset, FunctionExport? uber,
        List<KismetExpression> code, Action<bool, string> check)
    {
        if (uber is null) { check(false, "VolatileTint ubergraph present"); return; }
        bool tintGate = code.OfType<EX_LetBool>().Any(lb =>
            lb.VariableExpression is EX_LocalVariable lv
            && PtrName(lv.Variable) == "CallFunc_EqualEqual_NameName_ReturnValue"
            && CheckAnyTintCondition(asset, lb.AssignmentExpression, "K2Node_CustomEvent_ShardID"));
        check(tintGate, "VolatileTint gates on all three Tint shards via BooleanOR");

        int getAllN = 0; bool getAllOk = false;
        MayhemFixKit.Walk(code, e =>
        {
            if (e is not EX_Context ctx) return;
            if (ctx.ContextExpression is not EX_LocalVirtualFunction lv || lv.VirtualFunctionName.ToString() != "GetAllAliveHeroes") return;
            getAllN++;
            if (ctx.ObjectExpression is EX_ObjectConst oc
                && ImportName(asset, oc.Value) == "Default__FL_TargetingHelpers_C"
                && lv.Parameters.Length == 2
                && lv.Parameters[0] is EX_Self
                && lv.Parameters[1] is EX_LocalVariable av
                && PtrName(av.Variable) == "E33VolatileAllies")
                getAllOk = true;
        });
        check(getAllN == 1 && getAllOk, "VolatileTint calls FL_TargetingHelpers.GetAllAliveHeroes(self, E33VolatileAllies)");

        int allyRefs = 0; bool oldTargetRef = false;
        MayhemFixKit.Walk(code, e =>
        {
            if (e is EX_LocalVariable lv)
            {
                var n = PtrName(lv.Variable);
                if (n == "E33VolatileAllies") allyRefs++;
                if (n == "K2Node_CustomEvent_TargetCharacterBases") oldTargetRef = true;
            }
        });
        check(allyRefs >= 3 && !oldTargetRef, "VolatileTint loop reads E33VolatileAllies (not item targets)");

        int selectN = 0, randN = 0;
        var pool = new HashSet<string>();
        MayhemFixKit.Walk(code, e =>
        {
            if (e is EX_CallMath cm)
            {
                var fn = ImportName(asset, cm.StackNode);
                if (fn == "SelectObject") selectN++;
                if (fn == "RandomBool") randN++;
            }
            if (e is EX_ObjectConst oc)
            {
                var imp = ImportName(asset, oc.Value);
                if (imp is "BP_BattleBuff_Powerful_125_C" or "BP_BattleBuff_Defense15_C"
                    or "BP_BattleBuff_Speed_C" or "BP_BattleBuff_Regen_C")
                    pool.Add(imp);
            }
        });
        check(selectN == 3 && randN >= 3 && pool.Count == 4,
            "VolatileTint nested SelectObject/RandomBool covers all four buff classes");

        bool spawnSelected = false;
        foreach (var lo in code.OfType<EX_LetObj>())
            if (lo.AssignmentExpression is EX_CallMath sc && ImportName(asset, sc.StackNode) == "SpawnObject"
                && sc.Parameters.Length >= 1 && sc.Parameters[0] is EX_LocalVariable sv
                && PtrName(sv.Variable) == "E33VolatileSelectedClass")
                spawnSelected = true;
        check(spawnSelected, "VolatileTint SpawnObject uses selected buff class local");

        int spawnIdx = -1, durIdx = -1, actIdx = -1; bool durOk = false; int durN = 0;
        for (int i = 0; i < code.Count; i++)
        {
            if (code[i] is EX_LetObj lo && lo.AssignmentExpression is EX_CallMath sc
                && ImportName(asset, sc.StackNode) == "SpawnObject" && spawnIdx < 0) spawnIdx = i;
            if (code[i] is EX_CallMath cm && ImportName(asset, cm.StackNode) == "SetIntPropertyByName")
            {
                durN++; durIdx = i;
                if (cm.Parameters.Length >= 3
                    && cm.Parameters[0] is EX_LocalVariable dv && PtrName(dv.Variable) == "CallFunc_SpawnObject_ReturnValue"
                    && cm.Parameters[1] is EX_NameConst tn && tn.Value.ToString() == "TurnDuration"
                    && cm.Parameters[2] is EX_IntConst ti && ti.Value == 3)
                    durOk = true;
            }
            if (actIdx < 0 && HasVirtualCall(code[i], "ActivateBuff")) actIdx = i;
        }
        check(durN == 1 && durOk && spawnIdx >= 0 && durIdx > spawnIdx && durIdx < actIdx,
            "VolatileTint pins TurnDuration=3 on spawned buff before ActivateBuff");
    }

    private static void VerifyLiquidCourage(string modDir, UAsset asset, FunctionExport? uber,
        List<KismetExpression> code, uint retOff, int tier, string id, Action<bool, string> check)
    {
        if (uber is null) { check(false, id + " ubergraph present"); return; }
        var stem = $"BP_LU_LiquidCourage{tier}_Buff";
        var names = asset.GetNameMapIndexList().Select(n => n?.Value ?? "").ToHashSet();
        bool gateReturn = code.OfType<EX_JumpIfNot>().Any(jn =>
            jn.CodeOffset == retOff
            && CheckAnyTintCondition(asset, jn.BooleanExpression, "K2Node_CustomEvent_ShardID"));
        check(gateReturn, $"{id} tint gate targets Return");

        var durations = new Dictionary<string, int>();
        int durN = 0;
        foreach (var cm in code.OfType<EX_CallMath>())
        {
            if (ImportName(asset, cm.StackNode) != "SetIntPropertyByName") continue;
            durN++;
            if (cm.Parameters.Length >= 3
                && cm.Parameters[0] is EX_LocalVariable dv
                && cm.Parameters[1] is EX_NameConst tn && tn.Value.ToString() == "TurnDuration"
                && cm.Parameters[2] is EX_IntConst ti)
                durations[PtrName(dv.Variable)] = ti.Value;
        }
        check(durN == 2
            && durations.TryGetValue("E33LiquidBuff", out int d1) && d1 == 1
            && durations.TryGetValue("E33LiquidDizzyBuff", out int d2) && d2 == 1,
            $"{id} pins TurnDuration=1 on buff + Dizzy before ActivateBuff (next turn only)");

        check(names.Contains(stem + "_C"), $"{id} references its custom buff class");
        check(FindClassImport(asset, stem + "_C") is not null
            && ImportPackagePath(asset, FindClassImport(asset, stem + "_C")!) == $"/Game/Gameplay/Buffs/StatsBuffs/{stem}",
            $"{id} buff class import points at /Game/Gameplay/Buffs/StatsBuffs/{stem}");
        check(FindClassImport(asset, "BP_BattleBuff_Dizzy_C") is not null
            && ImportPackagePath(asset, FindClassImport(asset, "BP_BattleBuff_Dizzy_C")!) == "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Dizzy",
            $"{id} Dizzy class import points at vanilla Dizzy package");
        bool hasBuffClass = false, hasDizzyClass = false;
        MayhemFixKit.Walk(code, e =>
        {
            if (e is not EX_ObjectConst oc) return;
            if (ImportName(asset, oc.Value) == stem + "_C") hasBuffClass = true;
            if (ImportName(asset, oc.Value) == "BP_BattleBuff_Dizzy_C") hasDizzyClass = true;
        });
        check(hasBuffClass && hasDizzyClass, $"{id} spawns custom buff + vanilla Dizzy");

        // Standalone parse / name shape / BuffFamily check with fresh mappings and parent siblings.
        VerifyLiquidBuffStandalone(modDir, tier, id, check);
    }

    private static void VerifyLiquidBuffStandalone(string modDir, int tier, string id, Action<bool, string> check)
    {
        var stem = $"BP_LU_LiquidCourage{tier}_Buff";
        var buffPath = PictosCreateKit.FindAsset(modDir, stem + ".uasset");
        check(buffPath is not null, $"{id} custom buff asset staged");
        if (buffPath is null) return;
        string? tmp = null;
        try
        {
            var root = GetLiquidBuffSharedRoot();
            var power = PictosCreateKit.FindAsset(root, "BP_BattleBuff_Power.uasset");
            var inst = PictosCreateKit.FindAsset(root, "BP_BattleBuffInstance.uasset");
            if (power is null || inst is null)
            {
                check(false, $"{stem} parent packages available for standalone parse");
                return;
            }
            tmp = Path.Combine(EditorPaths.RepoRoot, "work", "tmp", "batch06_standalone", $"liquid{tier}");
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            string Mirror(string src)
            {
                var idx = src.IndexOf("Sandfall", StringComparison.Ordinal);
                if (idx < 0) throw new InvalidDataException("asset outside Sandfall/: " + src);
                var dest = Path.Combine(tmp, src[idx..]);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                FileCopy.AssetPair(src, dest);
                return dest;
            }
            var cloneTemp = Mirror(buffPath);
            _ = Mirror(power);
            _ = Mirror(inst);
            // Fresh mappings + standalone root (donor parent beside clone), no shared cache.
            // Use a private fresh Usmap (reflection to LoadMappings) so the smoke process's
            // cached mappings stay intact for later kits.
            UAsset sa;
            var lm = typeof(DataTableEditor).GetMethod("LoadMappings",
                BindingFlags.NonPublic | BindingFlags.Static);
            var freshMap = lm?.Invoke(null, null) as Usmap;
            sa = freshMap is not null
                ? new UAsset(cloneTemp, EngineVersion.VER_UE5_4, freshMap)
                : PictosCreateKit.OpenAsset(cloneTemp);
            var cdo = sa.Exports.OfType<NormalExport>()
                .FirstOrDefault(e => e.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal));
            bool cdoOk = cdo is not null && cdo.Data.Count > 0;
            check(cdoOk, $"{stem} CDO parses standalone with parent schema");
            if (cdo is not null && cdo.Data.Count > 0)
            {
                double want = 1.0 + LiquidPct[$"LiquidCourage{tier}"];
                var dm = cdo.Data.OfType<DoublePropertyData>()
                    .FirstOrDefault(p => DataTableEditor.CleanName(p.Name) == "DamageMultiplier");
                check(dm is not null && Math.Abs(dm.Value - want) < 1e-5,
                    $"{stem} DamageMultiplier == {want:0.00}");
                var fam = cdo.Data.OfType<ObjectPropertyData>()
                    .FirstOrDefault(p => DataTableEditor.CleanName(p.Name) == "BuffFamily");
                bool selfFamily = fam is not null && fam.Value.IsExport()
                    && fam.Value.ToExport(sa) is ClassExport fc
                    && fc.ObjectName.ToString() == stem + "_C";
                check(selfFamily, $"{stem} BuffFamily points at its own class export (not vanilla Power)");
                if (fam is not null && fam.Value.IsImport())
                    check(!fam.Value.ToImport(sa).ObjectName.ToString().Contains("Power", StringComparison.Ordinal),
                        $"{stem} BuffFamily does not resolve to vanilla Power import");

                var typeProp = cdo.Data.FirstOrDefault(p => DataTableEditor.CleanName(p.Name) == "Type");
                bool hiddenType = (typeProp is EnumPropertyData ep
                        && ep.Value?.ToString() == "NewEnumerator5")
                    || (typeProp is BytePropertyData bp
                        && bp.EnumValue?.ToString() == "NewEnumerator5");
                check(hiddenType, $"{stem} Type is hidden BattleModifier (NewEnumerator5)");
                var iconProp = cdo.Data.OfType<ObjectPropertyData>()
                    .FirstOrDefault(p => DataTableEditor.CleanName(p.Name) == "Icon");
                check(iconProp is not null
                    && (iconProp.Value is null || iconProp.Value.IsNull() || iconProp.Value.Index == 0),
                    $"{stem} Icon is cleared (no Powerful icon)");
            }
            var snames = sa.GetNameMapIndexList().Select(n => n?.Value ?? "").ToList();
            check(!snames.Any(x => x.Contains("BP_BattleBuff_Powerful", StringComparison.Ordinal)
                || x.Contains("ExecuteUbergraph_BP_BattleBuff_Powerful", StringComparison.Ordinal)),
                $"{stem} has no stale Powerful_125 names");
            var sfn = sa.Exports.OfType<FunctionExport>()
                .FirstOrDefault(f => f.ObjectName.ToString() == "ExecuteUbergraph_" + stem);
            check(sfn is not null && sfn.ObjectName.Number == 0, $"{stem} ubergraph renamed and Number cleared");
            var sbody = sfn?.ScriptBytecode ?? Array.Empty<KismetExpression>();
            check(sbody.Length == 2 && sbody[0] is EX_Return && sbody[1] is EX_EndOfScript,
                $"{stem} presentation ubergraph neutralized to a silent no-op return");
            bool staleDonorImp = sa.Imports.Any(i =>
            {
                var v = i.ObjectName.Value?.ToString() ?? "";
                bool relevant = v.Contains("BP_BattleBuff_Powerful", StringComparison.Ordinal)
                    || v.Contains(stem, StringComparison.Ordinal)
                    || v.Contains("ExecuteUbergraph", StringComparison.Ordinal);
                return relevant && (i.ObjectName.Number != 0
                    || v.Contains("BP_BattleBuff_Powerful", StringComparison.Ordinal));
            });
            check(!staleDonorImp, $"{stem} imports have no stale FName Number/donor entries");
            check(sa.Exports.All(e => e.ObjectName.Number == 0
                && !e.ObjectName.Value.ToString().Contains("BP_BattleBuff_Powerful", StringComparison.Ordinal)),
                $"{stem} exports have no stale FName Number/donor entries");
            check(sa.FolderName.Value == $"/Game/Gameplay/Buffs/StatsBuffs/{stem}",
                $"{stem} package FolderName is /Game/Gameplay/Buffs/StatsBuffs/{stem}");
        }
        finally
        {
            if (tmp is not null) { try { Directory.Delete(tmp, true); } catch { } }
        }
    }

    private static bool CheckAnyTintCondition(UAsset asset, KismetExpression expr, string shardVarName)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        int orCount = 0;
        MayhemFixKit.Walk(new[] { expr }, e =>
        {
            if (e is not EX_CallMath cm) return;
            var fn = ImportName(asset, cm.StackNode);
            if (fn == "BooleanOR") orCount++;
            if (fn != "EqualEqual_NameName" || cm.Parameters.Length != 2) return;
            string? varName = null, shard = null;
            foreach (var p in cm.Parameters)
            {
                if (p is EX_LocalVariable lv) varName = PtrName(lv.Variable);
                if (p is EX_NameConst nc) shard = nc.Value.ToString();
            }
            if (varName == shardVarName && shard is not null) found.Add(shard);
        });
        return orCount >= 2 && found.SetEquals(TintShards);
    }

    private static bool EqualsNameNameGate(UAsset asset, KismetExpression expr, string varName, string shard)
    {
        bool ok = false;
        MayhemFixKit.Walk(new[] { expr }, e =>
        {
            if (ok || e is not EX_CallMath cm || ImportName(asset, cm.StackNode) != "EqualEqual_NameName"
                || cm.Parameters.Length != 2) return;
            string? v = null, s = null;
            foreach (var p in cm.Parameters)
            {
                if (p is EX_LocalVariable lv) v = PtrName(lv.Variable);
                if (p is EX_NameConst nc) s = nc.Value.ToString();
            }
            if (v == varName && s == shard) ok = true;
        });
        return ok;
    }

    private static string ImportPackagePath(UAsset asset, FPackageIndex? idx)
    {
        if (idx is null || !idx.IsImport()) return "";
        var imp = asset.Imports[Math.Abs(idx.Index) - 1];
        if (!imp.OuterIndex.IsImport()) return "";
        return asset.Imports[Math.Abs(imp.OuterIndex.Index) - 1].ObjectName.ToString();
    }

    private static FunctionExport? PictosSupportFn(UAsset asset, string prefix) =>
        asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString().StartsWith(prefix, StringComparison.Ordinal));

    private static void CheckJumps(UAsset asset, Action<bool, string> check, string label, bool checkEntryStubs)
    {
        var uber = PictosSupportFn(asset, "ExecuteUbergraph_");
        if (uber?.ScriptBytecode is null) { check(false, label + " ubergraph present"); return; }
        var starts = Starts(asset, uber.ScriptBytecode);
        var set = starts.ToHashSet();
        bool ok = true;
        foreach (var st in uber.ScriptBytecode)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_Jump j && !set.Contains(j.CodeOffset)) ok = false;
                if (e is EX_JumpIfNot jn && !set.Contains(jn.CodeOffset)) ok = false;
                if (e is EX_PushExecutionFlow pf && !set.Contains(pf.PushingAddress)) ok = false;
            });
        check(ok, label + " jump targets land on statements");
        if (checkEntryStubs)
        {
            bool entriesOk = true;
            int entryArgs = 0;
            foreach (var other in asset.Exports.OfType<FunctionExport>())
            {
                if (ReferenceEquals(other, uber) || other.ScriptBytecode is null) continue;
                foreach (var st in other.ScriptBytecode)
                    MayhemFixKit.Walk(new[] { st }, e =>
                    {
                        if (e is not EX_LocalFinalFunction lf || lf.Parameters is null) return;
                        foreach (var p in lf.Parameters)
                            if (p is EX_IntConst ic)
                            {
                                entryArgs++;
                                if (!set.Contains((uint)ic.Value)) entriesOk = false;
                            }
                    });
            }
            check(entriesOk && entryArgs > 0, label + " ExecuteUbergraph entry arguments land on statements");
        }
    }
}
