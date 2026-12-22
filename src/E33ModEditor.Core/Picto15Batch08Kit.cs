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
/// Batch 08 — Exhaust / AP / death / special status (1.5 update pictos).
/// </summary>
public static class Picto15Batch08Kit
{
    public const string BatchName = "Batch 08 — Exhaust / AP / death / special status";

    private const string BerserkPkg = "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Berserk";
    // Virtuose stance applies a same-effect 12-turn clone whose class is a
    // sibling of BP_BattleBuff_Berserk_C (both derive from
    // BP_BattleBuffInstance_C), so HasBuffOfClass(Berserk) alone misses it.
    private const string VirtuoseBerserkPkg = "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_VirtuoseBerserk";
    private const string ExhaustPkg = "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Exhaust";
    private const string BurnPkg = "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Burn";
    private const string StatsPkg = "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats";

    private static readonly string[] ApTags = { "AP", "StatusEffects" };

    public static readonly Pictos15Support.PictoSpec[] Specs =
    {
        new("Rampage", "Rampage",
            "While Berserked, killing an enemy fully refills AP. Each turn without a kill costs 3 AP, increasing by 1 each turn.",
            21, 4, new[] { "AP", "Buff", "StatusEffects" },
            "BP_LU_HealOnKill", "SweetKill", "DA_GearPictos_SecondChance"),

        new("FromTheAshes", "From The Ashes",
            "Once per battle, when you would die while Burning, revive with 1% of your Max Health per Burn stack (up to 100%).",
            33, 3, new[] { "Burn", "Death", "Revive", "Heal" },
            "BP_LU_ReviveOnce", "SecondChance", "DA_GearPictos_SecondChance"),

        new("RunningOnFumes", "Running On Fumes",
            "While Exhausted, Skills cost one-third less AP.",
            10, 3, new[] { "AP", "StatusEffects" },
            "BP_LU_APDiscount", "APDiscount", "DA_GearPictos_APDiscount"),

        new("FuellingRage", "Fuelling Rage",
            "Gain 1 AP for every hit received while Berserked.",
            10, 2, new[] { "AP", "Buff", "StatusEffects" },
            "BP_LU_PowerOfPain", "PowerOfPain", "DA_GearPictos_PowerOfPain"),

        new("ExhaustiveRebound1", "Exhaustive Rebound I",
            "When Exhaust ends, gain 1 AP.",
            3, 1, ApTags,
            "BP_LU_SosStatusEffect", "APDiscount", "DA_GearPictos_APDiscount"),
        new("ExhaustiveRebound2", "Exhaustive Rebound II",
            "When Exhaust ends, gain 2 AP.",
            5, 2, ApTags,
            "BP_LU_SosStatusEffect", "APDiscount", "DA_GearPictos_APDiscount"),
        new("ExhaustiveRebound3", "Exhaustive Rebound III",
            "When Exhaust ends, gain 3 AP.",
            8, 3, ApTags,
            "BP_LU_SosStatusEffect", "APDiscount", "DA_GearPictos_APDiscount"),
        new("ExhaustiveRebound4", "Exhaustive Rebound IV",
            "When Exhaust ends, gain 4 AP.",
            10, 4, ApTags,
            "BP_LU_SosStatusEffect", "APDiscount", "DA_GearPictos_APDiscount"),
        new("ExhaustiveRebound5", "Exhaustive Rebound V",
            "When Exhaust ends, gain 5 AP.",
            15, 5, ApTags,
            "BP_LU_SosStatusEffect", "APDiscount", "DA_GearPictos_APDiscount"),
    };

    public static IEnumerable<(string Id, string DisplayName)> CreatedPictos =>
        Specs.Select(s => (s.Id, s.DisplayName));

    public static readonly string[] Parked =
    {
        "ProxyPoxy — parked: no donor for a random debuff roll from a curated pool, nor a per-hit duration equal to the wearer's Blight stack count; requires new random-pool and blight-stack bytecode with no safe vanilla template.",
        "RecklessMomentum — parked: arbitrary turn-to-turn momentum counter, Rush/Slow status detection, lethal self-kill paths (momentum < 0 and AP+N > 21) have no donor and need a custom state machine and death path.",
    };

    public static int Apply(string modDir)
    {
        int n = 0;

        // Rampage: HealOnKill already binds the enemy-killed event and turn-start
        // hook; replace its handlers with a Berserk-gated full AP refill + grace
        // flag and a turn-start -3 AP drain.
        Pictos15Support.Create(modDir, Spec("Rampage"), patchBp: PatchRampage);
        n++;

        // From The Ashes: ReviveOnce keeps the once-per-battle buff removal and
        // Resurrect call; insert a Burn-count gate + per-stack HP scaling before
        // Resurrect using the established GetActiveBuffCounts(Burn) reader.
        Pictos15Support.Create(modDir, Spec("FromTheAshes"), patchBp: PatchFromTheAshes);
        n++;

        // Running On Fumes: clone APDiscount for the passive identity/proc
        // notification, keep its donor modifier inert (own row = 0), and apply
        // the Exhaust-gated 1/3 discount dynamically in BP_SkillState.GetSkillCost
        // (staged by Picto15Batch09Kit.ApplyLateHooks). That keeps both the
        // skill-menu display and AP spending in sync as Exhaust is gained/lost.
        Pictos15Support.Create(modDir, Spec("RunningOnFumes"),
            patchBp: PatchRunningOnFumes,
            replacements: new[] { ("APDiscount_APReduction", "RunningOnFumes_APReduction") });
        EnsureBalancingRow(modDir, "RunningOnFumes_APReduction", 0f, "APDiscount_APReduction");
        n++;

        // Fuelling Rage: PowerOfPain (Energising Pain) already grants +1 AP on
        // every raw hit received; add the full hit-reason / enemy-source /
        // Berserk gate and remove its parry-AP suppression side effect.
        Pictos15Support.Create(modDir, Spec("FuellingRage"), patchBp: PatchFuellingRage);
        EnsureBalancingRow(modDir, "FuellingRage_APGain", 1.0f);
        n++;

        // Exhaustive Rebound I-V: turn-start poll of Exhaust presence against the
        // previous turn's flag; when Exhaust has just ended, gain 1..5 AP.
        for (int tier = 1; tier <= 5; tier++)
            Pictos15Support.Create(modDir, Spec("ExhaustiveRebound" + tier), patchBp: a => PatchExhaustiveRebound(a, tier));
        n += 5;

        return n;
    }

    private static Pictos15Support.PictoSpec Spec(string id) =>
        Specs.First(s => s.Id == id);

    private static void EnsureBalancingRow(string modDir, string key, float value, string cloneFrom = "PowerOfPain_ApGainAmount")
    {
        var path = PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset")
            ?? throw new FileNotFoundException("DT_Balancing_Luminas.uasset");
        var ed = new DataTableEditor(path);
        if (!ed.HasRow(key)) ed.CloneRow(cloneFrom, key);
        ed.Apply(new JObject { [key] = new JObject { ["FloatValue"] = value } }.ToString());
        ed.Save(path);
    }

    // ── Rampage ────────────────────────────────────────────────────────────
    private static void PatchRampage(UAsset asset)
    {
        var uber = Pictos15Support.FindUbergraph(asset)
            ?? throw new InvalidDataException("Rampage donor has no ubergraph");
        var stmts = uber.ScriptBytecode!.ToList();
        int retIdx = stmts.FindIndex(s => s is EX_Return);
        if (retIdx < 0) throw new InvalidDataException("Rampage: no Return in ubergraph");
        uint oldRetOff = 0;
        for (int i = 0; i < retIdx; i++) oldRetOff += (uint)stmts[i].GetSize(asset);
        var oldStarts = Starts(asset, stmts);

        // Class bool grace flag (persistent across the turn).
        var graceVar = AddClassBool(asset, uber, "E33RampageGrace");
        var boolTpl = Tpl(uber, p => p is FBoolProperty && !IsParm(p));
        var objTpl = Tpl(uber, p => p is FObjectProperty && !IsParm(p));
        var buffComp = EnsureBuffCompLocal(asset, uber, objTpl);
        var hasBerserk = EnsureLocal(asset, uber, "E33HasBerserk", boolTpl);
        var hasVirtuoseBerserk = EnsureLocal(asset, uber, "E33HasVirtuoseBerserk", boolTpl);
        var hasAnyBerserk = EnsureLocal(asset, uber, "E33HasAnyBerserk", boolTpl);
        var match = EnsureLocal(asset, uber, "E33KillMatch", boolTpl);

        var statsKill = Local(asset, uber, "K2Node_Event_CharacterStats_1");
        var statsTurn = Local(asset, uber, "K2Node_Event_CharacterStats");
        var victim = Local(asset, uber, "K2Node_CustomEvent_CharStats");
        var statsClass = LuneSkillsKit.EnsureObjectImport(asset, StatsPkg,
            "AC_jRPG_CharacterBattleStats_C", "BlueprintGeneratedClass", "/Script/Engine");
        var bcPath = new FFieldPath(new[] { FName.FromString(asset, "BattleBuffComponent") }, statsClass);
        var bcPtr = new KismetPropertyPointer(bcPath);
        var berserkClass = LuneSkillsKit.EnsureObjectImport(asset, BerserkPkg,
            "BP_BattleBuff_Berserk_C", "BlueprintGeneratedClass", "/Script/Engine");
        var virtuoseBerserkClass = LuneSkillsKit.EnsureObjectImport(asset, VirtuoseBerserkPkg,
            "BP_BattleBuff_VirtuoseBerserk_C", "BlueprintGeneratedClass", "/Script/Engine");
        var enemyTargetVar = FindInstanceVar(asset, uber, "EnemyTarget")
            ?? throw new InvalidDataException("Rampage: EnemyTarget var missing");
        EX_InstanceVariable Var(string name, EX_InstanceVariable template) => new()
        {
            Variable = new KismetPropertyPointer(new FFieldPath(
                new[] { FName.FromString(asset, name) }, template.Variable.New!.ResolvedOwner)),
        };

        // Notify + reset clones from the donor.
        EX_Context notifyTpl = stmts.OfType<EX_Context>().First(c =>
            c.ContextExpression is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "NotifyLuminaPassiveEffectBuff");
        var resetTarget = new EX_LetObj
        {
            VariableExpression = (EX_InstanceVariable)MayhemFixKit.CloneKismet(enemyTargetVar),
            AssignmentExpression = new EX_NoObject(),
        };

        var eqObj = FindCallImport(asset, uber, "EqualEqual_ObjectObject");
        var boolOr = EnsureMathFn(asset, "BooleanOR");
        foreach (var nm in new[] { "StackCount", "Add_IntInt", "Conv_IntToDouble" })
            if (!asset.GetNameMapIndexList().Any(n => n?.Value == nm))
                asset.AddNameReference(FString.FromString(nm));
        var addInt = EnsureMathFn(asset, "Add_IntInt");
        var convIntToDouble = EnsureMathFn(asset, "Conv_IntToDouble");
        var buffInstClass = LuneSkillsKit.EnsureObjectImport(asset,
            "/Game/Gameplay/Buffs/BP_BattleBuffInstance", "BP_BattleBuffInstance_C",
            "BlueprintGeneratedClass", "/Script/Engine");
        KismetPropertyPointer StackPtr() => new(new FFieldPath(
            new[] { FName.FromString(asset, "StackCount") }, buffInstClass));
        EX_InstanceVariable StackVar() => new() { Variable = StackPtr() };
        EX_Context CloneNotify()
        {
            var n = (EX_Context)MayhemFixKit.CloneKismet(notifyTpl);
            return new EX_Context
            {
                ObjectExpression = n.ObjectExpression,
                RValuePointer = new KismetPropertyPointer(new FFieldPath()),
                ContextExpression = n.ContextExpression,
            };
        }
        var notifyKill = CloneNotify();
        var notifyTurn = CloneNotify();
        var resetStack = new EX_Let
        {
            Value = StackPtr(),
            Variable = StackVar(),
            Expression = new EX_IntConst { Value = 1 },
        };
        var bumpStack = new EX_Let
        {
            Value = StackPtr(),
            Variable = StackVar(),
            Expression = new EX_CallMath
            {
                StackNode = addInt,
                Parameters = new KismetExpression[] { StackVar(), new EX_IntConst { Value = 1 } },
            },
        };
        var drainExpr = new EX_CallMath
        {
            StackNode = convIntToDouble,
            Parameters = new KismetExpression[]
            {
                new EX_CallMath
                {
                    StackNode = addInt,
                    Parameters = new KismetExpression[] { StackVar(), new EX_IntConst { Value = 2 } },
                },
            },
        };
        EX_Context HasBuffCall(KismetPropertyPointer dest, FPackageIndex cls) => new()
        {
            ObjectExpression = new EX_LocalVariable { Variable = buffComp },
            RValuePointer = dest,
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "HasBuffOfClass"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = cls } },
            },
        };
        EX_LetBool HasAnyBerserkLet() => new()
        {
            VariableExpression = new EX_LocalVariable { Variable = hasAnyBerserk },
            AssignmentExpression = new EX_CallMath
            {
                StackNode = boolOr,
                Parameters = new KismetExpression[]
                {
                    new EX_LocalVariable { Variable = hasBerserk },
                    new EX_LocalVariable { Variable = hasVirtuoseBerserk },
                },
            },
        };
        var kill = new List<KismetExpression>
        {
            new EX_LetBool
            {
                VariableExpression = new EX_LocalVariable { Variable = match },
                AssignmentExpression = new EX_CallMath
                {
                    StackNode = eqObj,
                    Parameters = new KismetExpression[] { victim, new EX_InstanceVariable { Variable = enemyTargetVar.Variable } },
                },
            },
            new EX_JumpIfNot { BooleanExpression = new EX_LocalVariable { Variable = match }, CodeOffset = 0 },
            new EX_LetObj
            {
                VariableExpression = new EX_LocalVariable { Variable = buffComp },
                AssignmentExpression = new EX_Context
                {
                    ObjectExpression = statsKill,
                    RValuePointer = bcPtr,
                    ContextExpression = new EX_InstanceVariable { Variable = bcPtr },
                },
            },
            new EX_LetBool
            {
                VariableExpression = new EX_LocalVariable { Variable = hasBerserk },
                AssignmentExpression = HasBuffCall(hasBerserk, berserkClass),
            },
            new EX_LetBool
            {
                VariableExpression = new EX_LocalVariable { Variable = hasVirtuoseBerserk },
                AssignmentExpression = HasBuffCall(hasVirtuoseBerserk, virtuoseBerserkClass),
            },
            HasAnyBerserkLet(),
            new EX_JumpIfNot { BooleanExpression = new EX_LocalVariable { Variable = hasAnyBerserk }, CodeOffset = 0 },
            new EX_Context
            {
                ObjectExpression = statsKill,
                RValuePointer = new KismetPropertyPointer(new FFieldPath()),
                ContextExpression = new EX_LocalVirtualFunction
                {
                    VirtualFunctionName = FName.FromString(asset, "GainAP"),
                    Parameters = new KismetExpression[] { new EX_IntConst { Value = 99 }, new EX_ByteConst { Value = 9 } },
                },
            },
            new EX_LetBool
            {
                VariableExpression = (EX_InstanceVariable)MayhemFixKit.CloneKismet(graceVar),
                AssignmentExpression = new EX_True(),
            },
            resetStack,
            notifyKill,
            resetTarget,
            new EX_Jump { CodeOffset = 0 }, // -> shared Return, past the turn block
        };

        var graceRead = (EX_InstanceVariable)MayhemFixKit.CloneKismet(graceVar);
        var graceFalse = (EX_InstanceVariable)MayhemFixKit.CloneKismet(graceVar);
        var turn = new List<KismetExpression>
        {
            new EX_LetObj
            {
                VariableExpression = (EX_InstanceVariable)MayhemFixKit.CloneKismet(enemyTargetVar),
                AssignmentExpression = new EX_NoObject(),
            },
            new EX_JumpIfNot { BooleanExpression = graceRead, CodeOffset = 0 }, // -> afterClear
            new EX_LetBool { VariableExpression = graceFalse, AssignmentExpression = new EX_False() },
            new EX_Jump { CodeOffset = 0 },                                   // -> return
            new EX_LetObj
            {
                VariableExpression = new EX_LocalVariable { Variable = buffComp },
                AssignmentExpression = new EX_Context
                {
                    ObjectExpression = statsTurn,
                    RValuePointer = bcPtr,
                    ContextExpression = new EX_InstanceVariable { Variable = bcPtr },
                },
            },
            new EX_LetBool
            {
                VariableExpression = new EX_LocalVariable { Variable = hasBerserk },
                AssignmentExpression = HasBuffCall(hasBerserk, berserkClass),
            },
            new EX_LetBool
            {
                VariableExpression = new EX_LocalVariable { Variable = hasVirtuoseBerserk },
                AssignmentExpression = HasBuffCall(hasVirtuoseBerserk, virtuoseBerserkClass),
            },
            HasAnyBerserkLet(),
            new EX_JumpIfNot { BooleanExpression = new EX_LocalVariable { Variable = hasAnyBerserk }, CodeOffset = 0 }, // -> return
            new EX_Context
            {
                ObjectExpression = statsTurn,
                RValuePointer = new KismetPropertyPointer(new FFieldPath()),
                ContextExpression = new EX_LocalVirtualFunction
                {
                    VirtualFunctionName = FName.FromString(asset, "ReduceAP"),
                    Parameters = new KismetExpression[] { drainExpr, new EX_ByteConst { Value = 9 } },
                },
            },
            bumpStack,
            notifyTurn,
        };

        int killIdx = retIdx;
        int turnIdx = retIdx + kill.Count;
        stmts.InsertRange(retIdx, kill.Concat(turn).ToList());
        uber.ScriptBytecode = stmts.ToArray();
        var newStarts = Starts(asset, uber.ScriptBytecode!);
        uint killOff = newStarts[killIdx];
        uint turnOff = newStarts[turnIdx];
        uint newRetOff = newStarts[turnIdx + turn.Count];
        RemapTargets(asset, uber, oldStarts, newStarts, t => t == oldRetOff ? newRetOff : t);
        // Fix our internal jump targets.
        ((EX_JumpIfNot)kill[1]).CodeOffset = newRetOff;
        ((EX_JumpIfNot)kill[6]).CodeOffset = newRetOff;
        ((EX_Jump)kill[^1]).CodeOffset = newRetOff;
        ((EX_JumpIfNot)turn[1]).CodeOffset = newStarts[turnIdx + 4];
        ((EX_Jump)turn[3]).CodeOffset = newRetOff;
        ((EX_JumpIfNot)turn[8]).CodeOffset = newRetOff;
        MayhemFixKit.RecalcContextSkips(asset, uber);

        // Retarget the two event stubs into the new blocks.
        foreach (var stub in asset.Exports.OfType<FunctionExport>())
        {
            if (ReferenceEquals(stub, uber) || stub.ScriptBytecode is null) continue;
            string name = stub.ObjectName.ToString();
            int want = name == "EnemyKilledLumina" ? (int)killOff
                : name == "OnCharacterTurnStart" ? (int)turnOff : -1;
            if (want < 0) continue;
            int set = 0;
            MayhemFixKit.Walk(stub.ScriptBytecode, e =>
            {
                if (e is EX_IntConst ic && (ic.Value == 307 || ic.Value == 724)) { ic.Value = want; set++; }
            });
            if (set != 1) throw new InvalidDataException($"Rampage: retarget {name} set={set}");
        }
    }

    private static EX_InstanceVariable AddClassBool(UAsset asset, FunctionExport fn, string name)
    {
        var cls = asset.Exports.OfType<ClassExport>().FirstOrDefault()
            ?? throw new InvalidDataException("no ClassExport");
        var props = (cls.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        var tpl = (fn.LoadedProperties ?? Array.Empty<FProperty>()).OfType<FBoolProperty>().FirstOrDefault(p => !IsParm(p))
            ?? throw new InvalidDataException("no bool local template for class var " + name);
        var prop = (FBoolProperty)ShallowClone(tpl);
        prop.SerializedType = FName.FromString(asset, "BoolProperty");
        prop.Name = FName.FromString(asset, name);
        prop.PropertyFlags = EPropertyFlags.CPF_Edit | EPropertyFlags.CPF_BlueprintVisible | EPropertyFlags.CPF_DisableEditOnInstance;
        prop.RepIndex = 0;
        props.Add(prop);
        cls.LoadedProperties = props.ToArray();
        var owner = FPackageIndex.FromExport(asset.Exports.IndexOf(cls));
        return new EX_InstanceVariable
        {
            Variable = new KismetPropertyPointer(new FFieldPath(new[] { FName.FromString(asset, name) }, owner)),
        };
    }

    // ── From The Ashes ─────────────────────────────────────────────────────
    private static void PatchFromTheAshes(UAsset asset)
    {
        var uber = Pictos15Support.FindUbergraph(asset)
            ?? throw new InvalidDataException("FromTheAshes donor has no ubergraph");
        var stmts = uber.ScriptBytecode!.ToList();
        int getHpIdx = -1, resurrectIdx = -1, retIdx = -1;
        for (int i = 0; i < stmts.Count; i++)
        {
            if (stmts[i] is EX_Context c && c.ContextExpression is EX_LocalVirtualFunction vf)
            {
                if (vf.VirtualFunctionName.ToString() == "GetMaxHP" && getHpIdx < 0) getHpIdx = i;
                if (vf.VirtualFunctionName.ToString() == "Resurrect" && resurrectIdx < 0) resurrectIdx = i;
            }
            if (retIdx < 0 && stmts[i] is EX_Return) retIdx = i;
        }
        if (getHpIdx < 0 || resurrectIdx < 0 || retIdx < 0 || getHpIdx > resurrectIdx)
            throw new InvalidDataException($"FromTheAshes: donor shape changed (GetMaxHP={getHpIdx}, Resurrect={resurrectIdx}, Return={retIdx})");

        var boolTpl = Tpl(uber, p => p is FBoolProperty && !IsParm(p));
        var objTpl = Tpl(uber, p => p is FObjectProperty && !IsParm(p));
        var intTpl = Tpl(uber, p => p is FGenericProperty g
            && g.SerializedType?.ToString() == "IntProperty" && g.ElementSize == 4);
        if (boolTpl is null || objTpl is null || intTpl is null)
            throw new InvalidDataException("FromTheAshes: missing local property template");
        var buffComp = EnsureBuffCompLocal(asset, uber, objTpl);
        var burnStacks = EnsureLocal(asset, uber, "E33BurnStacks", intTpl);
        var burning = EnsureLocal(asset, uber, "E33Burning", boolTpl);
        var statsEvent = Local(asset, uber, "K2Node_Event_CharacterStats");
        var maxHpPtr = LocalPtr(asset, uber, "CallFunc_GetMaxHP_MaxHP");

        var statsClass = LuneSkillsKit.EnsureObjectImport(asset, StatsPkg,
            "AC_jRPG_CharacterBattleStats_C", "BlueprintGeneratedClass", "/Script/Engine");
        var bcPath = new FFieldPath(new[] { FName.FromString(asset, "BattleBuffComponent") }, statsClass);
        var bcPtr = new KismetPropertyPointer(bcPath);
        var buffRead = new EX_Context
        {
            ObjectExpression = statsEvent,
            RValuePointer = bcPtr,
            ContextExpression = new EX_InstanceVariable { Variable = bcPtr },
        };
        var burnClass = LuneSkillsKit.EnsureObjectImport(asset, BurnPkg,
            "BP_BattleBuff_Burn_C", "BlueprintGeneratedClass", "/Script/Engine");
        var countCall = new EX_Context
        {
            ObjectExpression = new EX_LocalVariable { Variable = buffComp },
            RValuePointer = burnStacks,
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetActiveBuffCounts"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = burnClass } },
            },
        };
        var countLet = new EX_Let
        {
            Value = burnStacks,
            Variable = new EX_LocalVariable { Variable = burnStacks },
            Expression = countCall,
        };
        var greater = EnsureMathFn(asset, "Greater_IntInt");
        var burningLet = new EX_LetBool
        {
            VariableExpression = new EX_LocalVariable { Variable = burning },
            AssignmentExpression = new EX_CallMath
            {
                StackNode = greater,
                Parameters = new KismetExpression[]
                {
                    new EX_LocalVariable { Variable = burnStacks },
                    new EX_IntConst { Value = 0 },
                },
            },
        };
        var skipRevive = new EX_JumpIfNot
        {
            BooleanExpression = new EX_LocalVariable { Variable = burning },
            CodeOffset = 0,
        };

        // HP = MaxHP * min(1, 0.01 * BurnStacks), written over the local read
        // by the donor's GetMaxHP statement and consumed by its Resurrect call.
        var convIntToDouble = EnsureMathFn(asset, "Conv_IntToDouble");
        var mulDouble = EnsureMathFn(asset, "Multiply_DoubleDouble");
        var fmin = EnsureMathFn(asset, "FMin");
        var pct = new EX_CallMath
        {
            StackNode = mulDouble,
            Parameters = new KismetExpression[]
            {
                new EX_CallMath
                {
                    StackNode = convIntToDouble,
                    Parameters = new KismetExpression[] { new EX_LocalVariable { Variable = burnStacks } },
                },
                new EX_DoubleConst { Value = 0.01 },
            },
        };
        var capped = new EX_CallMath
        {
            StackNode = fmin,
            Parameters = new KismetExpression[] { pct, new EX_DoubleConst { Value = 1.0 } },
        };
        var scaledHp = new EX_CallMath
        {
            StackNode = mulDouble,
            Parameters = new KismetExpression[]
            {
                capped,
                new EX_LocalVariable { Variable = maxHpPtr },
            },
        };
        var scaleLet = new EX_Let
        {
            Value = maxHpPtr,
            Variable = new EX_LocalVariable { Variable = maxHpPtr },
            Expression = scaledHp,
        };

        var block = new List<KismetExpression>
        {
            new EX_LetObj { VariableExpression = new EX_LocalVariable { Variable = buffComp }, AssignmentExpression = buffRead },
            countLet,
            burningLet,
            skipRevive,
            scaleLet,
        };
        InsertStatements(asset, uber, resurrectIdx, block);
        var newStarts = Starts(asset, uber.ScriptBytecode!);
        int newRetIdx = Array.FindLastIndex(uber.ScriptBytecode!, s => s is EX_Return);
        if (newRetIdx < 0) throw new InvalidDataException("FromTheAshes: Return lost");
        skipRevive.CodeOffset = newStarts[newRetIdx];
        MayhemFixKit.RecalcContextSkips(asset, uber);
    }

    // ── Running On Fumes ───────────────────────────────────────────────────
    /// <summary>
    /// Clones APDiscount for the passive identity, proc notification and
    /// OnSkillPreExecution binding. The discount itself is evaluated live in
    /// BP_SkillState.GetSkillCost (staged by Picto15Batch09Kit.ApplyLateHooks)
    /// so it follows Exhaust being applied/expired mid-battle and updates both
    /// the skill wheel's displayed cost and actual AP spending. The donor's
    /// per-SkillState modifier is left in place but its dedicated balancing
    /// row is 0, making it inert (own modifier key avoids merging with
    /// APDiscount's stack entry).
    ///
    /// The donor's Notify callback checks SkillType == 1 before showing the
    /// proc banner. Gate it on Exhaust too, but read the wearer through the
    /// SkillState passed to OnSkillPreExecution (SkillState.CharacterStats.
    /// BattleBuffComponent.HasBuffOfClass(Exhaust)) — the exact same live
    /// path that applies the GetSkillCost discount, rather than the passive's
    /// own TargetCharacterStats. That keeps the banner driven by the current
    /// Exhaust state instead of firing on every skill.
    /// </summary>
    private static void PatchRunningOnFumes(UAsset asset)
    {
        var uber = Pictos15Support.FindUbergraph(asset)
            ?? throw new InvalidDataException("RunningOnFumes donor has no ubergraph");
        var stmts = uber.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("RunningOnFumes donor has no bytecode");
        int renamed = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_StringConst sc && sc.Value == "APDiscount")
                {
                    sc.Value = "RunOnFumes";
                    renamed++;
                }
            });
        if (renamed != 1)
            throw new InvalidDataException($"RunningOnFumes: expected 1 modifier key, found {renamed}");

        int notifyGateIdx = -1;
        for (int i = 0; i < stmts.Count; i++)
            if (stmts[i] is EX_PopExecutionFlowIfNot pop
                && pop.BooleanExpression is EX_LocalVariable gateVar
                && FieldName(gateVar.Variable) == "CallFunc_EqualEqual_ByteByte_ReturnValue_1")
                notifyGateIdx = i;
        if (notifyGateIdx < 0)
            throw new InvalidDataException("RunningOnFumes: Notify skill-type gate missing");

        var boolTpl = Tpl(uber, p => p is FBoolProperty && !IsParm(p));
        if (boolTpl is null)
            throw new InvalidDataException("RunningOnFumes: missing bool local template");
        var hasExhaust = EnsureLocal(asset, uber, "E33HasExhaust", boolTpl);

        var skillStateClass = LuneSkillsKit.EnsureObjectImport(asset,
            "/Game/Gameplay/Battle/SkillStateSystem/BP_SkillState", "BP_SkillState_C",
            "BlueprintGeneratedClass", "/Script/Engine");
        var statsClass = LuneSkillsKit.EnsureObjectImport(asset, StatsPkg,
            "AC_jRPG_CharacterBattleStats_C", "BlueprintGeneratedClass", "/Script/Engine");
        var charStatsPtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "CharacterStats") }, skillStateClass));
        var bcPtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "BattleBuffComponent") }, statsClass));
        var charStatsRead = new EX_Context
        {
            ObjectExpression = new EX_LocalVariable
            {
                Variable = LocalPtr(asset, uber, "K2Node_CustomEvent_SkillState"),
            },
            RValuePointer = charStatsPtr,
            ContextExpression = new EX_InstanceVariable { Variable = charStatsPtr },
        };
        var buffRead = new EX_Context
        {
            ObjectExpression = charStatsRead,
            RValuePointer = bcPtr,
            ContextExpression = new EX_InstanceVariable { Variable = bcPtr },
        };
        var exhaustClass = LuneSkillsKit.EnsureObjectImport(asset, ExhaustPkg,
            "BP_BattleBuff_Exhaust_C", "BlueprintGeneratedClass", "/Script/Engine");
        var hasCall = new EX_Context
        {
            ObjectExpression = buffRead,
            RValuePointer = hasExhaust,
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "HasBuffOfClass"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = exhaustClass } },
            },
        };
        var gateBlock = new List<KismetExpression>
        {
            new EX_LetBool
            {
                VariableExpression = new EX_LocalVariable { Variable = hasExhaust },
                AssignmentExpression = hasCall,
            },
            new EX_PopExecutionFlowIfNot
            {
                BooleanExpression = new EX_LocalVariable { Variable = hasExhaust },
            },
        };
        InsertStatements(asset, uber, notifyGateIdx + 1, gateBlock);
        MayhemFixKit.RecalcContextSkips(asset, uber);
    }

    // ── Fuelling Rage ──────────────────────────────────────────────────────
    private static void PatchFuellingRage(UAsset asset)
    {
        // Rename the donor balancing key to our own row.
        var names = asset.GetNameMapIndexList();
        for (int i = 0; i < names.Count; i++)
        {
            var str = names[i]?.Value;
            if (str == "PowerOfPain_ApGainAmount")
                asset.SetNameReference(i, FString.FromString("FuellingRage_APGain"));
        }
        // Neutralize the donor's "No AP on Parry" branch (ChangeReason == 4).
        var apFn = Pictos15Support.FindFunction(asset, "ProcessAPChange")
            ?? throw new InvalidDataException("FuellingRage donor has no ProcessAPChange");
        int neutralized = 0;
        MayhemFixKit.Walk(apFn.ScriptBytecode!, e =>
        {
            if (e is EX_ByteConst b && b.Value == 4) { b.Value = 255; neutralized++; }
        });
        if (neutralized != 1)
            throw new InvalidDataException($"FuellingRage: expected 1 parry-reason byte, found {neutralized}");

        var fn = Pictos15Support.FindFunction(asset, "ProcessReceivedRawDamages")
            ?? throw new InvalidDataException("FuellingRage donor has no ProcessReceivedRawDamages");
        var stmts = fn.ScriptBytecode!.ToList();

        EX_JumpIfNot? gateJump = null;
        foreach (var st in stmts)
        {
            if (st is EX_JumpIfNot jn && jn.BooleanExpression is EX_LocalVariable lv
                && FieldName(lv.Variable) == "CallFunc_BooleanAND_ReturnValue")
            { gateJump = jn; break; }
        }
        if (gateJump is null)
            throw new InvalidDataException("FuellingRage: BooleanAND gate not found");

        // Template read of BattleDamages.DamageReason (raw reason byte).
        KismetExpression? reasonTpl = null;
        foreach (var st in stmts)
        {
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (reasonTpl is not null) return;
                if (e is EX_Context ctx && ctx.ContextExpression is EX_InstanceVariable iv
                    && FieldName(iv.Variable) == "DamageReason")
                    reasonTpl = MayhemFixKit.CloneKismet(ctx);
            });
            if (reasonTpl is not null) break;
        }
        if (reasonTpl is null)
            throw new InvalidDataException("FuellingRage: DamageReason read not found");

        var boolTpl = Tpl(fn, p => p is FBoolProperty && !IsParm(p));
        var objTpl = Tpl(fn, p => p is FObjectProperty && !IsParm(p));
        var buffComp = EnsureBuffCompLocal(asset, fn, objTpl);
        var hasBerserk = EnsureLocal(asset, fn, "E33HasBerserk", boolTpl);
        var hasVirtuoseBerserk = EnsureLocal(asset, fn, "E33HasVirtuoseBerserk", boolTpl);
        var hasAnyBerserk = EnsureLocal(asset, fn, "E33HasAnyBerserk", boolTpl);
        var sourceStats = EnsureLocal(asset, fn, "E33SourceStats", objTpl);
        var reasonOk = EnsureLocal(asset, fn, "E33ReasonOk", boolTpl);
        var enemySource = EnsureLocal(asset, fn, "E33EnemySource", boolTpl);
        var notSelf = EnsureLocal(asset, fn, "E33NotSelf", boolTpl);
        var allOk = EnsureLocal(asset, fn, "E33AllOk", boolTpl);
        var sourceTeam = EnsureByteLocal(asset, fn, "E33SourceTeam");

        var targetStats = Local(asset, fn, "CallFunc_GetTargetCharacter_NewParam");
        var isBuffTarget = Local(asset, fn, "CallFunc_IsBuffTarget_IsTarget");
        var bd = LocalPtr(asset, fn, "BattleDamages");
        var statsClass = LuneSkillsKit.EnsureObjectImport(asset, StatsPkg,
            "AC_jRPG_CharacterBattleStats_C", "BlueprintGeneratedClass", "/Script/Engine");
        var bcPath = new FFieldPath(new[] { FName.FromString(asset, "BattleBuffComponent") }, statsClass);
        var bcPtr = new KismetPropertyPointer(bcPath);
        var bcRead = new EX_Context
        {
            ObjectExpression = targetStats,
            RValuePointer = bcPtr,
            ContextExpression = new EX_InstanceVariable { Variable = bcPtr },
        };
        var berserkClass = LuneSkillsKit.EnsureObjectImport(asset, BerserkPkg,
            "BP_BattleBuff_Berserk_C", "BlueprintGeneratedClass", "/Script/Engine");
        var virtuoseBerserkClass = LuneSkillsKit.EnsureObjectImport(asset, VirtuoseBerserkPkg,
            "BP_BattleBuff_VirtuoseBerserk_C", "BlueprintGeneratedClass", "/Script/Engine");
        EX_Context HasBuffCall(KismetPropertyPointer dest, FPackageIndex cls) => new()
        {
            ObjectExpression = new EX_LocalVariable { Variable = buffComp },
            RValuePointer = dest,
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "HasBuffOfClass"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = cls } },
            },
        };
        var hasCall = HasBuffCall(hasBerserk, berserkClass);
        var hasVirtuoseCall = HasBuffCall(hasVirtuoseBerserk, virtuoseBerserkClass);

        var eqByte = EnsureMathFn(asset, "EqualEqual_ByteByte");
        var boolAnd = EnsureMathFn(asset, "BooleanAND");
        var boolOr = EnsureMathFn(asset, "BooleanOR");
        var notEqObj = EnsureMathFn(asset, "NotEqual_ObjectObject");

        EX_CallMath EqReason(byte n) => new()
        {
            StackNode = eqByte,
            Parameters = new KismetExpression[]
            {
                MayhemFixKit.CloneKismet(reasonTpl!),
                new EX_ByteConst { Value = n },
            },
        };
        var reasonExpr = new EX_CallMath
        {
            StackNode = boolOr,
            Parameters = new KismetExpression[]
            {
                new EX_CallMath { StackNode = boolOr, Parameters = new KismetExpression[] { EqReason(1), EqReason(3) } },
                new EX_CallMath { StackNode = boolOr, Parameters = new KismetExpression[] { EqReason(4), EqReason(5) } },
            },
        };

        var sourceCall = new EX_Context
        {
            ObjectExpression = new EX_LocalOutVariable { Variable = bd },
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetSourceCharacter"),
                Parameters = new KismetExpression[] { new EX_LocalVariable { Variable = sourceStats } },
            },
        };
        var teamCall = new EX_Context
        {
            ObjectExpression = new EX_LocalVariable { Variable = sourceStats },
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetTeam"),
                Parameters = new KismetExpression[] { new EX_LocalVariable { Variable = sourceTeam } },
            },
        };

        KismetExpression LVar(KismetPropertyPointer p) => new EX_LocalVariable { Variable = p };
        var allExpr = new EX_CallMath
        {
            StackNode = boolAnd,
            Parameters = new KismetExpression[]
            {
                new EX_CallMath
                {
                    StackNode = boolAnd,
                    Parameters = new KismetExpression[]
                    {
                        new EX_CallMath
                        {
                            StackNode = boolAnd,
                            Parameters = new KismetExpression[] { LVar(reasonOk), LVar(isBuffTarget.Variable) },
                        },
                        LVar(hasAnyBerserk),
                    },
                },
                new EX_CallMath
                {
                    StackNode = boolAnd,
                    Parameters = new KismetExpression[] { LVar(enemySource), LVar(notSelf) },
                },
            },
        };

        var inserted = new List<KismetExpression>
        {
            new EX_LetBool
            {
                VariableExpression = LVar(reasonOk),
                AssignmentExpression = reasonExpr,
            },
            new EX_LetObj { VariableExpression = LVar(buffComp), AssignmentExpression = bcRead },
            new EX_LetBool
            {
                VariableExpression = LVar(hasBerserk),
                AssignmentExpression = hasCall,
            },
            new EX_LetBool
            {
                VariableExpression = LVar(hasVirtuoseBerserk),
                AssignmentExpression = hasVirtuoseCall,
            },
            new EX_LetBool
            {
                VariableExpression = LVar(hasAnyBerserk),
                AssignmentExpression = new EX_CallMath
                {
                    StackNode = boolOr,
                    Parameters = new KismetExpression[] { LVar(hasBerserk), LVar(hasVirtuoseBerserk) },
                },
            },
            sourceCall,
            teamCall,
            new EX_LetBool
            {
                VariableExpression = LVar(enemySource),
                AssignmentExpression = new EX_CallMath
                {
                    StackNode = eqByte,
                    Parameters = new KismetExpression[] { LVar(sourceTeam), new EX_ByteConst { Value = 2 } },
                },
            },
            new EX_LetBool
            {
                VariableExpression = LVar(notSelf),
                AssignmentExpression = new EX_CallMath
                {
                    StackNode = notEqObj,
                    Parameters = new KismetExpression[] { LVar(sourceStats), MayhemFixKit.CloneKismet(targetStats) },
                },
            },
            new EX_LetBool { VariableExpression = LVar(allOk), AssignmentExpression = allExpr },
        };

        int jumpIdx = stmts.IndexOf(gateJump);
        gateJump.BooleanExpression = LVar(allOk);
        InsertStatements(asset, fn, jumpIdx, inserted);
    }

    // ── Exhaustive Rebound I–V ─────────────────────────────────────────────
    // Clone the SOS status-effect passive (a BP_BattleBuffInstance subclass) and
    // replace its OnHPChanged listener with the wearer's CharacterStats
    // OnBuffRemoved multicast delegate. When an Exhaust buff instance is removed,
    // every equipped copy receives the same broadcast, casts the removed buff to
    // BP_BattleBuff_Exhaust_C, and arms its own pending flag (never touching the
    // Exhaust buff). The actual GainAP + popup is deferred to the wearer's next
    // OnCharacterTurnStart: OnBuffRemoved fires while Exhaust is still in
    // BattleBuffComponent.ActiveBattleBuffs, so granting AP in the callback
    // would be cancelled by Exhaust's ProcessAPChange ("can't gain AP"). At next
    // turn start Exhaust is fully removed, so all five tiers can fire together.
    private const string ExhaustiveReboundCallback = "Apply Buff on Low HP";

    private static void PatchExhaustiveRebound(UAsset asset, int tier)
    {
        var uber = Pictos15Support.FindUbergraph(asset)
            ?? throw new InvalidDataException("ExhaustiveRebound donor has no ubergraph");
        var cb = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == ExhaustiveReboundCallback)
            ?? throw new InvalidDataException("ExhaustiveRebound: callback function missing");
        var oldStmts = uber.ScriptBytecode!.ToList();
        var oldProps = (uber.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        var objTpl = oldProps.OfType<FObjectProperty>()
            .FirstOrDefault(p => p.Name.ToString() == "CallFunc_SpawnObject_ReturnValue")
            ?? throw new InvalidDataException("ExhaustiveRebound: object local template missing");
        var boolTpl = oldProps.OfType<FBoolProperty>().FirstOrDefault(p => !IsParm(p))
            ?? throw new InvalidDataException("ExhaustiveRebound: bool local template missing");
        var statsClass = LuneSkillsKit.EnsureObjectImport(asset, StatsPkg,
            "AC_jRPG_CharacterBattleStats_C", "BlueprintGeneratedClass", "/Script/Engine");
        var exhaustClass = LuneSkillsKit.EnsureObjectImport(asset, ExhaustPkg,
            "BP_BattleBuff_Exhaust_C", "BlueprintGeneratedClass", "/Script/Engine");
        var depClass = LuneSkillsKit.EnsureObjectImport(asset, "/Game/Gameplay/BP_DependencyRefCounter",
            "BP_DependencyRefCounter_C", "BlueprintGeneratedClass", "/Script/Engine");
        if (!asset.GetNameMapIndexList().Any(n => n?.Value == "OnBuffRemoved"))
            asset.AddNameReference(FString.FromString("OnBuffRemoved"));

        FObjectProperty CloneObjectProp(FObjectProperty template, string name, FPackageIndex cls,
            EPropertyFlags flags)
        {
            var p = (FObjectProperty)ShallowClone(template);
            p.Name = FName.FromString(asset, name);
            p.ArrayDim = EArrayDim.TArray;
            p.ElementSize = 8;
            p.PropertyFlags = flags;
            p.RepIndex = 0;
            p.PropertyClass = cls;
            return p;
        }

        // Delegate signature changes from OnHPChanged(int, int) to
        // OnBuffRemoved(BP_BattleBuffInstance* BuffInstance): retype the
        // callback's surviving first parameter to an object reference and drop
        // the second parameter.
        var cbProps = (cb.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        int newHpIdx = cbProps.FindIndex(p => p.Name.ToString() == "NewHP");
        if (newHpIdx < 0)
            throw new InvalidDataException("ExhaustiveRebound: callback NewHP parameter missing");
        var oldParam = cbProps[newHpIdx];
        var objectParam = CloneObjectProp(objTpl, "NewHP", objTpl.PropertyClass, oldParam.PropertyFlags);
        objectParam.Flags = oldParam.Flags;
        objectParam.ArrayDim = oldParam.ArrayDim;
        objectParam.RepIndex = oldParam.RepIndex;
        objectParam.RepNotifyFunc = oldParam.RepNotifyFunc;
        objectParam.BlueprintReplicationCondition = oldParam.BlueprintReplicationCondition;
        cb.LoadedProperties = new FProperty[] { objectParam };

        // The callback's persistent-frame slot must match the new object type.
        int newHpSlot = oldProps.FindIndex(p => p.Name.ToString() == "K2Node_CustomEvent_NewHP");
        if (newHpSlot < 0)
            throw new InvalidDataException("ExhaustiveRebound: NewHP persistent slot missing");
        var oldSlot = oldProps[newHpSlot];
        var objectSlot = CloneObjectProp(objTpl, "K2Node_CustomEvent_NewHP", objTpl.PropertyClass,
            oldSlot.PropertyFlags);
        objectSlot.Flags = oldSlot.Flags;
        objectSlot.ArrayDim = oldSlot.ArrayDim;
        objectSlot.RepIndex = oldSlot.RepIndex;
        objectSlot.RepNotifyFunc = oldSlot.RepNotifyFunc;
        objectSlot.BlueprintReplicationCondition = oldSlot.BlueprintReplicationCondition;
        oldProps[newHpSlot] = objectSlot;

        // Additional locals for the dynamic cast to BP_BattleBuff_Exhaust_C.
        if (!oldProps.Any(p => p.Name.ToString() == "E33ExhaustBuff"))
            oldProps.Add(CloneObjectProp(objTpl, "E33ExhaustBuff", exhaustClass, EPropertyFlags.CPF_None));
        if (!oldProps.Any(p => p.Name.ToString() == "E33ExhaustCastOk"))
        {
            var p = (FBoolProperty)ShallowClone(boolTpl);
            p.Name = FName.FromString(asset, "E33ExhaustCastOk");
            p.PropertyFlags = EPropertyFlags.CPF_None;
            p.RepIndex = 0;
            oldProps.Add(p);
        }
        if (!oldProps.Any(p => p.Name.ToString() == "E33HasPendingRebound"))
        {
            var p = (FBoolProperty)ShallowClone(boolTpl);
            p.Name = FName.FromString(asset, "E33HasPendingRebound");
            p.PropertyFlags = EPropertyFlags.CPF_None;
            p.RepIndex = 0;
            oldProps.Add(p);
        }
        var statsSlot = oldProps.FirstOrDefault(p => p.Name.ToString() == "K2Node_Event_CharacterStats");
        if (statsSlot is not null) statsSlot.PropertyFlags = EPropertyFlags.CPF_InstancedReference;
        if (!oldProps.Any(p => p.Name.ToString() == "K2Node_Event_TurnStartDependencies"))
            oldProps.Add(CloneObjectProp(objTpl, "K2Node_Event_TurnStartDependencies", depClass,
                EPropertyFlags.CPF_ConstParm));
        uber.LoadedProperties = oldProps.ToArray();

        // Do not add a new class field (cooked BP class layout must stay
        // untouched). The donor's existing BuffTurnDuration IntProperty is
        // unused by this patch, so reuse it as the 0/1 pending-rebound flag and
        // reset its CDO default to 0.
        foreach (var exp in asset.Exports.OfType<NormalExport>())
        {
            if (!exp.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal)) continue;
            foreach (var p in exp.Data)
                if (p is IntPropertyData ip && ip.Name.ToString() == "BuffTurnDuration")
                    ip.Value = 0;
        }

        // Repurpose the donor's unused CustomEvent stub as the inherited
        // OnCharacterTurnStart override (matching BP_BattleBuffInstance's
        // signature) that consumes the pending flag on the wearer's next turn.
        if (!asset.GetNameMapIndexList().Any(n => n?.Value == "OnCharacterTurnStart"))
            asset.AddNameReference(FString.FromString("OnCharacterTurnStart"));
        var turnFn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "CustomEvent")
            ?? throw new InvalidDataException("ExhaustiveRebound: donor CustomEvent stub missing");
        var oldTurnProps = (turnFn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        var oldTurnStats = oldTurnProps.OfType<FObjectProperty>().FirstOrDefault()
            ?? throw new InvalidDataException("ExhaustiveRebound: CustomEvent CharacterStats missing");
        turnFn.ObjectName = FName.FromString(asset, "OnCharacterTurnStart");
        var turnFnExport = FPackageIndex.FromExport(asset.Exports.IndexOf(turnFn));
        foreach (var cls in asset.Exports.OfType<ClassExport>())
        {
            var entries = new List<KeyValuePair<FName, FPackageIndex>>();
            for (int i = 0; i < cls.FuncMap.Count; i++)
            {
                var kv = cls.FuncMap.GetItem(i);
                var key = kv.Key.ToString() == "CustomEvent"
                    ? new FName(asset, FString.FromString("OnCharacterTurnStart"), 0)
                    : kv.Key;
                entries.Add(new KeyValuePair<FName, FPackageIndex>(key, kv.Value));
            }
            cls.FuncMap.Clear();
            foreach (var kv in entries) cls.FuncMap.Add(kv.Key, kv.Value);
        }
        turnFn.FunctionFlags = EFunctionFlags.FUNC_Public | EFunctionFlags.FUNC_HasOutParms
            | EFunctionFlags.FUNC_BlueprintCallable | EFunctionFlags.FUNC_BlueprintEvent;
        var turnStats = CloneObjectProp(oldTurnStats, "CharacterStats", statsClass,
            EPropertyFlags.CPF_BlueprintVisible | EPropertyFlags.CPF_BlueprintReadOnly
            | EPropertyFlags.CPF_Parm | EPropertyFlags.CPF_InstancedReference);
        turnStats.Flags = oldTurnStats.Flags;
        var turnDeps = CloneObjectProp(oldTurnStats, "TurnStartDependencies", depClass,
            EPropertyFlags.CPF_ConstParm | EPropertyFlags.CPF_BlueprintVisible
            | EPropertyFlags.CPF_BlueprintReadOnly | EPropertyFlags.CPF_Parm
            | EPropertyFlags.CPF_OutParm | EPropertyFlags.CPF_ReferenceParm);
        turnDeps.Flags = oldTurnStats.Flags;
        turnFn.LoadedProperties = new FProperty[] { turnStats, turnDeps };

        var pendingVar = FindInstanceVar(asset, uber, "BuffTurnDuration")
            ?? throw new InvalidDataException("ExhaustiveRebound: BuffTurnDuration class var missing");
        var notEqualInt = EnsureMathFn(asset, "NotEqual_IntInt");

        var statsLocal = Local(asset, uber, "K2Node_Event_CharacterStats_1");
        var removedLocal = Local(asset, uber, "K2Node_CustomEvent_NewHP");
        var delegateLocal = LocalPtr(asset, uber, "K2Node_CreateDelegate_OutputDelegate");
        var castBuffLocal = LocalPtr(asset, uber, "E33ExhaustBuff");
        var castOkLocal = LocalPtr(asset, uber, "E33ExhaustCastOk");
        var isTargetLocal = LocalPtr(asset, uber, "CallFunc_IsBuffTarget_IsTarget");
        var pendingBoolLocal = LocalPtr(asset, uber, "E33HasPendingRebound");

        KismetPropertyPointer OnRemovedPtr()
        {
            var p = new KismetPropertyPointer(new FFieldPath(
                new[] { FName.FromString(asset, "OnBuffRemoved") }, statsClass));
            return p;
        }
        EX_Context OnRemovedRead() => new()
        {
            ObjectExpression = Local(asset, uber, "K2Node_Event_CharacterStats_1"),
            RValuePointer = OnRemovedPtr(),
            ContextExpression = new EX_InstanceVariable { Variable = OnRemovedPtr() },
        };
        KismetPropertyPointer EmptyPtr() => new(new FFieldPath());
        EX_InstanceVariable PendingVar() => (EX_InstanceVariable)MayhemFixKit.CloneKismet(pendingVar);
        EX_Let SetPending(int value) => new()
        {
            Value = new KismetPropertyPointer(new FFieldPath(
                pendingVar.Variable.New!.Path.Select(f => f.Transfer(asset)).ToArray(),
                pendingVar.Variable.New.ResolvedOwner)),
            Variable = PendingVar(),
            Expression = new EX_IntConst { Value = value },
        };

        var bind = new EX_BindDelegate
        {
            FunctionName = FName.FromString(asset, ExhaustiveReboundCallback),
            Delegate = new EX_LocalVariable { Variable = new KismetPropertyPointer(delegateLocal.New) },
            ObjectTerm = new EX_Self(),
        };
        var removeOldBinding = new EX_RemoveMulticastDelegate
        {
            Delegate = OnRemovedRead(),
            DelegateToAdd = new EX_LocalVariable { Variable = new KismetPropertyPointer(delegateLocal.New) },
        };
        var addBinding = new EX_AddMulticastDelegate
        {
            Delegate = OnRemovedRead(),
            DelegateToAdd = new EX_LocalVariable { Variable = new KismetPropertyPointer(delegateLocal.New) },
        };
        var clearPendingOnActivate = SetPending(0);
        var skipCallback = new EX_Jump { CodeOffset = 0 };

        var castLet = new EX_Let
        {
            Value = EmptyPtr(),
            Variable = new EX_LocalVariable { Variable = new KismetPropertyPointer(castBuffLocal.New) },
            Expression = new EX_DynamicCast { ClassPtr = exhaustClass, Target = removedLocal },
        };
        var castOkLet = new EX_Let
        {
            Value = EmptyPtr(),
            Variable = new EX_LocalVariable { Variable = new KismetPropertyPointer(castOkLocal.New) },
            Expression = new EX_PrimitiveCast
            {
                ConversionType = (ECastToken)1,
                Target = new EX_LocalVariable { Variable = new KismetPropertyPointer(castBuffLocal.New) },
            },
        };
        var skipNotExhaust = new EX_JumpIfNot
        {
            BooleanExpression = new EX_LocalVariable { Variable = new KismetPropertyPointer(castOkLocal.New) },
            CodeOffset = 0,
        };
        var armPending = SetPending(1);
        var skipTurnStart = new EX_Jump { CodeOffset = 0 };

        var applyIsTarget = new EX_LocalVirtualFunction
        {
            VirtualFunctionName = FName.FromString(asset, "IsBuffTarget"),
            Parameters = new KismetExpression[]
            {
                Local(asset, uber, "K2Node_Event_CharacterStats"),
                new EX_LocalVariable { Variable = new KismetPropertyPointer(isTargetLocal.New) },
            },
        };
        var skipNotTarget = new EX_JumpIfNot
        {
            BooleanExpression = new EX_LocalVariable { Variable = new KismetPropertyPointer(isTargetLocal.New) },
            CodeOffset = 0,
        };
        var pendingBoolLet = new EX_LetBool
        {
            VariableExpression = new EX_LocalVariable { Variable = new KismetPropertyPointer(pendingBoolLocal.New) },
            AssignmentExpression = new EX_CallMath
            {
                StackNode = notEqualInt,
                Parameters = new KismetExpression[] { PendingVar(), new EX_IntConst { Value = 0 } },
            },
        };
        var skipNotPending = new EX_JumpIfNot
        {
            BooleanExpression = new EX_LocalVariable { Variable = new KismetPropertyPointer(pendingBoolLocal.New) },
            CodeOffset = 0,
        };
        var clearPending = SetPending(0);
        var gainStmt = new EX_Context
        {
            ObjectExpression = Local(asset, uber, "K2Node_Event_CharacterStats"),
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GainAP"),
                Parameters = new KismetExpression[]
                {
                    new EX_IntConst { Value = tier },
                    new EX_ByteConst { Value = 9 },
                },
            },
        };
        var notifyTpl = oldStmts.OfType<EX_Context>().FirstOrDefault(c =>
            c.ContextExpression is EX_LocalVirtualFunction vf
            && vf.VirtualFunctionName.ToString() == "NotifyLuminaPassiveEffectBuff")
            ?? throw new InvalidDataException("ExhaustiveRebound: donor notification missing");
        EX_Context CloneNotify()
        {
            var n = (EX_Context)MayhemFixKit.CloneKismet(notifyTpl);
            return new EX_Context
            {
                ObjectExpression = n.ObjectExpression,
                RValuePointer = new KismetPropertyPointer(new FFieldPath()),
                ContextExpression = n.ContextExpression,
            };
        }
        var notifyStmt = CloneNotify();

        var oldEntry = oldStmts[0] as EX_ComputedJump
            ?? throw new InvalidDataException("ExhaustiveRebound: donor ubergraph entry missing");
        var stmts = new List<KismetExpression>
        {
            (KismetExpression)MayhemFixKit.CloneKismet(oldEntry),
            bind, removeOldBinding, addBinding, clearPendingOnActivate, skipCallback,
            castLet, castOkLet, skipNotExhaust, armPending, skipTurnStart,
            applyIsTarget, skipNotTarget, pendingBoolLet, skipNotPending, clearPending, gainStmt, notifyStmt,
            new EX_Return { ReturnExpression = new EX_Nothing() },
            new EX_EndOfScript(),
        };
        var starts = Starts(asset, stmts);
        uint bindOff = starts[1];
        uint callbackOff = starts[6];
        uint turnStartOff = starts[11];
        uint retOff = starts[18];
        skipCallback.CodeOffset = retOff;
        skipTurnStart.CodeOffset = retOff;
        skipNotExhaust.CodeOffset = retOff;
        skipNotTarget.CodeOffset = retOff;
        skipNotPending.CodeOffset = retOff;
        uber.ScriptBytecode = stmts.ToArray();
        MayhemFixKit.RecalcContextSkips(asset, uber);
        PartyFiveKit.VerifyJumps(asset, uber);

        // Retarget the ActivateBuff event stub (binds OnBuffRemoved), the
        // callback stub (OnBuffRemoved listener), and the renamed
        // OnCharacterTurnStart stub (deferred AP grant on the wearer's next turn).
        int uberExportIndex = asset.Exports.IndexOf(uber);
        foreach (var stub in asset.Exports.OfType<FunctionExport>())
        {
            if (ReferenceEquals(stub, uber) || stub.ScriptBytecode is null) continue;
            string name = stub.ObjectName.ToString();
            if (name == ExhaustiveReboundCallback)
            {
                var old = stub.ScriptBytecode.ToList();
                var copy = old.OfType<EX_LetValueOnPersistentFrame>().FirstOrDefault()
                    ?? throw new InvalidDataException("ExhaustiveRebound: callback parameter copy missing");
                var jump = old.OfType<EX_LocalFinalFunction>().FirstOrDefault(lf =>
                    lf.StackNode is not null && !lf.StackNode.IsImport()
                    && Math.Abs(lf.StackNode.Index) - 1 == uberExportIndex)
                    ?? throw new InvalidDataException("ExhaustiveRebound: callback ubergraph jump missing");
                if (jump.Parameters is not { Length: 1 } || jump.Parameters[0] is not EX_IntConst jic)
                    throw new InvalidDataException("ExhaustiveRebound: callback jump unexpected shape");
                jic.Value = (int)callbackOff;
                stub.ScriptBytecode = new KismetExpression[]
                {
                    copy, jump,
                    new EX_Return { ReturnExpression = new EX_Nothing() },
                    new EX_EndOfScript(),
                };
                MayhemFixKit.RecalcContextSkips(asset, stub);
                PartyFiveKit.VerifyJumps(asset, stub);
            }
            else if (name == "ActivateBuff")
            {
                int set = 0;
                MayhemFixKit.Walk(stub.ScriptBytecode, e =>
                {
                    if (e is EX_IntConst ic && ic.Value > 0) { ic.Value = (int)bindOff; set++; }
                });
                if (set != 1)
                    throw new InvalidDataException($"ExhaustiveRebound: retarget {name} set={set}");
                MayhemFixKit.RecalcContextSkips(asset, stub);
                PartyFiveKit.VerifyJumps(asset, stub);
            }
            else if (name == "OnCharacterTurnStart")
            {
                var copyChar = new EX_LetValueOnPersistentFrame
                {
                    DestinationProperty = LocalPtr(asset, uber, "K2Node_Event_CharacterStats"),
                    AssignmentExpression = new EX_LocalVariable
                    {
                        Variable = LocalPtr(asset, turnFn, "CharacterStats"),
                    },
                };
                var copyDeps = new EX_LetValueOnPersistentFrame
                {
                    DestinationProperty = LocalPtr(asset, uber, "K2Node_Event_TurnStartDependencies"),
                    AssignmentExpression = new EX_LocalOutVariable
                    {
                        Variable = LocalPtr(asset, turnFn, "TurnStartDependencies"),
                    },
                };
                var jump = new EX_LocalFinalFunction
                {
                    StackNode = FPackageIndex.FromExport(uberExportIndex),
                    Parameters = new KismetExpression[] { new EX_IntConst { Value = (int)turnStartOff } },
                };
                stub.ScriptBytecode = new KismetExpression[]
                {
                    copyChar, copyDeps, jump,
                    new EX_Return { ReturnExpression = new EX_Nothing() },
                    new EX_EndOfScript(),
                };
                MayhemFixKit.RecalcContextSkips(asset, stub);
                PartyFiveKit.VerifyJumps(asset, stub);
            }
        }
    }

    public static void Verify(string modDir, Action<bool, string> check)
    {
        var pePath = PictosCreateKit.FindAsset(modDir, "DT_PassiveEffects.uasset");
        check(pePath is not null, "batch08: DT_PassiveEffects staged");
        if (pePath is null) return;
        var pe = Newtonsoft.Json.Linq.JObject.Parse(new DataTableEditor(pePath).Dump());
        var bal = Newtonsoft.Json.Linq.JObject.Parse(new DataTableEditor(
            PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset")!).Dump());

        foreach (var spec in Specs)
        {
            check(pe[spec.Id] is JObject, $"batch08: row {spec.Id} present");
            check((int?)pe[spec.Id]?["LuminaCost"] == spec.LuminaCost, $"batch08: {spec.Id} lumina {spec.LuminaCost}");
            var bp = PictosCreateKit.FindAsset(modDir, "BP_LU_" + spec.Id + ".uasset");
            check(bp is not null, $"batch08: BP {spec.Id} staged");
            var da = PictosCreateKit.FindAsset(modDir, "DA_GearPictos_" + spec.Id + ".uasset");
            check(da is not null, $"batch08: DA {spec.Id} staged");
            if (bp is null) continue;
            // name map is in the asset; just verify class identity through OpenAsset
            var asset = PictosCreateKit.OpenAsset(bp);
            var names = asset.GetNameMapIndexList().Select(n => n?.Value ?? "").ToHashSet();
            check(names.Contains("BP_LU_" + spec.Id + "_C"), $"batch08: {spec.Id} defines own class");
        }

        string ImportNameOf(UAsset a, FPackageIndex p) =>
            p.IsImport() && Math.Abs(p.Index) - 1 < a.Imports.Count
                ? a.Imports[Math.Abs(p.Index) - 1].ObjectName.ToString() : "";
        int StubEntry(UAsset a, string fnName)
        {
            var stub = a.Exports.OfType<FunctionExport>().FirstOrDefault(f => f.ObjectName.ToString() == fnName)
                ?? throw new InvalidDataException("missing stub " + fnName);
            int? val = null;
            MayhemFixKit.Walk(stub.ScriptBytecode ?? Array.Empty<KismetExpression>(), e =>
            {
                if (e is EX_IntConst ic) val = ic.Value;
            });
            return val ?? throw new InvalidDataException("stub has no entry offset " + fnName);
        }
        bool HasClassRef(UAsset a, IEnumerable<KismetExpression> exprs, string cls)
        {
            bool hit = false;
            MayhemFixKit.Walk(exprs, e =>
            {
                if (e is EX_ObjectConst oc && oc.Value.IsImport() && ImportNameOf(a, oc.Value) == cls) hit = true;
            });
            return hit;
        }
        IEnumerable<string> LocalRefs(IEnumerable<KismetExpression> exprs)
        {
            var refs = new List<string>();
            MayhemFixKit.Walk(exprs, e =>
            {
                if (e is EX_LocalVariable lv) refs.Add(FieldName(lv.Variable));
            });
            return refs;
        }
        bool HasJumpTo(UAsset a, FunctionExport fn, uint target)
        {
            bool hit = false;
            uint p = 0;
            foreach (var st in fn.ScriptBytecode!)
                st.Visit(a, ref p, (e, _) =>
                {
                    switch (e)
                    {
                        case EX_Jump j when j.CodeOffset == target: hit = true; break;
                        case EX_JumpIfNot jn when jn.CodeOffset == target: hit = true; break;
                        case EX_PushExecutionFlow pf when pf.PushingAddress == target: hit = true; break;
                    }
                });
            return hit;
        }

        // Rampage checks
        var rampBp = PictosCreateKit.FindAsset(modDir, "BP_LU_Rampage.uasset");
        if (rampBp is not null)
        {
            var asset = PictosCreateKit.OpenAsset(rampBp);
            var names = asset.GetNameMapIndexList().Select(n => n?.Value ?? "").ToHashSet();
            check(names.Contains("BP_BattleBuff_Berserk_C") && names.Contains("BP_BattleBuff_VirtuoseBerserk_C"),
                "batch08: Rampage references Berserk + Virtuose Berserk");
            var cls = asset.Exports.OfType<ClassExport>().First();
            check((cls.LoadedProperties ?? Array.Empty<FProperty>())
                .OfType<FBoolProperty>().Any(p => p.Name.ToString() == "E33RampageGrace"),
                "batch08: Rampage class bool E33RampageGrace added");
            var uber = Pictos15Support.FindUbergraph(asset);
            bool gain = false, grace = false, virtBerserkCall = false, berserkOr = false;
            bool reduceScaled = false;
            bool IsStackCountRef(KismetExpression e) =>
                e is EX_InstanceVariable iv && FieldName(iv.Variable) == "StackCount";
            bool IsScaledReduce(EX_LocalVirtualFunction vf)
            {
                if (vf.VirtualFunctionName.ToString() != "ReduceAP") return false;
                return vf.Parameters.Length == 2
                    && vf.Parameters[1] is EX_ByteConst rc && rc.Value == 9
                    && vf.Parameters[0] is EX_CallMath conv && conv.StackNode.IsImport()
                    && ImportNameOf(asset, conv.StackNode) == "Conv_IntToDouble"
                    && conv.Parameters.Length == 1
                    && conv.Parameters[0] is EX_CallMath add && add.StackNode.IsImport()
                    && ImportNameOf(asset, add.StackNode) == "Add_IntInt"
                    && add.Parameters.Length == 2
                    && IsStackCountRef(add.Parameters[0])
                    && add.Parameters[1] is EX_IntConst av && av.Value == 2;
            }
            MayhemFixKit.Walk(uber?.ScriptBytecode ?? Array.Empty<KismetExpression>(), e =>
            {
                if (e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "GainAP"
                    && vf.Parameters.Length > 0 && vf.Parameters[0] is EX_IntConst ic && ic.Value == 99) gain = true;
                if (e is EX_LocalVirtualFunction vf2 && IsScaledReduce(vf2)) reduceScaled = true;
                if (e is EX_InstanceVariable iv && FieldName(iv.Variable) == "E33RampageGrace") grace = true;
                if (e is EX_LocalVirtualFunction vf3 && vf3.VirtualFunctionName.ToString() == "HasBuffOfClass"
                    && vf3.Parameters is { Length: 1 } && vf3.Parameters[0] is EX_ObjectConst oc
                    && oc.Value.IsImport() && ImportNameOf(asset, oc.Value) == "BP_BattleBuff_VirtuoseBerserk_C")
                    virtBerserkCall = true;
                if (e is EX_CallMath cm && cm.StackNode.IsImport()
                    && ImportNameOf(asset, cm.StackNode) == "BooleanOR"
                    && cm.Parameters.Any(p => p is EX_LocalVariable lv && FieldName(lv.Variable) == "E33HasBerserk")
                    && cm.Parameters.Any(p => p is EX_LocalVariable lv2 && FieldName(lv2.Variable) == "E33HasVirtuoseBerserk"))
                    berserkOr = true;
            });
            check(gain && reduceScaled && grace,
                "batch08: Rampage refill + scaling AP drain (3 + n via StackCount) + grace flag present");
            check(virtBerserkCall && berserkOr, "batch08: Rampage recognizes Berserk or Virtuose Berserk");
            if (uber?.ScriptBytecode is not null)
            {
                PartyFiveKit.VerifyJumps(asset, uber);
                var starts = Starts(asset, uber.ScriptBytecode);
                int killOff = StubEntry(asset, "EnemyKilledLumina");
                int turnOff = StubEntry(asset, "OnCharacterTurnStart");
                int killIdx = starts.IndexOf((uint)killOff);
                int turnIdx = starts.IndexOf((uint)turnOff);
                check(killIdx >= 0 && turnIdx > killIdx, "batch08: Rampage kill block precedes turn block");
                check(killIdx >= 0 && turnIdx >= 0, "batch08: Rampage event stubs land on statement starts");
                var beforeTurn = turnIdx > 0 ? uber.ScriptBytecode[turnIdx - 1] : null;
                check(beforeTurn is EX_Jump kj && kj.CodeOffset > (uint)turnOff,
                    "batch08: Rampage kill block unconditionally jumps past turn block to shared Return");

                int retIdx = -1;
                for (int i = turnIdx; i < uber.ScriptBytecode.Length; i++)
                    if (uber.ScriptBytecode[i] is EX_Return) { retIdx = i; break; }
                bool killReset = false, killNotify = false, turnBump = false;
                int turnReduceIdx = -1, turnNotifyIdx = -1;
                for (int i = killIdx; i < turnIdx; i++)
                {
                    if (uber.ScriptBytecode[i] is EX_Let lr && lr.Variable is EX_InstanceVariable lrv
                        && FieldName(lrv.Variable) == "StackCount"
                        && lr.Expression is EX_IntConst lrc && lrc.Value == 1)
                        killReset = true;
                    MayhemFixKit.Walk(new[] { uber.ScriptBytecode[i] }, e =>
                    {
                        if (e is EX_LocalVirtualFunction nv
                            && nv.VirtualFunctionName.ToString() == "NotifyLuminaPassiveEffectBuff")
                            killNotify = true;
                    });
                }
                for (int i = turnIdx; i < retIdx; i++)
                {
                    if (uber.ScriptBytecode[i] is EX_Let lb && lb.Variable is EX_InstanceVariable lbv
                        && FieldName(lbv.Variable) == "StackCount"
                        && lb.Expression is EX_CallMath ac && ac.StackNode.IsImport()
                        && ImportNameOf(asset, ac.StackNode) == "Add_IntInt"
                        && ac.Parameters.Length == 2 && IsStackCountRef(ac.Parameters[0])
                        && ac.Parameters[1] is EX_IntConst buc && buc.Value == 1)
                        turnBump = true;
                    MayhemFixKit.Walk(new[] { uber.ScriptBytecode[i] }, e =>
                    {
                        if (e is EX_LocalVirtualFunction rvf && IsScaledReduce(rvf)) turnReduceIdx = i;
                        if (e is EX_LocalVirtualFunction nv
                            && nv.VirtualFunctionName.ToString() == "NotifyLuminaPassiveEffectBuff")
                            turnNotifyIdx = i;
                    });
                }
                check(killReset, "batch08: Rampage kill resets StackCount turn counter to 1");
                check(turnBump, "batch08: Rampage AP-drain turn increments StackCount toward next penalty");
                check(killNotify, "batch08: Rampage kill block shows passive proc card");
                check(turnReduceIdx >= 0 && turnNotifyIdx > turnReduceIdx,
                    "batch08: Rampage AP-drain turn shows passive proc card after ReduceAP");
            }
        }

        // From The Ashes checks
        var ashesBp = PictosCreateKit.FindAsset(modDir, "BP_LU_FromTheAshes.uasset");
        if (ashesBp is not null)
        {
            var asset = PictosCreateKit.OpenAsset(ashesBp);
            var uber = Pictos15Support.FindUbergraph(asset)!;
            PartyFiveKit.VerifyJumps(asset, uber);
            var stmts = uber.ScriptBytecode!;
            var starts = Starts(asset, stmts);
            check(starts.Contains((uint)StubEntry(asset, "OnCharacterKilled")),
                "batch08: FromTheAshes OnCharacterKilled stub lands on statement start");
            bool hasCounts = false;
            int resurrectOff = -1;
            foreach (var st in stmts)
            {
                MayhemFixKit.Walk(new[] { st }, e =>
                {
                    if (e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "GetActiveBuffCounts"
                        && vf.Parameters.Length > 0 && vf.Parameters[0] is EX_ObjectConst oc
                        && oc.Value.IsImport() && ImportNameOf(asset, oc.Value) == "BP_BattleBuff_Burn_C")
                        hasCounts = true;
                    if (e is EX_LocalVirtualFunction vf2 && vf2.VirtualFunctionName.ToString() == "Resurrect") hasCounts = hasCounts;
                });
            }
            var resStmt = stmts.FirstOrDefault(st => { bool hit = false; MayhemFixKit.Walk(new[] { st }, e => { if (e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "Resurrect") hit = true; }); return hit; });
            resurrectOff = resStmt is null ? -1 : (int)starts[Array.IndexOf(stmts, resStmt)];
            check(hasCounts, "batch08: FromTheAshes reads GetActiveBuffCounts(BP_BattleBuff_Burn_C)");
            bool clamp = false;
            MayhemFixKit.Walk(stmts, e =>
            {
                if (e is EX_CallMath cm && cm.StackNode.IsImport() && ImportNameOf(asset, cm.StackNode) == "FMin")
                {
                    bool pct = false, one = false;
                    MayhemFixKit.Walk(cm.Parameters, x =>
                    {
                        if (x is EX_DoubleConst dc && Math.Abs(dc.Value - 0.01) < 1e-9) pct = true;
                        if (x is EX_DoubleConst dc2 && Math.Abs(dc2.Value - 1.0) < 1e-9) one = true;
                    });
                    if (pct && one) clamp = true;
                }
            });
            check(clamp, "batch08: FromTheAshes HP scaling uses min(1, 0.01 * BurnStacks)");
            bool resurrectMaxHp = false;
            if (resStmt is not null)
                MayhemFixKit.Walk(new[] { resStmt }, e =>
                {
                    if (e is EX_LocalVariable lv && FieldName(lv.Variable) == "CallFunc_GetMaxHP_MaxHP") resurrectMaxHp = true;
                });
            check(resurrectMaxHp, "batch08: FromTheAshes Resurrect consumes scaled MaxHP local");
            var burningJump = stmts.OfType<EX_JumpIfNot>().FirstOrDefault(jn => jn.BooleanExpression is EX_LocalVariable lv && FieldName(lv.Variable) == "E33Burning");
            check(burningJump is not null && resurrectOff >= 0 && burningJump.CodeOffset > (uint)resurrectOff,
                "batch08: FromTheAshes skips Resurrect when BurnStacks == 0");
            bool markRemoval = false;
            MayhemFixKit.Walk(stmts, e => { if (e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "MarkBuffForRemoval") markRemoval = true; });
            check(markRemoval, "batch08: FromTheAshes preserves donor once-per-battle MarkBuffForRemoval");
        }

        // Running On Fumes checks: passive asset is just the APDiscount clone
        // (proc notification + inert zero modifier); the actual Exhaust-gated
        // discount lives in BP_SkillState.GetSkillCost so it is evaluated live
        // for both the skill menu and AP spending.
        var rofBp = PictosCreateKit.FindAsset(modDir, "BP_LU_RunningOnFumes.uasset");
        if (rofBp is not null)
        {
            var asset = PictosCreateKit.OpenAsset(rofBp);
            var uber = Pictos15Support.FindUbergraph(asset)!;
            PartyFiveKit.VerifyJumps(asset, uber);
            var stmts = uber.ScriptBytecode!;
            var rofStarts = Starts(asset, stmts);
            check(rofStarts.Contains((uint)StubEntry(asset, "ModifyOwnerSkillStates"))
                && rofStarts.Contains((uint)StubEntry(asset, "Notify")),
                "batch08: RunningOnFumes event stubs land on statement starts");
            bool notifyPath = false;
            foreach (var st in stmts)
                MayhemFixKit.Walk(new[] { st }, e =>
                {
                    if (e is EX_LocalVirtualFunction vf
                        && vf.VirtualFunctionName.ToString() == "NotifyLuminaPassiveEffectBuff")
                        notifyPath = true;
                });
            var hasExhaustLet = stmts.OfType<EX_LetBool>().FirstOrDefault(lb =>
                lb.VariableExpression is EX_LocalVariable lv && FieldName(lv.Variable) == "E33HasExhaust");
            bool exhaustCall = false, usesSkillState = false;
            if (hasExhaustLet is not null)
            {
                MayhemFixKit.Walk(new[] { (KismetExpression)hasExhaustLet.AssignmentExpression }, e =>
                {
                    if (e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "HasBuffOfClass"
                        && vf.Parameters.Length > 0 && vf.Parameters[0] is EX_ObjectConst oc
                        && oc.Value.IsImport() && ImportNameOf(asset, oc.Value) == "BP_BattleBuff_Exhaust_C")
                        exhaustCall = true;
                });
                usesSkillState = LocalRefs(new[] { (KismetExpression)hasExhaustLet.AssignmentExpression })
                    .Contains("K2Node_CustomEvent_SkillState");
            }
            int skillGateIdx = -1, exhaustGateIdx = -1;
            for (int i = 0; i < stmts.Length; i++)
                if (stmts[i] is EX_PopExecutionFlowIfNot pop && pop.BooleanExpression is EX_LocalVariable lv)
                {
                    if (FieldName(lv.Variable) == "CallFunc_EqualEqual_ByteByte_ReturnValue_1") skillGateIdx = i;
                    if (FieldName(lv.Variable) == "E33HasExhaust") exhaustGateIdx = i;
                }
            check(notifyPath && hasExhaustLet is not null && exhaustCall && usesSkillState
                && exhaustGateIdx > skillGateIdx && skillGateIdx >= 0,
                "batch08: RunningOnFumes Notify gates proc on SkillState wearer Exhaust after SkillType gate");
            bool staleCast = false, staleConv = false, modifierName = false;
            MayhemFixKit.Walk(stmts, e =>
            {
                if (e is EX_PrimitiveCast pc && pc.Target is EX_CallMath) staleCast = true;
                if (e is EX_CallMath cm && cm.StackNode.IsImport())
                {
                    var fn = ImportNameOf(asset, cm.StackNode);
                    if (fn is "Conv_DoubleToFloat" or "Conv_IntToDouble" or "Conv_IntToFloat")
                        staleConv = true;
                }
                if (e is EX_FinalFunction ff && ff.StackNode.IsImport()
                    && ImportNameOf(asset, ff.StackNode) == "AddModifier")
                {
                    MayhemFixKit.Walk(ff.Parameters, x =>
                    {
                        if (x is EX_StringConst sc && sc.Value == "RunOnFumes") modifierName = true;
                    });
                }
            });
            check(!staleCast && !staleConv,
                "batch08: RunningOnFumes asset has no stale cost-math bytecode");
            check(modifierName, "batch08: RunningOnFumes AddModifier key is RunOnFumes");
            check((float?)bal["RunningOnFumes_APReduction"]?["FloatValue"] == 0f,
                "batch08: RunningOnFumes balancing row exists and is zero (donor modifier inert)");

            var stPath = PictosCreateKit.FindAsset(modDir, "BP_SkillState.uasset");
            check(stPath is not null, "batch08: RunningOnFumes dynamic hook stages BP_SkillState");
            if (stPath is not null)
            {
                var su = PictosCreateKit.OpenAsset(stPath);
                var costFn = su.Exports.OfType<FunctionExport>()
                    .FirstOrDefault(f => f.ObjectName.ToString() == "GetSkillCost");
                var costStmts = costFn?.ScriptBytecode?.ToList() ?? new List<KismetExpression>();
                bool hasRof = false, hasExhaust = false, hasBuffCall = false, hasType1 = false, hasAnd = false;
                bool hasGate = false, hasDiscount = false;
                foreach (var st in costStmts)
                {
                    MayhemFixKit.Walk(new[] { st }, e =>
                    {
                        if (e is EX_ObjectConst oc && oc.Value.IsImport())
                        {
                            var nm = ImportNameOf(su, oc.Value);
                            if (nm == "BP_LU_RunningOnFumes_C") hasRof = true;
                            if (nm == "BP_BattleBuff_Exhaust_C") hasExhaust = true;
                        }
                        if (e is EX_LocalVirtualFunction lv && lv.VirtualFunctionName.ToString() == "HasBuffOfClass")
                            hasBuffCall = true;
                        if (e is EX_CallMath eq && ImportNameOf(su, eq.StackNode) == "EqualEqual_ByteByte"
                            && eq.Parameters.Length == 2 && eq.Parameters[1] is EX_ByteConst bc && bc.Value == 1)
                            hasType1 = true;
                        if (e is EX_CallMath andCm && ImportNameOf(su, andCm.StackNode) == "BooleanAND")
                            hasAnd = true;
                    });
                    if (st is EX_JumpIfNot jn && jn.BooleanExpression is EX_LocalVariable lv2
                        && FieldName(lv2.Variable) == "B08_RofApplies")
                        hasGate = true;
                    if (st is EX_Let let && let.Variable is EX_LocalVariable letVar
                        && FieldName(letVar.Variable) == "CallFunc_Max_ReturnValue")
                    {
                        bool doublesCost = false, addsOne = false, div3 = false;
                        MayhemFixKit.Walk(new[] { let.Expression }, e =>
                        {
                            if (e is not EX_CallMath cm || !cm.StackNode.IsImport()) return;
                            var fn = ImportNameOf(su, cm.StackNode);
                            if (fn == "Add_IntInt" && cm.Parameters.Length == 2)
                            {
                                if (cm.Parameters.All(p => p is EX_LocalVariable lv3
                                        && FieldName(lv3.Variable) == "CallFunc_Max_ReturnValue"))
                                    doublesCost = true;
                                if (cm.Parameters.Any(p => p is EX_IntConst ic && ic.Value == 1)
                                    && cm.Parameters.Any(p => p is EX_CallMath))
                                    addsOne = true;
                            }
                            if (fn == "Divide_IntInt" && cm.Parameters.Length == 2
                                && cm.Parameters[1] is EX_IntConst dc && dc.Value == 3)
                                div3 = true;
                        });
                        if (doublesCost && addsOne && div3) hasDiscount = true;
                    }
                }
                check(hasRof && hasExhaust && hasBuffCall && hasType1 && hasAnd,
                    "batch08: RunningOnFumes GetSkillCost gate checks RunningOnFumes + Exhaust + SkillType==1");
                check(hasGate && hasDiscount,
                    "batch08: RunningOnFumes GetSkillCost applies round(2*cost/3) dynamically (UI + AP spend)");
                bool rofJumpsOk = costFn is not null;
                if (rofJumpsOk)
                {
                    try { PartyFiveKit.VerifyJumps(su, costFn!); }
                    catch { rofJumpsOk = false; }
                }
                check(rofJumpsOk, "batch08: RunningOnFumes GetSkillCost jump targets valid");
            }
        }

        // Fuelling Rage checks
        var frBp = PictosCreateKit.FindAsset(modDir, "BP_LU_FuellingRage.uasset");
        if (frBp is not null)
        {
            var asset = PictosCreateKit.OpenAsset(frBp);
            var names = asset.GetNameMapIndexList().Select(n => n?.Value ?? "").ToHashSet();
            check(names.Contains("FuellingRage_APGain"), "batch08: FuellingRage uses own balancing key");
            check(!names.Contains("PowerOfPain_ApGainAmount"), "batch08: FuellingRage donor key renamed");
            check(asset.Imports.Any(i => i.ObjectName.ToString() == "BP_BattleBuff_Berserk_C"),
                "batch08: FuellingRage imports Berserk class");
            check(asset.Imports.Any(i => i.ObjectName.ToString() == "BP_BattleBuff_VirtuoseBerserk_C"),
                "batch08: FuellingRage imports Virtuose Berserk class");
            var fn = Pictos15Support.FindFunction(asset, "ProcessReceivedRawDamages");
            if (fn?.ScriptBytecode is not null)
            {
                PartyFiveKit.VerifyJumps(asset, fn);
                var stmts = fn.ScriptBytecode;
                EX_LetBool? LetBool(string local) => stmts.OfType<EX_LetBool>().FirstOrDefault(lb =>
                    lb.VariableExpression is EX_LocalVariable lv && FieldName(lv.Variable) == local);
                var reasonLet = LetBool("E33ReasonOk");
                var reasonSet = new HashSet<byte>();
                int equalCalls = 0;
                if (reasonLet is not null)
                    MayhemFixKit.Walk(new[] { (KismetExpression)reasonLet.AssignmentExpression }, e =>
                    {
                        if (e is EX_CallMath cm && cm.StackNode.IsImport() && ImportNameOf(asset, cm.StackNode) == "EqualEqual_ByteByte")
                        {
                            equalCalls++;
                            foreach (var p in cm.Parameters)
                                if (p is EX_ByteConst bc) reasonSet.Add(bc.Value);
                        }
                    });
                check(reasonLet is not null && equalCalls == 4 && reasonSet.SetEquals(new byte[] { 1, 3, 4, 5 }),
                    "batch08: FuellingRage hit reasons == SkillCast(1), FreeAim(3), Attack(4), Counter(5)");

                var hasLet = LetBool("E33HasBerserk");
                bool berserkCall = false;
                if (hasLet is not null)
                    MayhemFixKit.Walk(new[] { (KismetExpression)hasLet.AssignmentExpression }, e =>
                    {
                        if (e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "HasBuffOfClass"
                            && vf.Parameters.Length > 0 && vf.Parameters[0] is EX_ObjectConst oc
                            && oc.Value.IsImport() && ImportNameOf(asset, oc.Value) == "BP_BattleBuff_Berserk_C")
                            berserkCall = true;
                    });
                var hasVirtLet = LetBool("E33HasVirtuoseBerserk");
                bool virtBerserkCall = false;
                if (hasVirtLet is not null)
                    MayhemFixKit.Walk(new[] { (KismetExpression)hasVirtLet.AssignmentExpression }, e =>
                    {
                        if (e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "HasBuffOfClass"
                            && vf.Parameters.Length > 0 && vf.Parameters[0] is EX_ObjectConst oc
                            && oc.Value.IsImport() && ImportNameOf(asset, oc.Value) == "BP_BattleBuff_VirtuoseBerserk_C")
                            virtBerserkCall = true;
                    });
                var hasAnyLet = LetBool("E33HasAnyBerserk");
                bool berserkOr = false;
                if (hasAnyLet is not null)
                    MayhemFixKit.Walk(new[] { (KismetExpression)hasAnyLet.AssignmentExpression }, e =>
                    {
                        if (e is EX_CallMath cm && cm.StackNode.IsImport()
                            && ImportNameOf(asset, cm.StackNode) == "BooleanOR")
                        {
                            var orRefs = LocalRefs(cm.Parameters).ToList();
                            if (orRefs.Contains("E33HasBerserk") && orRefs.Contains("E33HasVirtuoseBerserk"))
                                berserkOr = true;
                        }
                    });
                check(hasLet is not null && berserkCall && hasVirtLet is not null && virtBerserkCall
                    && hasAnyLet is not null && berserkOr,
                    "batch08: FuellingRage gates on HasBuffOfClass(Berserk) OR Virtuose Berserk");

                var bcReadOk = fn.ScriptBytecode.OfType<EX_LetObj>().Any(lo =>
                    lo.AssignmentExpression is EX_Context bcCtx
                    && bcCtx.ContextExpression is EX_InstanceVariable bcIv
                    && FieldName(bcIv.Variable) == "BattleBuffComponent"
                    && bcCtx.RValuePointer?.New?.Path?.Any(n => n.ToString() == "BattleBuffComponent") == true);
                check(bcReadOk, "batch08: FuellingRage BattleBuffComponent read uses matching RValuePointer");

                var enemyLet = LetBool("E33EnemySource");
                bool enemyGate = false;
                if (enemyLet is not null)
                    MayhemFixKit.Walk(new[] { (KismetExpression)enemyLet.AssignmentExpression }, e =>
                    {
                        if (e is EX_CallMath cm && cm.StackNode.IsImport() && ImportNameOf(asset, cm.StackNode) == "EqualEqual_ByteByte"
                            && cm.Parameters.Length == 2 && cm.Parameters[1] is EX_ByteConst bc && bc.Value == 2
                            && LocalRefs(new[] { cm.Parameters[0] }).Contains("E33SourceTeam")) enemyGate = true;
                    });
                var notSelfLet = LetBool("E33NotSelf");
                bool notSelfGate = false;
                if (notSelfLet is not null)
                    MayhemFixKit.Walk(new[] { (KismetExpression)notSelfLet.AssignmentExpression }, e =>
                    {
                        if (e is EX_CallMath cm && cm.StackNode.IsImport() && ImportNameOf(asset, cm.StackNode) == "NotEqual_ObjectObject")
                            notSelfGate = true;
                    });
                check(enemyGate && notSelfGate, "batch08: FuellingRage excludes self/ally hits (enemy team == 2 + source != target)");

                bool sourceCall = false, teamCall = false, finalGate = false;
                MayhemFixKit.Walk(stmts, e =>
                {
                    if (e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "GetSourceCharacter") sourceCall = true;
                    if (e is EX_LocalVirtualFunction vf2 && vf2.VirtualFunctionName.ToString() == "GetTeam") teamCall = true;
                });
                var allLet = LetBool("E33AllOk");
                var allRefs = allLet is null ? new List<string>()
                    : LocalRefs(new[] { (KismetExpression)allLet.AssignmentExpression }).ToList();
                check(allLet is not null
                    && allRefs.Contains("E33ReasonOk") && allRefs.Contains("E33HasAnyBerserk")
                    && allRefs.Contains("E33EnemySource") && allRefs.Contains("E33NotSelf")
                    && allRefs.Contains("CallFunc_IsBuffTarget_IsTarget")
                    && sourceCall && teamCall,
                    "batch08: FuellingRage final gate combines reason + Berserk + enemy source + not self + buff target");
                var gateJump = stmts.OfType<EX_JumpIfNot>().FirstOrDefault(jn =>
                    jn.BooleanExpression is EX_LocalVariable lv && FieldName(lv.Variable) == "E33AllOk");
                finalGate = gateJump is not null;
                check(finalGate, "batch08: FuellingRage ProcessReceivedRawDamages gate jumps on E33AllOk");
            }
            check((float?)bal["FuellingRage_APGain"]?["FloatValue"] == 1f, "batch08: FuellingRage AP row = 1");
        }

        // Exhaustive Rebound checks: the cloned SOS passive listens to the
        // wearer's CharacterStats.OnBuffRemoved multicast delegate, casts the
        // removed buff instance to BP_BattleBuff_Exhaust_C and arms a pending
        // flag without consuming Exhaust. At the wearer's next
        // OnCharacterTurnStart (after Exhaust has been removed from
        // ActiveBattleBuffs and can no longer cancel AP gains) each copy clears
        // its flag, calls GainAP(tier, 9), then shows the passive proc popup.
        for (int tier = 1; tier <= 5; tier++)
        {
            var id = "ExhaustiveRebound" + tier;
            var bp = PictosCreateKit.FindAsset(modDir, "BP_LU_" + id + ".uasset");
            if (bp is null) continue;
            var asset = PictosCreateKit.OpenAsset(bp);
            var names = asset.GetNameMapIndexList().Select(n => n?.Value ?? "").ToHashSet();
            check(names.Contains("BP_BattleBuff_Exhaust_C") && names.Contains("OnBuffRemoved")
                && names.Contains("OnCharacterTurnStart"),
                $"batch08: {id} references Exhaust, OnBuffRemoved and OnCharacterTurnStart");
            var cb = asset.Exports.OfType<FunctionExport>()
                .FirstOrDefault(f => f.ObjectName.ToString() == ExhaustiveReboundCallback);
            bool cbParamOk = cb?.LoadedProperties is { Length: 1 } cbProps
                && cbProps[0] is FObjectProperty op
                && op.Name.ToString() == "NewHP"
                && (op.PropertyFlags & EPropertyFlags.CPF_Parm) != 0
                && op.PropertyClass is not null && op.PropertyClass.IsImport()
                && ImportNameOf(asset, op.PropertyClass) == "BP_BattleBuffInstance_C";
            check(cbParamOk, $"batch08: {id} OnBuffRemoved callback takes a single BP_BattleBuffInstance parameter");

            var turnFn = asset.Exports.OfType<FunctionExport>()
                .FirstOrDefault(f => f.ObjectName.ToString() == "OnCharacterTurnStart");
            bool turnSigOk = turnFn?.LoadedProperties is { Length: 2 } tp
                && tp[0] is FObjectProperty t0 && t0.Name.ToString() == "CharacterStats"
                && (t0.PropertyFlags & EPropertyFlags.CPF_Parm) != 0
                && (t0.PropertyFlags & EPropertyFlags.CPF_OutParm) == 0
                && t0.PropertyClass is not null && t0.PropertyClass.IsImport()
                && ImportNameOf(asset, t0.PropertyClass) == "AC_jRPG_CharacterBattleStats_C"
                && tp[1] is FObjectProperty t1 && t1.Name.ToString() == "TurnStartDependencies"
                && (t1.PropertyFlags & EPropertyFlags.CPF_Parm) != 0
                && (t1.PropertyFlags & EPropertyFlags.CPF_OutParm) != 0
                && t1.PropertyClass is not null && t1.PropertyClass.IsImport()
                && ImportNameOf(asset, t1.PropertyClass) == "BP_DependencyRefCounter_C"
                && (turnFn.FunctionFlags & (EFunctionFlags.FUNC_Public | EFunctionFlags.FUNC_HasOutParms
                    | EFunctionFlags.FUNC_BlueprintCallable | EFunctionFlags.FUNC_BlueprintEvent))
                    == (EFunctionFlags.FUNC_Public | EFunctionFlags.FUNC_HasOutParms
                    | EFunctionFlags.FUNC_BlueprintCallable | EFunctionFlags.FUNC_BlueprintEvent);
            check(turnSigOk && !asset.Exports.OfType<FunctionExport>()
                    .Any(f => f.ObjectName.ToString() == "CustomEvent"),
                $"batch08: {id} overrides OnCharacterTurnStart with the BBI listener signature");
            bool funcMapOk = asset.Exports.OfType<ClassExport>().Any(cls =>
            {
                FName? key = null;
                for (int i = 0; i < cls.FuncMap.Count; i++)
                {
                    var kv = cls.FuncMap.GetItem(i);
                    if (kv.Key.ToString() == "OnCharacterTurnStart") key = kv.Key;
                    if (kv.Key.ToString() == "CustomEvent") return false;
                }
                return key is not null && cls.FuncMap[key].Index == asset.Exports.IndexOf(turnFn) + 1;
            });
            check(funcMapOk, $"batch08: {id} ClassExport.FuncMap maps OnCharacterTurnStart to its stub");
            bool cdoFlagOk = asset.Exports.OfType<ClassExport>().Any(cls =>
                    cls.LoadedProperties?.Any(p => p.Name.ToString() == "BuffTurnDuration"
                        && p is FGenericProperty g && g.SerializedType?.ToString() == "IntProperty") == true)
                && asset.Exports.OfType<NormalExport>()
                    .Where(e => e.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal))
                    .Any(e => e.Data.OfType<IntPropertyData>()
                        .Any(p => p.Name.ToString() == "BuffTurnDuration" && p.Value == 0))
                && !asset.Exports.OfType<ClassExport>().Any(cls =>
                    cls.LoadedProperties?.Any(p => p.Name.ToString() == "E33PendingRebound") == true);
            check(cdoFlagOk, $"batch08: {id} reuses existing BuffTurnDuration int flag (CDO 0, no new class fields)");

            var uber = Pictos15Support.FindUbergraph(asset);
            int tierConsts = 0;
            bool bindOk = false, addOk = false, removeOk = false, castOk = false;
            bool noConsume = true, stubsOk = false, turnStubOk = false;
            bool armPending = false, clearOnBind = false;
            bool turnIsTarget = false, turnPendingCheck = false, turnClearPending = false;
            bool skipNotExhaustOk = false, skipNotTargetOk = false, skipNotPendingOk = false;
            int gainIdx = -1, notifyIdx = -1, retIdx = -1;
            if (uber?.ScriptBytecode is not null)
            {
                PartyFiveKit.VerifyJumps(asset, uber);
                var stmts = uber.ScriptBytecode;
                var starts = Starts(asset, stmts);
                for (int i = 0; i < stmts.Length; i++)
                    if (stmts[i] is EX_Return && retIdx < 0) retIdx = i;
                int bindIdx = starts.IndexOf((uint)StubEntry(asset, "ActivateBuff"));
                int cbIdx = starts.IndexOf((uint)StubEntry(asset, ExhaustiveReboundCallback));
                int turnIdx = starts.IndexOf((uint)StubEntry(asset, "OnCharacterTurnStart"));
                uint retOff = retIdx >= 0 ? starts[retIdx] : uint.MaxValue;

                for (int i = 0; i < stmts.Length; i++)
                {
                    int idx = i;
                    MayhemFixKit.Walk(new[] { stmts[i] }, e =>
                    {
                        if (e is EX_BindDelegate bd && bd.FunctionName.ToString() == ExhaustiveReboundCallback
                            && bd.ObjectTerm is EX_Self)
                            bindOk = true;
                        if (e is EX_AddMulticastDelegate add
                            && add.Delegate is EX_Context ac
                            && FieldName(ac.RValuePointer) == "OnBuffRemoved"
                            && ac.ContextExpression is EX_InstanceVariable aiv
                            && FieldName(aiv.Variable) == "OnBuffRemoved"
                            && add.DelegateToAdd is EX_LocalVariable alv
                            && FieldName(alv.Variable) == "K2Node_CreateDelegate_OutputDelegate")
                            addOk = true;
                        if (e is EX_RemoveMulticastDelegate rem
                            && rem.Delegate is EX_Context rc
                            && FieldName(rc.RValuePointer) == "OnBuffRemoved")
                            removeOk = true;
                        if (e is EX_DynamicCast dc && dc.ClassPtr.IsImport()
                            && ImportNameOf(asset, dc.ClassPtr) == "BP_BattleBuff_Exhaust_C"
                            && dc.Target is EX_LocalVariable dlv
                            && FieldName(dlv.Variable) == "K2Node_CustomEvent_NewHP"
                            && idx >= cbIdx && idx < turnIdx)
                            castOk = true;
                        if (e is EX_Let lb
                            && lb.Variable is EX_InstanceVariable piv
                            && FieldName(piv.Variable) == "BuffTurnDuration"
                            && lb.Expression is EX_IntConst lc)
                        {
                            if (lc.Value == 1 && idx >= cbIdx && idx < turnIdx)
                                armPending = true;
                            if (lc.Value == 0 && idx >= bindIdx && idx < cbIdx)
                                clearOnBind = true;
                            if (lc.Value == 0 && idx >= turnIdx && idx < retIdx)
                                turnClearPending = true;
                        }
                        if (e is EX_LetBool pendingCheckLet
                            && pendingCheckLet.VariableExpression is EX_LocalVariable pclv
                            && FieldName(pclv.Variable) == "E33HasPendingRebound"
                            && idx >= turnIdx && idx < retIdx)
                            turnPendingCheck = true;
                        if (e is EX_LocalVirtualFunction lvf)
                        {
                            var fname = lvf.VirtualFunctionName.ToString();
                            if (fname == "IsBuffTarget" && idx == turnIdx)
                                turnIsTarget = true;
                            if (fname == "GainAP" && lvf.Parameters.Length == 2
                                && lvf.Parameters[0] is EX_IntConst gic && gic.Value == tier
                                && lvf.Parameters[1] is EX_ByteConst gbc && gbc.Value == 9)
                            {
                                tierConsts++;
                                if (gainIdx < 0) gainIdx = idx;
                            }
                            if (fname == "NotifyLuminaPassiveEffectBuff")
                            {
                                if (notifyIdx < 0) notifyIdx = idx;
                            }
                        }
                        if (e is EX_JumpIfNot jn)
                        {
                            if (jn.BooleanExpression is EX_LocalVariable jlv
                                && FieldName(jlv.Variable) == "E33ExhaustCastOk"
                                && idx >= cbIdx && idx < turnIdx && jn.CodeOffset == retOff)
                                skipNotExhaustOk = true;
                            if (jn.BooleanExpression is EX_LocalVariable jlv2
                                && FieldName(jlv2.Variable) == "CallFunc_IsBuffTarget_IsTarget"
                                && idx >= turnIdx && idx < retIdx && jn.CodeOffset == retOff)
                                skipNotTargetOk = true;
                            if (jn.BooleanExpression is EX_LocalVariable jlv3
                                && FieldName(jlv3.Variable) == "E33HasPendingRebound"
                                && idx >= turnIdx && idx < retIdx && jn.CodeOffset == retOff)
                                skipNotPendingOk = true;
                        }
                    });
                }
                check(tierConsts == 1, $"batch08: {id} has exactly one GainAP const == {tier} with reason 9");
                check(bindOk, $"batch08: {id} binds delegate to OnBuffRemoved callback");
                check(addOk && removeOk && clearOnBind,
                    $"batch08: {id} adds/removes OnBuffRemoved listener idempotently and clears pending on activate");
                check(castOk && skipNotExhaustOk && armPending,
                    $"batch08: {id} arms pending only when removed buff casts to BP_BattleBuff_Exhaust_C");
                check(turnIsTarget && skipNotTargetOk && skipNotPendingOk && turnPendingCheck && turnClearPending,
                    $"batch08: {id} OnCharacterTurnStart gates on wearer + pending and clears the flag");
                bool deferredGain = gainIdx >= turnIdx && gainIdx < retIdx;
                bool notifyAfterGain = notifyIdx > gainIdx && gainIdx >= 0;
                check(deferredGain, $"batch08: {id} defers GainAP to next OnCharacterTurnStart after Exhaust removal");
                check(notifyAfterGain, $"batch08: {id} calls NotifyLuminaPassiveEffectBuff after GainAP");

                var consumeNames = new HashSet<string>(StringComparer.Ordinal)
                {
                    "RemoveBuffInstance", "RemoveBuffStack", "TryRemoveBuffStacks",
                    "MarkBuffForRemoval", "DeactivateBuff", "RemoveBuffWrapper",
                    "HasBuffOfClass", "SetIntPropertyByName",
                };
                foreach (var f in asset.Exports.OfType<FunctionExport>())
                    if (f.ScriptBytecode is not null)
                        MayhemFixKit.Walk(f.ScriptBytecode, e =>
                        {
                            if (e is EX_LocalVirtualFunction vf && consumeNames.Contains(vf.VirtualFunctionName.ToString()))
                                noConsume = false;
                            if (e is EX_FinalFunction ff && ff.StackNode.IsImport()
                                && consumeNames.Contains(ImportNameOf(asset, ff.StackNode)))
                                noConsume = false;
                        });
                check(noConsume, $"batch08: {id} only listens; never consumes/removes Exhaust");

                stubsOk = bindIdx >= 0 && cbIdx >= 0 && turnIdx >= 0
                    && bindIdx < cbIdx && cbIdx < turnIdx && turnIdx < retIdx
                    && stmts[bindIdx] is EX_BindDelegate
                    && stmts[cbIdx] is EX_Let cbCast && cbCast.Expression is EX_DynamicCast
                    && stmts[turnIdx] is EX_LocalVirtualFunction turnCall
                    && turnCall.VirtualFunctionName.ToString() == "IsBuffTarget";
                check(stubsOk, $"batch08: {id} ActivateBuff, OnBuffRemoved callback and OnCharacterTurnStart stubs land on bind/cast/IsBuffTarget statements");
                if (turnFn?.ScriptBytecode is not null)
                {
                    var copies = turnFn.ScriptBytecode.OfType<EX_LetValueOnPersistentFrame>().ToList();
                    turnStubOk = copies.Count == 2
                        && FieldName(copies[0].DestinationProperty) == "K2Node_Event_CharacterStats"
                        && FieldName(copies[1].DestinationProperty) == "K2Node_Event_TurnStartDependencies";
                    check(turnStubOk, $"batch08: {id} OnCharacterTurnStart stub copies both turn-start parameters");
                }
            }
            else
            {
                check(tierConsts == 1, $"batch08: {id} has exactly one GainAP const == {tier} with reason 9");
            }
        }
    }

    // ── bytecode helpers ───────────────────────────────────────────────────
    private static bool IsParm(FProperty p) => (p.PropertyFlags & EPropertyFlags.CPF_Parm) != 0;

    private static object ShallowClone(object o)
    {
        var m = o.GetType().GetMethod("MemberwiseClone",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        return m.Invoke(o, null)!;
    }

    private static FProperty? Tpl(FunctionExport fn, Func<FProperty, bool> match) =>
        (fn.LoadedProperties ?? Array.Empty<FProperty>()).FirstOrDefault(match);

    private static KismetPropertyPointer EnsureLocal(UAsset asset, FunctionExport fn, string name,
        FProperty? template)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        if (!props.Any(p => p.Name.ToString() == name))
        {
            var tpl = template ?? throw new InvalidDataException("no local template for " + name);
            var prop = (FProperty)ShallowClone(tpl);
            prop.Name = FName.FromString(asset, name);
            prop.PropertyFlags = EPropertyFlags.CPF_None;
            prop.RepIndex = 0;
            props.Add(prop);
            fn.LoadedProperties = props.ToArray();
        }
        return new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, name) }, FPackageIndex.FromExport(asset.Exports.IndexOf(fn))));
    }

    /// <summary>
    /// Local object variable that receives TargetCharacterStats.BattleBuffComponent.
    /// Cloning an arbitrary donor FObjectProperty would keep the donor's unrelated
    /// PropertyClass (e.g. BP_SkillState_C); assigning a BattleBuffComponent to a
    /// mistyped object property makes the Blueprint VM type-check fail on use.
    /// </summary>
    private static KismetPropertyPointer EnsureBuffCompLocal(UAsset asset, FunctionExport fn,
        FProperty? template)
    {
        var ptr = EnsureLocal(asset, fn, "E33BuffComp", template);
        var buffCompClass = LuneSkillsKit.EnsureObjectImport(asset,
            "/Game/Gameplay/Buffs/BP_BattleBuffComponent", "BP_BattleBuffComponent_C",
            "BlueprintGeneratedClass", "/Script/Engine");
        var prop = (fn.LoadedProperties ?? Array.Empty<FProperty>())
            .OfType<FObjectProperty>()
            .FirstOrDefault(p => p.Name.ToString() == "E33BuffComp")
            ?? throw new InvalidDataException("E33BuffComp local property missing");
        prop.PropertyClass = buffCompClass;
        prop.ElementSize = 8;
        return ptr;
    }

    private static KismetPropertyPointer LocalPtr(UAsset asset, FunctionExport fn, string name) => new(
        new FFieldPath(new[] { FName.FromString(asset, name) },
            FPackageIndex.FromExport(asset.Exports.IndexOf(fn))));

    private static EX_LocalVariable Local(UAsset asset, FunctionExport fn, string name) => new()
    {
        Variable = LocalPtr(asset, fn, name),
    };

    private static KismetPropertyPointer EnsureByteLocal(UAsset asset, FunctionExport fn, string name)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        if (!props.Any(p => p.Name.ToString() == name))
        {
            var prop = new FByteProperty
            {
                SerializedType = FName.FromString(asset, "ByteProperty"),
                Name = FName.FromString(asset, name),
                Flags = 0,
                ArrayDim = (EArrayDim)1,
                ElementSize = 1,
                PropertyFlags = EPropertyFlags.CPF_None,
                RepIndex = 0,
                RepNotifyFunc = FName.FromString(asset, "None"),
                BlueprintReplicationCondition = 0,
                Enum = new FPackageIndex(0),
            };
            props.Add(prop);
            fn.LoadedProperties = props.ToArray();
        }
        return LocalPtr(asset, fn, name);
    }

    /// <summary>Ensures a KismetMathLibrary function import, cloning a sibling or
    /// creating the standard Class/Object import chain when the asset has none.</summary>
    private static FPackageIndex EnsureMathFn(UAsset asset, string name)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() != name || !imp.OuterIndex.IsImport()) continue;
            var outer = asset.Imports[Math.Abs(imp.OuterIndex.Index) - 1];
            if (outer.ObjectName.ToString() == "KismetMathLibrary") return FPackageIndex.FromImport(i);
        }
        int tmpl = -1, lib = -1;
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == "KismetMathLibrary" && imp.ClassName.ToString() == "Class") lib = i;
            if (imp.OuterIndex.IsImport() && imp.ClassName.ToString() == "Object"
                && asset.Imports[Math.Abs(imp.OuterIndex.Index) - 1].ObjectName.ToString() == "KismetMathLibrary")
                tmpl = i;
        }
        if (tmpl >= 0)
        {
            var src = asset.Imports[tmpl];
            return asset.AddImport(new Import(src.ClassPackage.ToString(), src.ClassName.ToString(),
                src.OuterIndex, name, false, asset));
        }
        if (lib < 0)
        {
            FPackageIndex? enginePkg = null;
            for (int i = 0; i < asset.Imports.Count; i++)
            {
                var imp = asset.Imports[i];
                if (imp.ObjectName.ToString() == "/Script/Engine" && imp.ClassName.ToString() == "Package")
                    enginePkg = FPackageIndex.FromImport(i);
            }
            enginePkg ??= asset.AddImport(new Import("/Script/CoreUObject", "Package",
                FPackageIndex.FromRawIndex(0), "/Script/Engine", false, asset));
            var libIdx = asset.AddImport(new Import("/Script/CoreUObject", "Class",
                enginePkg, "KismetMathLibrary", false, asset));
            return asset.AddImport(new Import("/Script/CoreUObject", "Object",
                libIdx, name, false, asset));
        }
        return asset.AddImport(new Import("/Script/CoreUObject", "Object",
            FPackageIndex.FromImport(lib), name, false, asset));
    }

    /// <summary>Inserts statements before idx, remaps every absolute flow target
    /// by statement ordinal, and shifts event-stub EntryPoint IntConsts.</summary>
    private static void InsertStatements(UAsset asset, FunctionExport fn, int idx, List<KismetExpression> block)
    {
        if (block.Count == 0) return;
        var list = fn.ScriptBytecode!.ToList();
        var oldStarts = Starts(asset, list);
        uint oldSize = 0;
        foreach (var st in list) oldSize += (uint)st.GetSize(asset);
        uint insertOff = idx < oldStarts.Count ? oldStarts[idx]
            : oldStarts.Count > 0 ? oldStarts[^1] + (uint)list[^1].GetSize(asset) : 0;
        uint added = (uint)block.Sum(s => (long)s.GetSize(asset));
        list.InsertRange(idx, block);
        fn.ScriptBytecode = list.ToArray();
        var newStarts = Starts(asset, list);
        int count = block.Count;

        uint Map(uint t)
        {
            if (t == 0) return 0;
            int ord = 0;
            for (int i = 0; i < oldStarts.Count; i++)
            {
                if (oldStarts[i] <= t) ord = i; else break;
            }
            int newOrd = ord >= idx ? ord + count : ord;
            if (newOrd >= newStarts.Count) newOrd = newStarts.Count - 1;
            uint rel = t - oldStarts[ord];
            return newStarts[newOrd] + rel;
        }

        uint p = 0;
        foreach (var st in fn.ScriptBytecode!)
            st.Visit(asset, ref p, (e, _) =>
            {
                switch (e)
                {
                    case EX_Jump j: j.CodeOffset = Map(j.CodeOffset); break;
                    case EX_JumpIfNot jn: jn.CodeOffset = Map(jn.CodeOffset); break;
                    case EX_PushExecutionFlow pf: pf.PushingAddress = Map(pf.PushingAddress); break;
                    case EX_SwitchValue sv:
                        sv.EndGotoOffset = Map(sv.EndGotoOffset);
                        for (int i = 0; i < sv.Cases.Length; i++)
                            sv.Cases[i].NextOffset = Map(sv.Cases[i].NextOffset);
                        break;
                }
            });

        // Ubergraph event stubs embed their entry offset as an IntConst argument.
        if (fn.ObjectName.ToString().StartsWith("ExecuteUbergraph", StringComparison.Ordinal))
        {
            foreach (var stub in asset.Exports.OfType<FunctionExport>())
            {
                if (ReferenceEquals(stub, fn) || stub.ScriptBytecode is null) continue;
                bool changed = false;
                MayhemFixKit.Walk(stub.ScriptBytecode, e =>
                {
                    if (e is EX_IntConst ic && ic.Value >= (int)insertOff && ic.Value < (int)oldSize)
                    { ic.Value += (int)added; changed = true; }
                });
                if (changed) MayhemFixKit.RecalcContextSkips(asset, stub);
            }
        }
        MayhemFixKit.RecalcContextSkips(asset, fn);
    }

    private static string FieldName(KismetPropertyPointer? p) =>
        p?.New?.Path is { Length: > 0 } path ? path[^1].ToString() : "";

    private static List<uint> Starts(UAsset asset, IReadOnlyList<KismetExpression> stmts)
    {
        var starts = new List<uint>();
        uint pos = 0;
        foreach (var s in stmts) { starts.Add(pos); pos += (uint)s.GetSize(asset); }
        return starts;
    }

    private static FPackageIndex FindCallImport(UAsset asset, FunctionExport fn, string name)
    {
        FPackageIndex? found = null;
        MayhemFixKit.Walk(fn.ScriptBytecode!, e =>
        {
            if (found is not null) return;
            if (e is EX_CallMath cm && cm.StackNode.IsImport()
                && asset.Imports[Math.Abs(cm.StackNode.Index) - 1].ObjectName.ToString() == name)
                found = cm.StackNode;
        });
        return found ?? throw new InvalidDataException("missing math import " + name);
    }

    private static EX_InstanceVariable? FindInstanceVar(UAsset asset, FunctionExport fn, string name)
    {
        EX_InstanceVariable? found = null;
        MayhemFixKit.Walk(fn.ScriptBytecode!, e =>
        {
            if (found is not null) return;
            if (e is EX_InstanceVariable iv && FieldName(iv.Variable) == name) found = iv;
        });
        return found;
    }

    private static void RemapTargets(UAsset asset, FunctionExport fn, List<uint> oldStarts,
        List<uint> newStarts, Func<uint, uint> map)
    {
        int Ord(uint t)
        {
            int idx = 0;
            for (int i = 0; i < oldStarts.Count; i++)
            {
                if (oldStarts[i] <= t) idx = i; else break;
            }
            return idx;
        }
        uint M(uint t)
        {
            uint special = map(t);
            if (special != t) return special; // map returns a post-edit absolute offset
            int ord = Math.Min(Ord(t), newStarts.Count - 1);
            uint rel = t - oldStarts[ord];
            return newStarts[ord] + rel;
        }
        uint p = 0;
        foreach (var st in fn.ScriptBytecode!)
            st.Visit(asset, ref p, (e, _) =>
            {
                switch (e)
                {
                    case EX_Jump j: j.CodeOffset = M(j.CodeOffset); break;
                    case EX_JumpIfNot jn: jn.CodeOffset = M(jn.CodeOffset); break;
                    case EX_PushExecutionFlow pf: pf.PushingAddress = M(pf.PushingAddress); break;
                    case EX_SwitchValue sv:
                        sv.EndGotoOffset = M(sv.EndGotoOffset);
                        for (int i = 0; i < sv.Cases.Length; i++)
                            sv.Cases[i].NextOffset = M(sv.Cases[i].NextOffset);
                        break;
                }
            });
    }
}
