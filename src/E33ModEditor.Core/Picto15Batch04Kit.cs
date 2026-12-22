using Newtonsoft.Json.Linq;
using System.Reflection;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.FieldTypes;
using UAssetAPI.Kismet.Bytecode;
using UAssetAPI.Kismet.Bytecode.Expressions;
using UAssetAPI.PropertyTypes.Objects;
using UAssetAPI.UnrealTypes;

namespace E33ModEditor.Core;

/// <summary>
/// Batch 04 — Mark death / DoT / Break.
/// Detonating Mark (death bomb gated on wearer Marked, damage scales with character level / 5),
/// Withering Mark I–II (turn-end 1% / 0.33333333333% Max Health damage to Marked enemies; II includes bosses),
/// Fracture Mark I–II (breaking a Marked enemy breaks all other enemies; II includes bosses).
///
/// Sacrificial Mark is parked: killing a Marked friendly ally and reviving the wearer
/// safely needs a friendly-sacrifice death primitive and party-wipe/resurrection ordering
/// that no vanilla picto exposes; the risk of corrupting battle state is too high.
/// </summary>
public static class Picto15Batch04Kit
{
    public const string BatchName = "Batch 04 — Mark death / DoT / Break";

    private static readonly Pictos15Support.PictoSpec[] _specs =
    {
        new("DetonatingMark", "Detonating Mark",
            "On death, if Marked, deal (your Level ÷ 5)x damage to all enemies.",
            10, 2, new[] { "Mark", "Death", "Damage" },
            "BP_LU_DeathBomb", "DeathBombPhysical", "DA_GearPictos_DeathBombPhysical",
            DonorIconRow: "DeathBombPhysical"),
        new("WitheringMark1", "Withering Mark I",
            "At end of turn, each Marked regular enemy takes 1% of its Max Health as damage.",
            3, 1, new[] { "Mark", "Damage", "Debuff" },
            "BP_LU_FirstHitApplyMark", "MarkOnBreak", "DA_GearPictos_MarkOnBreak",
            DonorIconRow: "MarkOnBreak"),
        new("WitheringMark2", "Withering Mark II",
            "At end of turn, each Marked enemy, including bosses, takes 0.33% of its Max Health as damage.",
            40, 5, new[] { "Mark", "Damage", "Debuff" },
            "BP_LU_FirstHitApplyMark", "MarkOnBreak", "DA_GearPictos_MarkOnBreak",
            DonorIconRow: "MarkOnBreak"),
        new("FractureMark1", "Fracture Mark I",
            "Breaking a Marked enemy also Breaks all other regular enemies.",
            10, 2, new[] { "Mark", "Break", "Debuff" },
            "BP_LU_MarkOnBreak", "MarkOnBreak", "DA_GearPictos_MarkOnBreak",
            DonorIconRow: "MarkOnBreak"),
        new("FractureMark2", "Fracture Mark II",
            "Breaking a Marked enemy also Breaks all other enemies, including bosses.",
            100, 5, new[] { "Mark", "Break", "Debuff" },
            "BP_LU_MarkOnBreak", "MarkOnBreak", "DA_GearPictos_MarkOnBreak",
            DonorIconRow: "MarkOnBreak"),
    };

    public static readonly Pictos15Support.PictoSpec[] Specs = _specs;

    public static IEnumerable<(string Id, string DisplayName)> CreatedPictos =>
        Specs.Select(s => (s.Id, s.DisplayName));

    public static readonly string[] Parked =
    {
        "Sacrificial Mark — friendly-sacrifice kill + owner revive needs a safe force-kill/party-wipe-safe death path no vanilla picto exposes; risk of corrupting battle state is too high (parked).",
    };

    public const string DetonatingMarkId = "DetonatingMark";
    public const string DetonatingLevelDivisorKey = "DetonatingMark_LevelDivisor";
    private const double DetonatingLevelDivisor = 5.0;
    private const string DonorDeathBombKey = "DeathBombPhysical_FinalDamageMultiplier";

    private const string StatsPkg = "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats";
    private const string StatsCls = "AC_jRPG_CharacterBattleStats_C";
    private const string ActorPkg = "/Game/jRPGTemplate/Blueprints/Basics/BP_jRPG_Character_Battle_Base";
    private const string ActorCls = "BP_jRPG_Character_Battle_Base_C";
    private const string BattleManagerPkg = "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_BattleManager";
    private const string BattleManagerCls = "AC_jRPG_BattleManager_C";
    private const string DamageBuilderPkg = "/Game/Gameplay/Battle/BP_BattleDamageBuilder";
    private const string DamageBuilderCls = "BP_BattleDamageBuilder_C";
    private const string DamagesPkg = "/Game/Gameplay/Battle/BP_BattleDamages";
    private const string DamagesCls = "BP_BattleDamages_C";
    private const string BattleHelpersPkg = "/Game/Gameplay/Battle/FL_BattleHelpers";
    private const string BattleHelpersCls = "FL_BattleHelpers_C";
    private const string DamageSourcePkg = "/Game/Gameplay/Battle/IBattleDamageSource";
    private const string DamageSourceCls = "IBattleDamageSource_C";
    private const string BuffInstancePkg = "/Game/Gameplay/Buffs/BP_BattleBuffInstance";
    private const string BuffInstanceCls = "BP_BattleBuffInstance_C";
    private const string CustomLibPkg = "/Game/jRPGTemplate/Blueprints/Basics/FL_jRPG_CustomFunctionLibrary";
    private const string CustomLibCls = "FL_jRPG_CustomFunctionLibrary_C";
    private const string MarkedPkg = "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Marked";
    private const string MarkedCls = "BP_BattleBuff_Marked_C";
    private const string StunPkg = "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Stun";
    private const string StunCls = "BP_BattleBuff_Stun_C";
    private const string ArchetypeClassPkg = "/Game/Gameplay/Battle/ScalingSystem/BP_DataAsset_EnemyBattleArchetype";
    private const string ArchetypeCls = "BP_DataAsset_EnemyBattleArchetype_C";
    private const string ArchetypeContent = "/Game/Gameplay/Battle/ScalingSystem/Content/";
    private static readonly string[] BossArchetypes =
    {
        "BP_DataAsset_Archetype_Boss",
        "BP_DataAsset_Archetype_Alpha",
        "BP_DataAsset_Archetype_HardOnly_Boss",
        "BP_DataAsset_Archetype_HardOnly_OPBoss",
        "BP_DataAsset_Archetype_Boss_NoAchievement",
    };

    public static int Apply(string modDir)
    {
        int n = 0;
        foreach (var spec in Specs)
        {
            if (spec.Id == DetonatingMarkId)
            {
                Pictos15Support.Create(modDir, spec,
                    patchBp: asset => PatchDetonatingMark(asset, spec),
                    replacements: new[] { (DonorDeathBombKey, DetonatingLevelDivisorKey) });
                SetBalancingFloat(modDir, DonorDeathBombKey, DetonatingLevelDivisorKey, DetonatingLevelDivisor);
                n++;
            }
            else if (spec.Id.StartsWith("WitheringMark", StringComparison.Ordinal))
            {
                var s = spec;
                bool includeBosses = s.Id == "WitheringMark2";
                Pictos15Support.Create(modDir, s,
                    patchBp: asset => PatchWitheringMark(asset, s, includeBosses));
                n++;
            }
            else if (spec.Id.StartsWith("FractureMark", StringComparison.Ordinal))
            {
                var s = spec;
                bool includeBosses = s.Id == "FractureMark2";
                Pictos15Support.Create(modDir, s,
                    patchBp: asset => PatchFractureMark(asset, s, includeBosses));
                n++;
            }
        }
        return n;
    }

    private static void SetBalancingFloat(string modDir, string donorKey, string key, double value)
    {
        var path = PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset")
            ?? throw new FileNotFoundException("DT_Balancing_Luminas");
        var ed = new DataTableEditor(path);
        if (key != donorKey) ed.CloneRow(donorKey, key);
        ed.Apply(new JObject { [key] = new JObject { ["FloatValue"] = value } }.ToString());
        ed.Save(path);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Detonating Mark — DeathBomb with a Marked-at-death gate
    // ─────────────────────────────────────────────────────────────────────

    private static void PatchDetonatingMark(UAsset asset, Pictos15Support.PictoSpec spec)
    {
        SetAsset(asset);
        Pictos15Support.SetCdoText(asset, spec.DisplayName, spec.Description);
        var fn = Pictos15Support.FindUbergraph(asset)
            ?? throw new InvalidDataException("[batch04] " + spec.Id + ": ubergraph missing");

        var markedCls = EnsureBlueprintClass(asset, MarkedPkg, MarkedCls);
        var statsCls = EnsureBlueprintClass(asset, StatsPkg, StatsCls);
        var actorCls = EnsureBlueprintClass(asset, ActorPkg, ActorCls);
        var buffInstCls = EnsureBlueprintClass(asset, BuffInstancePkg, BuffInstanceCls);
        var charDataCls = EnsureBlueprintClass(asset,
            "/Game/Gameplay/CharacterData/BP_CharacterData", "BP_CharacterData_C");

        var markedLocal = AddLocal(asset, fn, "E33MarkedAtDeath", "bool");
        var charDataLocal = AddLocal(asset, fn, "E33DetonatingCharData", "object", charDataCls);
        var multiplierLocal = AddLocal(asset, fn, "E33DetonatingMultiplier", "double");
        var eventChar = LocalPtr(asset, fn, "K2Node_CustomEvent_Character");

        // K2Node_CustomEvent_Character.AC_jRPG_CharacterStats.BattleBuffComponent.HasBuffOfClass(Marked)
        var actorStatsPtr = MemberPtr(asset, "AC_jRPG_CharacterStats", actorCls);
        var actorStats = PropRead(LVar(eventChar), actorStatsPtr);
        var buffCompPtr = MemberPtr(asset, "BattleBuffComponent", statsCls);
        var buffComp = PropRead(actorStats, buffCompPtr);
        var hasMarked = new EX_Context
        {
            ObjectExpression = buffComp,
            RValuePointer = markedLocal,
            ContextExpression = LVF(asset, "HasBuffOfClass", new EX_ObjectConst { Value = markedCls }),
        };
        var setMarked = new EX_LetBool
        {
            VariableExpression = LVar(markedLocal),
            AssignmentExpression = hasMarked,
        };
        var requireMarked = new EX_PopExecutionFlowIfNot { BooleanExpression = LVar(markedLocal) };

        var stmts = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("[batch04] " + spec.Id + ": ubergraph bytecode missing");
        int isIdx = stmts.FindIndex(s => s is EX_LocalVirtualFunction lv
            && lv.VirtualFunctionName.ToString() == "IsBuffTarget");
        if (isIdx < 0 || isIdx + 1 >= stmts.Count || stmts[isIdx + 1] is not EX_PopExecutionFlowIfNot)
            throw new InvalidDataException("[batch04] " + spec.Id + ": IsBuffTarget gate shape changed");

        int insertIdx = isIdx + 2;
        var oldStarts = PartyFiveKit.StatementStarts(asset, stmts);
        var inserted = new KismetExpression[] { setMarked, requireMarked };
        uint insertedSize = (uint)inserted.Sum(x => x.GetSize(asset));
        uint oldInsertOffset = oldStarts[insertIdx];
        stmts.InsertRange(insertIdx, inserted);
        fn.ScriptBytecode = stmts.ToArray();
        PartyFiveKit.RemapOffsetsForInsertion(asset, fn, oldStarts, insertIdx, insertedSize, inserted.Length);
        // Event thunks (ActivateBuff/DeathbombOnDeath) carry absolute ubergraph entry
        // offsets as EX_IntConst arguments to ExecuteUbergraph. RemapOffsetsForInsertion
        // only rewrites flow offsets inside the ubergraph, so rebase every thunk entry
        // at/after the insertion point by the inserted byte delta.
        RebaseThunkEntries(asset, fn, oldInsertOffset, insertedSize);
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);

        // Scale the death bomb by the wearer's character level / 5.
        // The donor reads DeathBombPhysical_FinalDamageMultiplier from DT_Balancing_Luminas;
        // that row is retargeted to DetonatingMark_LevelDivisor = 5.0, and the
        // MakeDamageBuilder final multiplier argument is replaced with the computed local.
        int rowReadIdx = stmts.FindIndex(s => s is EX_Context c
            && c.ContextExpression is EX_FinalFunction ff
            && ImportObjName(asset, ff.StackNode) == "GetDataTableRowFromName");
        if (rowReadIdx < 0)
            throw new InvalidDataException("[batch04] " + spec.Id + ": balancing row lookup missing");

        EX_LocalVirtualFunction? makeBuilder = null;
        foreach (var st in stmts)
        {
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_LocalVirtualFunction lv
                    && lv.VirtualFunctionName.ToString() == "MakeDamageBuilder")
                    makeBuilder = lv;
            });
            if (makeBuilder is not null) break;
        }
        if (makeBuilder?.Parameters is not { Length: 8 } mdbParams)
            throw new InvalidDataException("[batch04] " + spec.Id + ": MakeDamageBuilder call shape unexpected");

        // Capture statement starts before replacing MakeDamageBuilder's multiplier
        // argument (the replacement changes that statement's byte size) and before
        // inserting the level computation statements after the row lookup.
        int insertIdx2 = rowReadIdx + 1;
        var oldStarts2 = PartyFiveKit.StatementStarts(asset, stmts);
        var divisorExpr = MayhemFixKit.CloneKismet(mdbParams[2]);
        mdbParams[2] = LVar(multiplierLocal);

        var currentLevelPtr = MemberPtr(asset, "CurrentLevel", charDataCls);
        var currentLevelRead = PropRead(LVar(charDataLocal), currentLevelPtr);
        var convIntToDouble = LuneSkillsKit.EnsureKismetMathFn(asset, "Conv_IntToDouble");
        var divideDouble = LuneSkillsKit.EnsureKismetMathFn(asset, "Divide_DoubleDouble");
        var levelAsDouble = new EX_CallMath
        {
            StackNode = convIntToDouble,
            Parameters = new KismetExpression[] { currentLevelRead },
        };
        var multiplierExpr = new EX_CallMath
        {
            StackNode = divideDouble,
            Parameters = new KismetExpression[] { levelAsDouble, divisorExpr },
        };
        var computeMultiplier = LetDouble(multiplierLocal, multiplierExpr);
        var getCharData = new EX_Context
        {
            ObjectExpression = new EX_InstanceVariable
            {
                Variable = MemberPtr(asset, "TargetCharacterStats", buffInstCls),
            },
            RValuePointer = EmptyPtr(),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetCharacterData"),
                Parameters = new KismetExpression[] { LVar(charDataLocal) },
            },
        };

        var extra = new KismetExpression[] { getCharData, computeMultiplier };
        uint extraSize = (uint)extra.Sum(x => x.GetSize(asset));
        stmts.InsertRange(insertIdx2, extra);
        fn.ScriptBytecode = stmts.ToArray();
        PartyFiveKit.RemapOffsetsForInsertion(asset, fn, oldStarts2, insertIdx2, extraSize, extra.Length);
        RemapThunkEntries(asset, fn, oldStarts2, insertIdx2, extra.Length);
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);

        foreach (var (_, entry) in FindThunkEntries(asset, fn))
        {
            var startsNow = PartyFiveKit.StatementStarts(asset, stmts);
            if (!startsNow.Contains((uint)entry.Value))
                throw new InvalidDataException($"[batch04] {spec.Id}: thunk entry {entry.Value} is not a statement start");
        }

        if (!asset.GetNameMapIndexList().Any(n => n?.Value == DetonatingLevelDivisorKey))
            throw new InvalidDataException("[batch04] " + spec.Id + ": level-divisor key replacement failed");
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Withering Mark — cloned turn-end passive (FirstHitApplyMark donor)
    // ─────────────────────────────────────────────────────────────────────

    private static void PatchWitheringMark(UAsset asset, Pictos15Support.PictoSpec spec, bool includeBosses)
    {
        SetAsset(asset);
        Pictos15Support.SetCdoText(asset, spec.DisplayName, spec.Description);
        var fn = Pictos15Support.FindUbergraph(asset)
            ?? throw new InvalidDataException("[batch04] " + spec.Id + ": ubergraph missing");

        var statsCls = EnsureBlueprintClass(asset, StatsPkg, StatsCls);
        var actorCls = EnsureBlueprintClass(asset, ActorPkg, ActorCls);
        var bmCls = EnsureBlueprintClass(asset, BattleManagerPkg, BattleManagerCls);
        var damageBuilderCls = EnsureBlueprintClass(asset, DamageBuilderPkg, DamageBuilderCls);
        var damagesCls = EnsureBlueprintClass(asset, DamagesPkg, DamagesCls);
        var buffInstCls = EnsureBlueprintClass(asset, BuffInstancePkg, BuffInstanceCls);
        var markedCls = EnsureBlueprintClass(asset, MarkedPkg, MarkedCls);
        var archetypeCls = EnsureBlueprintClass(asset, ArchetypeClassPkg, ArchetypeCls);
        var damageSourceCls = EnsureBlueprintClass(asset, DamageSourcePkg, DamageSourceCls);
        EnsureBlueprintClass(asset, BattleHelpersPkg, BattleHelpersCls);
        EnsureBlueprintClass(asset, CustomLibPkg, CustomLibCls);

        var customLibCdo = EnsureCdoImport(asset, CustomLibPkg, CustomLibCls, "Default__FL_jRPG_CustomFunctionLibrary_C");
        var helpersCdo = EnsureCdoImport(asset, BattleHelpersPkg, BattleHelpersCls, "Default__FL_BattleHelpers_C");
        var arrayCdo = EnsureArrayLibraryCdo(asset);
        var arrayGet = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetArrayLibrary", "Array_Get");
        var arrayLength = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetArrayLibrary", "Array_Length");

        var addInt = LuneSkillsKit.EnsureKismetMathFn(asset, "Add_IntInt");
        var lessInt = LuneSkillsKit.EnsureKismetMathFn(asset, "Less_IntInt");

        var bmLocal = AddLocal(asset, fn, "E33Bm", "object", bmCls);
        var itemLocal = AddLocal(asset, fn, "E33EnemyItem", "object", actorCls);
        var statsLocal = AddLocal(asset, fn, "E33EnemyStats", "object", statsCls);
        var archLocal = AddLocal(asset, fn, "E33Arch", "object", archetypeCls);
        var idxLocal = AddLocal(asset, fn, "E33Idx", "int");
        var lenLocal = AddLocal(asset, fn, "E33Len", "int");
        var builderLocal = AddLocal(asset, fn, "E33Builder", "object", damageBuilderCls);
        var battleDamagesLocal = AddLocal(asset, fn, "E33BattleDamages", "object", damagesCls);
        var hasHitLocal = AddLocal(asset, fn, "E33HasHit", "bool");
        var condLocal = AddLocal(asset, fn, "E33Cond", "bool");
        var deadLocal = AddLocal(asset, fn, "E33Dead", "bool");
        var markedLocal = AddLocal(asset, fn, "E33Marked", "bool");
        var isBossLocal = AddLocal(asset, fn, "E33IsBoss", "bool");
        var bossCmpLocal = AddLocal(asset, fn, "E33BossCmp", "bool");

        var bmEnemiesPtr = MemberPtr(asset, "Enemies", bmCls);
        var actorStatsPtr = MemberPtr(asset, "AC_jRPG_CharacterStats", actorCls);
        var buffCompPtr = MemberPtr(asset, "BattleBuffComponent", statsCls);
        var targetStatsPtr = MemberPtr(asset, "TargetCharacterStats", buffInstCls);

        var g = new Graph(asset, fn, "WitheringMark_" + spec.Id);
        g.Add(new EX_ComputedJump { CodeOffsetExpression = LVar(LocalPtr(asset, fn, "EntryPoint")) });
        int entryIdx = g.Count;

        // BM = GetBattleManager(Self)
        g.Add(new EX_LetObj
        {
            VariableExpression = LVar(bmLocal),
            AssignmentExpression = CallCdoRet(customLibCdo, bmLocal, "GetBattleManager", new EX_Self()),
        });
        // idx = 0
        g.Add(LetInt(idxLocal, new EX_IntConst { Value = 0 }));
        g.Mark("loop");
        // len = Array_Length(BM.Enemies)
        g.Add(LetInt(lenLocal, new EX_Context
        {
            ObjectExpression = new EX_ObjectConst { Value = arrayCdo },
            RValuePointer = lenLocal,
            ContextExpression = new EX_FinalFunction
            {
                StackNode = arrayLength,
                Parameters = new KismetExpression[] { PropRead(LVar(bmLocal), bmEnemiesPtr) },
            },
        }));
        // cond = idx < len
        g.Add(LetBool(condLocal, CM(lessInt, LVar(idxLocal), LVar(lenLocal))));
        g.JumpIfNot(LVar(condLocal), "done");

        // item = Array_Get(BM.Enemies, idx, out item)
        g.Add(new EX_Context
        {
            ObjectExpression = new EX_ObjectConst { Value = arrayCdo },
            RValuePointer = EmptyPtr(),
            ContextExpression = new EX_FinalFunction
            {
                StackNode = arrayGet,
                Parameters = new KismetExpression[]
                {
                    PropRead(LVar(bmLocal), bmEnemiesPtr),
                    LVar(idxLocal),
                    LVar(itemLocal),
                },
            },
        });
        // stats = item.AC_jRPG_CharacterStats
        g.Add(new EX_LetObj
        {
            VariableExpression = LVar(statsLocal),
            AssignmentExpression = PropRead(LVar(itemLocal), actorStatsPtr),
        });
        // dead = stats.IsDead()
        g.Add(LetBool(deadLocal, CallRet(statsLocal, deadLocal, "IsDead")));
        g.JumpIfNot(LVar(deadLocal), "alive");
        g.Jump("next");
        g.Mark("alive");
        // marked = stats.BattleBuffComponent.HasBuffOfClass(Marked)
        g.Add(LetBool(markedLocal, HasBuffOfClass(asset, PropRead(LVar(statsLocal), buffCompPtr), markedLocal, markedCls)));
        g.JumpIfNot(LVar(markedLocal), "next");

        if (!includeBosses)
        {
            EmitBossCheck(g, asset, statsLocal, archLocal, isBossLocal, bossCmpLocal, archetypeCls);
            // If boss (isBoss true), skip. JumpIfNot isBoss -> notBoss; else Jump next.
            g.JumpIfNot(LVar(isBossLocal), "notBoss");
            g.Jump("next");
            g.Mark("notBoss");
        }

        // builder = FL_BattleHelpers.MakeDamageBuilder(stats, Void, 1, 0, Cast(TargetCharacterStats), Lumina, id, Self)
        // Break-bar multiplier is 0.0: the turn-end tick must only deal damage, never fill Break.
        // DamageReason 6 = Lumina (picto-sourced), so when DamageCapKit caps are active a
        // MaxHP tick above the Lumina cap can be clamped; the builder itself applies the
        // exact fraction via AddStraightDamageAsMaxHPPercent(fraction, true, false, id).
        // Tier II is intentionally 1/3 of a percent (0.33333333333% = 0.0033333333333).
        double fraction = spec.Id == "WitheringMark2" ? 0.0033333333333 : 0.01;
        var castSource = new EX_ObjToInterfaceCast
        {
            ClassPtr = damageSourceCls,
            Target = new EX_InstanceVariable { Variable = targetStatsPtr },
        };
        g.Add(new EX_LetObj
        {
            VariableExpression = LVar(builderLocal),
            AssignmentExpression = CallCdoRet(helpersCdo, builderLocal, "MakeDamageBuilder",
                LVar(statsLocal),
                new EX_ByteConst { Value = 7 },
                new EX_DoubleConst { Value = 1.0 },
                new EX_DoubleConst { Value = 0.0 },
                castSource,
                new EX_ByteConst { Value = 6 },
                new EX_StringConst { Value = spec.Id },
                new EX_Self()),
        });
        // builder.AddStraightDamageAsMaxHPPercent(fraction, true, false, id)
        g.Add(CallVoid(LVar(builderLocal), "AddStraightDamageAsMaxHPPercent",
            new EX_DoubleConst { Value = fraction }, new EX_True(), new EX_False(),
            new EX_StringConst { Value = spec.Id }));
        // builder.DealDamages(out hasHit, out battleDamages)
        g.Add(CallVoid(LVar(builderLocal), "DealDamages", LVar(hasHitLocal), LVar(battleDamagesLocal)));

        g.Mark("next");
        // idx = idx + 1
        g.Add(LetInt(idxLocal, CM(addInt, LVar(idxLocal), new EX_IntConst { Value = 1 })));
        g.Jump("loop");

        g.Mark("done");
        int doneIdx = g.Count;
        g.Add(new EX_Return { ReturnExpression = new EX_Nothing() });
        g.Add(new EX_EndOfScript());

        var (entryOff, doneOff) = g.Finish(entryIdx, "done");

        // ApplyOnTurnEnd -> our turn-end handler; OnCharacterReceivedDamages -> safe no-op return.
        UpdateEventThunk(asset, "ApplyOnTurnEnd", entryOff);
        UpdateEventThunk(asset, "OnCharacterReceivedDamages", doneOff);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Fracture Mark — cloned on-break passive (MarkOnBreak donor)
    // ─────────────────────────────────────────────────────────────────────

    private static void PatchFractureMark(UAsset asset, Pictos15Support.PictoSpec spec, bool includeBosses)
    {
        SetAsset(asset);
        Pictos15Support.SetCdoText(asset, spec.DisplayName, spec.Description);
        var oldFn = Pictos15Support.FindUbergraph(asset)
            ?? throw new InvalidDataException("[batch04] " + spec.Id + ": ubergraph missing");
        var oldCode = oldFn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("[batch04] " + spec.Id + ": ubergraph bytecode missing");
        if (oldCode.Count < 9)
            throw new InvalidDataException("[batch04] " + spec.Id + ": donor ubergraph unexpectedly short");

        var statsCls = EnsureBlueprintClass(asset, StatsPkg, StatsCls);
        var actorCls = EnsureBlueprintClass(asset, ActorPkg, ActorCls);
        var bmCls = EnsureBlueprintClass(asset, BattleManagerPkg, BattleManagerCls);
        var markedCls = EnsureBlueprintClass(asset, MarkedPkg, MarkedCls);
        var stunCls = EnsureBlueprintClass(asset, StunPkg, StunCls);
        var archetypeCls = EnsureBlueprintClass(asset, ArchetypeClassPkg, ArchetypeCls);
        var buffInstCls = EnsureBlueprintClass(asset, BuffInstancePkg, BuffInstanceCls);
        EnsureBlueprintClass(asset, BattleHelpersPkg, BattleHelpersCls);
        EnsureBlueprintClass(asset, CustomLibPkg, CustomLibCls);

        var customLibCdo = EnsureCdoImport(asset, CustomLibPkg, CustomLibCls, "Default__FL_jRPG_CustomFunctionLibrary_C");
        var arrayCdo = EnsureArrayLibraryCdo(asset);
        var arrayGet = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetArrayLibrary", "Array_Get");
        var arrayLength = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetArrayLibrary", "Array_Length");
        var setIntProp = GameplayTweaksKit.EnsureEngineFunction(asset, "KismetSystemLibrary", "SetIntPropertyByName");
        var addInt = LuneSkillsKit.EnsureKismetMathFn(asset, "Add_IntInt");
        var lessInt = LuneSkillsKit.EnsureKismetMathFn(asset, "Less_IntInt");
        var eqObj = LuneSkillsKit.EnsureKismetMathFn(asset, "EqualEqual_ObjectObject");
        var eqInt = LuneSkillsKit.EnsureKismetMathFn(asset, "EqualEqual_IntInt");
        var boolOr = LuneSkillsKit.EnsureKismetMathFn(asset, "BooleanOR");

        var bmLocal = AddLocal(asset, oldFn, "E33Bm", "object", bmCls);
        var itemLocal = AddLocal(asset, oldFn, "E33EnemyItem", "object", actorCls);
        var statsLocal = AddLocal(asset, oldFn, "E33EnemyStats", "object", statsCls);
        var archLocal = AddLocal(asset, oldFn, "E33Arch", "object", archetypeCls);
        var idxLocal = AddLocal(asset, oldFn, "E33Idx", "int");
        var lenLocal = AddLocal(asset, oldFn, "E33Len", "int");
        var condLocal = AddLocal(asset, oldFn, "E33Cond", "bool");
        var deadLocal = AddLocal(asset, oldFn, "E33Dead", "bool");
        var markedLocal = AddLocal(asset, oldFn, "E33TargetMarked", "bool");
        var stunnedLocal = AddLocal(asset, oldFn, "E33Stunned", "bool");
        var isBossLocal = AddLocal(asset, oldFn, "E33IsBoss", "bool");
        var bossCmpLocal = AddLocal(asset, oldFn, "E33BossCmp", "bool");
        var sameTargetLocal = AddLocal(asset, oldFn, "E33SameTarget", "bool");
        var guardValLocal = AddLocal(asset, oldFn, "E33GuardVal", "int");
        var guardIdleLocal = AddLocal(asset, oldFn, "E33GuardIdle", "bool");
        var breakSuccessLocal = AddLocal(asset, oldFn, "E33BreakSuccess", "bool");

        var bmEnemiesPtr = MemberPtr(asset, "Enemies", bmCls);
        var actorStatsPtr = MemberPtr(asset, "AC_jRPG_CharacterStats", actorCls);
        var buffCompPtr = MemberPtr(asset, "BattleBuffComponent", statsCls);
        var targetStatsPtr = MemberPtr(asset, "TargetCharacterStats", buffInstCls);

        var targetLocal = LocalPtr(asset, oldFn, "CallFunc_GetTargetCharacter_TargetCharacter");
        var sourceLocal = LocalPtr(asset, oldFn, "CallFunc_GetSourceCharacter_SourceCharacter");

        KismetExpression SetStackCount(int v) => CM(setIntProp, new EX_Self(),
            new EX_NameConst { Value = FName.FromString(asset, "StackCount") },
            new EX_IntConst { Value = v });

        // Keep the donor's validation statements (entry jump, source==wearer, Stun added) and target fetch.
        var g = new Graph(asset, oldFn, "FractureMark_" + spec.Id);
        g.Add(MayhemFixKit.CloneKismet(oldCode[0])); // EntryPoint dispatch
        int entryIdx = g.Count;

        // Re-entrancy guard: StackCount 1 = idle, 2 = spreading Break. Nested
        // ProcessAddBuffAction(Stun) calls caused by our own spread Break return
        // without resetting the guard, preventing Marked->Marked ping-pong.
        g.Add(CallVoid(new EX_Self(), "GetStackCount", LVar(guardValLocal)));
        g.Add(LetBool(guardIdleLocal, CM(eqInt, LVar(guardValLocal), new EX_IntConst { Value = 1 })));
        g.JumpIfNot(LVar(guardIdleLocal), "plainReturn");

        // stmts 1..6: source/IsBuffTarget, jump-if-not, GetObjectClass(BuffInstance), EqualEqual(Stun), jump-if-not
        for (int i = 1; i <= 6; i++) g.Add(MayhemFixKit.CloneKismet(oldCode[i]));
        // stmt 8: target = BuffAddAction.GetTargetCharacter()
        g.Add(MayhemFixKit.CloneKismet(oldCode[8]));

        // Retarget donor's early jump-if-not exits to our plain return label.
        foreach (var st in g.Code)
            if (st is EX_JumpIfNot jn && jn.CodeOffset == 382) g.FixJump(jn, "plainReturn");

        // target must be Marked.
        // Known timing limitation: this read happens in ProcessAddBuffAction(Stun), i.e.
        // the break's Stun application. On multi-hit/delayed breaks where the triggering
        // hit consumes BP_BattleBuff_Marked before Stun is added, the target can already
        // be unmarked and Fracture Mark will not fire. Pre-consumption tracking would need
        // an additional ProcessDealtRawDamages event on this class (new function export),
        // which is deliberately avoided to keep the clone structurally safe.
        g.Add(LetBool(markedLocal, HasBuffOfClass(asset, PropRead(LVar(targetLocal), buffCompPtr), markedLocal, markedCls)));
        g.JumpIfNot(LVar(markedLocal), "plainReturn");

        // mark guard active for the whole synchronous spread loop
        g.Add(SetStackCount(2));

        // BM = GetBattleManager(Self)
        g.Add(new EX_LetObj
        {
            VariableExpression = LVar(bmLocal),
            AssignmentExpression = CallCdoRet(customLibCdo, bmLocal, "GetBattleManager", new EX_Self()),
        });
        // idx = 0
        g.Add(LetInt(idxLocal, new EX_IntConst { Value = 0 }));
        g.Mark("loop");
        // len = Array_Length(BM.Enemies)
        g.Add(LetInt(lenLocal, new EX_Context
        {
            ObjectExpression = new EX_ObjectConst { Value = arrayCdo },
            RValuePointer = lenLocal,
            ContextExpression = new EX_FinalFunction
            {
                StackNode = arrayLength,
                Parameters = new KismetExpression[] { PropRead(LVar(bmLocal), bmEnemiesPtr) },
            },
        }));
        g.Add(LetBool(condLocal, CM(lessInt, LVar(idxLocal), LVar(lenLocal))));
        g.JumpIfNot(LVar(condLocal), "done");
        // item = Array_Get(BM.Enemies, idx, out item)
        g.Add(new EX_Context
        {
            ObjectExpression = new EX_ObjectConst { Value = arrayCdo },
            RValuePointer = EmptyPtr(),
            ContextExpression = new EX_FinalFunction
            {
                StackNode = arrayGet,
                Parameters = new KismetExpression[]
                {
                    PropRead(LVar(bmLocal), bmEnemiesPtr),
                    LVar(idxLocal),
                    LVar(itemLocal),
                },
            },
        });
        // stats = item.AC_jRPG_CharacterStats
        g.Add(new EX_LetObj
        {
            VariableExpression = LVar(statsLocal),
            AssignmentExpression = PropRead(LVar(itemLocal), actorStatsPtr),
        });
        // skip initial broken target: sameTarget = (stats == target)
        g.Add(LetBool(sameTargetLocal, CM(eqObj, LVar(statsLocal), LVar(targetLocal))));
        g.JumpIfNot(LVar(sameTargetLocal), "notTarget");
        g.Jump("next");
        g.Mark("notTarget");
        // skip dead
        g.Add(LetBool(deadLocal, CallRet(statsLocal, deadLocal, "IsDead")));
        g.JumpIfNot(LVar(deadLocal), "alive");
        g.Jump("next");
        g.Mark("alive");
        // skip already Stunned/broken targets
        g.Add(LetBool(stunnedLocal, HasBuffOfClass(asset, PropRead(LVar(statsLocal), buffCompPtr), stunnedLocal, stunCls)));
        g.JumpIfNot(LVar(stunnedLocal), "notStunned");
        g.Jump("next");
        g.Mark("notStunned");
        if (!includeBosses)
        {
            EmitBossCheck(g, asset, statsLocal, archLocal, isBossLocal, bossCmpLocal, archetypeCls);
            g.JumpIfNot(LVar(isBossLocal), "notBoss");
            g.Jump("next");
            g.Mark("notBoss");
        }
        // Fill the break bar, then run the real Break/Stun path using the breaker source.
        g.Add(CallVoid(LVar(statsLocal), "AddBreakBarDamagePercentage",
            new EX_DoubleConst { Value = 1.0 }, LVar(sourceLocal), new EX_StringConst { Value = spec.Id }));
        g.Add(CallVoid(LVar(statsLocal), "TryPerformBreakStun",
            LVar(sourceLocal), new EX_ByteConst { Value = 2 }, LVar(breakSuccessLocal)));

        g.Mark("next");
        g.Add(LetInt(idxLocal, CM(addInt, LVar(idxLocal), new EX_IntConst { Value = 1 })));
        g.Jump("loop");

        g.Mark("done");
        // restore guard before returning normally
        g.Add(SetStackCount(1));
        g.Mark("plainReturn");
        g.Add(new EX_Return { ReturnExpression = new EX_Nothing() });
        g.Add(new EX_EndOfScript());

        var (entryOff, _) = g.Finish(entryIdx, "plainReturn");
        PartyFiveKit.VerifyJumps(asset, oldFn);
        UpdateEventThunk(asset, "ProcessAddBuffAction", entryOff);
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Boss gate: GetArchetype() compared against boss archetype assets
    // ─────────────────────────────────────────────────────────────────────

    private static void EmitBossCheck(Graph g, UAsset asset, KismetPropertyPointer statsLocal,
        KismetPropertyPointer archLocal, KismetPropertyPointer isBossLocal,
        KismetPropertyPointer cmpLocal, FPackageIndex archetypeClass)
    {
        var eqObj = LuneSkillsKit.EnsureKismetMathFn(asset, "EqualEqual_ObjectObject");
        var boolOr = LuneSkillsKit.EnsureKismetMathFn(asset, "BooleanOR");

        // stats.GetArchetype(out arch)
        g.Add(CallVoid(LVar(statsLocal), "GetArchetype", new KismetExpression[] { LVar(archLocal) }));

        var bossImports = new List<FPackageIndex>();
        foreach (var name in BossArchetypes)
            bossImports.Add(LuneSkillsKit.EnsureObjectImport(asset,
                ArchetypeContent + name, name, ArchetypeCls, ArchetypeClassPkg));

        g.Add(LetBool(isBossLocal, CM(eqObj, LVar(archLocal), new EX_ObjectConst { Value = bossImports[0] })));
        for (int i = 1; i < bossImports.Count; i++)
        {
            g.Add(LetBool(cmpLocal, CM(eqObj, LVar(archLocal), new EX_ObjectConst { Value = bossImports[i] })));
            g.Add(LetBool(isBossLocal, CM(boolOr, LVar(isBossLocal), LVar(cmpLocal))));
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Bytecode / asset helpers
    // ─────────────────────────────────────────────────────────────────────

    private sealed class Graph
    {
        private readonly UAsset _asset;
        private readonly FunctionExport _fn;
        private readonly string _tag;
        private readonly Dictionary<string, int> _labels = new(StringComparer.Ordinal);
        private readonly List<(KismetExpression jump, string label)> _fixups = new();
        public readonly List<KismetExpression> Code = new();

        public Graph(UAsset asset, FunctionExport fn, string tag)
        {
            _asset = asset;
            _fn = fn;
            _tag = tag;
        }

        public int Count => Code.Count;
        public void Add(KismetExpression e) => Code.Add(e);
        public void Mark(string label) => _labels[label] = Code.Count;
        public void Jump(string label)
        {
            var j = new EX_Jump { CodeOffset = 0 };
            _fixups.Add((j, label));
            Code.Add(j);
        }
        public void JumpIfNot(KismetExpression cond, string label)
        {
            var j = new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = cond };
            _fixups.Add((j, label));
            Code.Add(j);
        }
        public void FixJump(KismetExpression jump, string label) => _fixups.Add((jump, label));

        public (uint EntryOffset, uint DoneOffset) Finish(int entryIdx, string doneLabel)
        {
            _fn.ScriptBytecode = Code.ToArray();
            var starts = PartyFiveKit.StatementStarts(_asset, Code);
            foreach (var (jump, label) in _fixups)
            {
                if (!_labels.TryGetValue(label, out int idx))
                    throw new InvalidDataException($"[batch04] {_tag}: missing label {label}");
                uint off = starts[idx];
                switch (jump)
                {
                    case EX_Jump j: j.CodeOffset = off; break;
                    case EX_JumpIfNot jn: jn.CodeOffset = off; break;
                }
            }
            MayhemFixKit.RecalcContextSkips(_asset, _fn);
            PartyFiveKit.VerifyJumps(_asset, _fn);
            uint entryOff = starts[entryIdx];
            uint doneOff = starts[_labels[doneLabel]];
            return (entryOff, doneOff);
        }
    }

    private static void UpdateEventThunk(UAsset asset, string functionName, uint entryOffset)
    {
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == functionName)
            ?? throw new InvalidDataException("[batch04] event thunk missing: " + functionName);
        EX_IntConst? entry = null;
        MayhemFixKit.Walk(fn.ScriptBytecode ?? Array.Empty<KismetExpression>(), e =>
        {
            if (entry is null && e is EX_IntConst ic) entry = ic;
        });
        if (entry is null)
            throw new InvalidDataException("[batch04] " + functionName + ": entry offset const missing");
        entry.Value = unchecked((int)entryOffset);
    }

    private static List<(FunctionExport Fn, EX_IntConst Entry)> FindThunkEntries(UAsset asset, FunctionExport uber)
    {
        var list = new List<(FunctionExport, EX_IntConst)>();
        foreach (var fn in asset.Exports.OfType<FunctionExport>())
        {
            if (ReferenceEquals(fn, uber)) continue;
            foreach (var st in fn.ScriptBytecode ?? Array.Empty<KismetExpression>())
            {
                if (st is EX_LocalFinalFunction lf && lf.Parameters is { Length: 1 } ps && ps[0] is EX_IntConst ic)
                    list.Add((fn, ic));
            }
        }
        return list;
    }

    private static void RebaseThunkEntries(UAsset asset, FunctionExport uber, uint oldInsertOffset, uint delta)
    {
        foreach (var (_, entry) in FindThunkEntries(asset, uber))
        {
            if (entry.Value >= 0 && (uint)entry.Value >= oldInsertOffset)
                entry.Value = unchecked((int)((uint)entry.Value + delta));
        }
    }

    private static void RemapThunkEntries(UAsset asset, FunctionExport uber,
        List<uint> oldStarts, int insertIdx, int insertedCount)
    {
        if (insertedCount <= 0) return;
        var curStarts = PartyFiveKit.StatementStarts(asset, uber.ScriptBytecode!);
        uint Map(uint target)
        {
            int idx = 0;
            for (int i = 0; i < oldStarts.Count; i++)
            {
                if (oldStarts[i] <= target) idx = i;
                else break;
            }
            uint rel = target - oldStarts[idx];
            int newIdx = idx < insertIdx ? idx : Math.Min(idx + insertedCount, curStarts.Count - 1);
            return curStarts[newIdx] + rel;
        }
        foreach (var (_, entry) in FindThunkEntries(asset, uber))
        {
            if (entry.Value >= 0) entry.Value = unchecked((int)Map((uint)entry.Value));
        }
    }

    private static string? PtrName(KismetPropertyPointer? p) =>
        p?.New?.Path is { Length: > 0 } path ? path[0].ToString() : null;

    private static bool IsLocalExpr(KismetExpression? e, string name) =>
        e is EX_LocalVariable lv && PtrName(lv.Variable) == name;

    private static bool IsLocalVariableExpr(KismetExpression? e, string name) =>
        e is EX_LocalVariable lv && PtrName(lv.Variable) == name;

    private static bool IsInstanceExpr(KismetExpression? e, string name) =>
        e is EX_InstanceVariable iv && PtrName(iv.Variable) == name;

    private static string ImportObjName(UAsset asset, FPackageIndex idx) =>
        idx.IsImport() ? asset.Imports[Math.Abs(idx.Index) - 1].ObjectName.ToString() : "";

    private static List<KismetExpression> FlatExpressions(IEnumerable<KismetExpression> roots)
    {
        var list = new List<KismetExpression>();
        MayhemFixKit.Walk(roots, list.Add);
        return list;
    }

    private static List<EX_Context> CallsNamed(IEnumerable<KismetExpression> exprs, string name) =>
        exprs.OfType<EX_Context>()
            .Where(c => c.ContextExpression is EX_LocalVirtualFunction lv
                && lv.VirtualFunctionName.ToString() == name)
            .ToList();

    private static bool IsBuffComponentReceiver(KismetExpression receiver, string rootLocal, bool viaActorStats)
    {
        if (receiver is not EX_Context c
            || !IsInstanceExpr(c.ContextExpression, "BattleBuffComponent")) return false;
        var inner = c.ObjectExpression;
        if (!viaActorStats) return IsLocalExpr(inner, rootLocal);
        if (inner is not EX_Context c2
            || !IsInstanceExpr(c2.ContextExpression, "AC_jRPG_CharacterStats")) return false;
        return IsLocalExpr(c2.ObjectExpression, rootLocal);
    }

    private static bool HasHasBuffCall(IEnumerable<KismetExpression> exprs, UAsset asset, string buffClass,
        Func<KismetExpression, bool> receiverCheck)
    {
        return exprs.OfType<EX_Context>().Any(c =>
            c.ContextExpression is EX_LocalVirtualFunction lv
            && lv.VirtualFunctionName.ToString() == "HasBuffOfClass"
            && lv.Parameters is { Length: 1 } ps
            && ps[0] is EX_ObjectConst oc
            && ImportObjName(asset, oc.Value) == buffClass
            && receiverCheck(c.ObjectExpression));
    }

    private static bool IsByteConst(KismetExpression? e, byte v) => e is EX_ByteConst b && b.Value == v;
    private static bool IsDoubleConst(KismetExpression? e, double v) => e is EX_DoubleConst d && Math.Abs(d.Value - v) < 1e-9;
    private static bool IsIntConst(KismetExpression? e, int v) => e is EX_IntConst i && i.Value == v;
    private static bool IsStringConst(KismetExpression? e, string v) => e is EX_StringConst s && s.Value == v;

    private static bool IsInterfaceCastOfTarget(KismetExpression? e, UAsset asset, string className)
    {
        return e is EX_ObjToInterfaceCast cast
            && ImportObjName(asset, cast.ClassPtr) == className
            && IsInstanceExpr(cast.Target, "TargetCharacterStats");
    }

    private static bool ContainsCallName(IEnumerable<KismetExpression> exprs, string name) =>
        exprs.OfType<EX_LocalVirtualFunction>().Any(lv => lv.VirtualFunctionName.ToString() == name)
        || exprs.OfType<EX_CallMath>().Any(cm => ImportObjName(CurrentAsset!, cm.StackNode) == name);

    private static KismetPropertyPointer EmptyPtr() => new(new FFieldPath());

    private static KismetPropertyPointer LocalPtr(UAsset asset, FunctionExport fn, string name) =>
        new(new FFieldPath(new[] { FName.FromString(asset, name) },
            FPackageIndex.FromExport(asset.Exports.IndexOf(fn))));

    private static KismetPropertyPointer MemberPtr(UAsset asset, string name, FPackageIndex ownerClass) =>
        new(new FFieldPath(new[] { FName.FromString(asset, name) }, ownerClass));

    private static EX_LocalVariable LVar(KismetPropertyPointer p) => new() { Variable = p };

    private static EX_Context PropRead(KismetExpression obj, KismetPropertyPointer propPtr) =>
        new()
        {
            ObjectExpression = obj,
            RValuePointer = propPtr,
            ContextExpression = new EX_InstanceVariable { Variable = propPtr },
        };

    private static EX_LocalVirtualFunction LVF(UAsset asset, string name, params KismetExpression[] ps) =>
        new() { VirtualFunctionName = FName.FromString(asset, name), Parameters = ps };

    private static EX_Context CallVoid(KismetExpression obj, string name, params KismetExpression[] ps) =>
        new()
        {
            ObjectExpression = obj,
            RValuePointer = EmptyPtr(),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(CurrentAsset!, name),
                Parameters = ps,
            },
        };

    // CallVoid needs an asset for FName; use a thread-static set by Graph operations.
    private static UAsset? CurrentAsset;

    private static EX_Context CallRet(KismetPropertyPointer objLocal, KismetPropertyPointer retLocal, string name,
        params KismetExpression[] ps) =>
        new()
        {
            ObjectExpression = LVar(objLocal),
            RValuePointer = retLocal,
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(CurrentAsset!, name),
                Parameters = ps,
            },
        };

    private static EX_Context CallCdoRet(FPackageIndex cdo, KismetPropertyPointer retLocal, string name,
        params KismetExpression[] ps) =>
        new()
        {
            ObjectExpression = new EX_ObjectConst { Value = cdo },
            RValuePointer = retLocal,
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(CurrentAsset!, name),
                Parameters = ps,
            },
        };

    private static EX_Context HasBuffOfClass(UAsset asset, KismetExpression buffComp, KismetPropertyPointer retLocal,
        FPackageIndex buffClass) =>
        new()
        {
            ObjectExpression = buffComp,
            RValuePointer = retLocal,
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "HasBuffOfClass"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = buffClass } },
            },
        };

    private static EX_LetBool LetBool(KismetPropertyPointer ptr, KismetExpression expr) =>
        new() { VariableExpression = LVar(ptr), AssignmentExpression = expr };

    private static EX_Let LetInt(KismetPropertyPointer ptr, KismetExpression expr) =>
        new() { Value = ptr, Variable = LVar(ptr), Expression = expr };

    private static EX_Let LetDouble(KismetPropertyPointer ptr, KismetExpression expr) =>
        new() { Value = ptr, Variable = LVar(ptr), Expression = expr };

    private static EX_CallMath CM(FPackageIndex fn, params KismetExpression[] ps) =>
        new() { StackNode = fn, Parameters = ps };

    private static FPackageIndex EnsureBlueprintClass(UAsset asset, string packagePath, string className)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == className && imp.ClassName.ToString() == "BlueprintGeneratedClass")
                return FPackageIndex.FromImport(i);
        }
        FPackageIndex? pkg = null;
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == packagePath && imp.ClassName.ToString() == "Package")
            {
                pkg = FPackageIndex.FromImport(i);
                break;
            }
        }
        pkg ??= asset.AddImport(new Import("/Script/CoreUObject", "Package",
            FPackageIndex.FromRawIndex(0), packagePath, false, asset));
        return asset.AddImport(new Import("/Script/Engine", "BlueprintGeneratedClass",
            pkg, className, false, asset));
    }

    private static FPackageIndex EnsureCdoImport(UAsset asset, string packagePath, string className, string cdoName)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
            if (asset.Imports[i].ObjectName.ToString() == cdoName)
                return FPackageIndex.FromImport(i);
        EnsureBlueprintClass(asset, packagePath, className);
        FPackageIndex? pkg = null;
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == packagePath && imp.ClassName.ToString() == "Package")
            {
                pkg = FPackageIndex.FromImport(i);
                break;
            }
        }
        pkg ??= asset.AddImport(new Import("/Script/CoreUObject", "Package",
            FPackageIndex.FromRawIndex(0), packagePath, false, asset));
        return asset.AddImport(new Import(packagePath, className, pkg, cdoName, false, asset));
    }

    private static FPackageIndex EnsureArrayLibraryCdo(UAsset asset)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
            if (asset.Imports[i].ObjectName.ToString() == "Default__KismetArrayLibrary")
                return FPackageIndex.FromImport(i);
        FPackageIndex? enginePkg = null;
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == "/Script/Engine" && imp.ClassName.ToString() == "Package")
            {
                enginePkg = FPackageIndex.FromImport(i);
                break;
            }
        }
        enginePkg ??= asset.AddImport(new Import("/Script/CoreUObject", "Package",
            FPackageIndex.FromRawIndex(0), "/Script/Engine", false, asset));
        return asset.AddImport(new Import("/Script/Engine", "KismetArrayLibrary",
            enginePkg, "Default__KismetArrayLibrary", false, asset));
    }

    private static KismetPropertyPointer AddLocal(UAsset asset, FunctionExport fn, string name, string kind,
        FPackageIndex? objectClass = null)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        if (!props.Any(p => p.Name.ToString() == name))
        {
            FProperty? tpl = props.FirstOrDefault(p => kind switch
            {
                "bool" => p is FBoolProperty,
                "int" => p is FGenericProperty g && g.SerializedType.ToString() == "IntProperty",
                "double" => p is FGenericProperty d && d.SerializedType.ToString() == "DoubleProperty",
                "object" => p is FObjectProperty && objectClass is null,
                _ => false,
            });
            if (tpl is null)
            {
                foreach (var f in asset.Exports.OfType<FunctionExport>())
                {
                    tpl = (f.LoadedProperties ?? Array.Empty<FProperty>()).FirstOrDefault(p => kind switch
                    {
                        "bool" => p is FBoolProperty,
                        "int" => p is FGenericProperty g && g.SerializedType.ToString() == "IntProperty",
                        "double" => p is FGenericProperty d && d.SerializedType.ToString() == "DoubleProperty",
                        "object" => p is FObjectProperty,
                        _ => false,
                    });
                    if (tpl is not null) break;
                }
            }
            FProperty prop;
            if (tpl is not null && (kind != "object" || tpl is FObjectProperty))
            {
                prop = (FProperty)ShallowClone(tpl);
                if (kind == "object" && prop is FObjectProperty op)
                    op.PropertyClass = objectClass ?? op.PropertyClass;
            }
            else
            {
                prop = kind switch
                {
                    "bool" => new FBoolProperty
                    {
                        SerializedType = FName.FromString(asset, "BoolProperty"),
                        ElementSize = 1, FieldSize = 1, ByteOffset = 0, ByteMask = 1, FieldMask = 255,
                        NativeBool = true,
                    },
                    "int" => new FGenericProperty
                    {
                        SerializedType = FName.FromString(asset, "IntProperty"), ElementSize = 4,
                    },
                    "double" => new FGenericProperty
                    {
                        SerializedType = FName.FromString(asset, "DoubleProperty"), ElementSize = 8,
                    },
                    "object" => new FObjectProperty
                    {
                        SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
                        PropertyClass = objectClass,
                    },
                    _ => throw new ArgumentException(kind),
                };
            }
            prop.Name = FName.FromString(asset, name);
            prop.PropertyFlags = EPropertyFlags.CPF_None;
            prop.RepIndex = 0;
            prop.ArrayDim = EArrayDim.TArray;
            props.Add(prop);
            fn.LoadedProperties = props.ToArray();
        }
        return LocalPtr(asset, fn, name);
    }

    private static object ShallowClone(object source) =>
        source.GetType().GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(source, null)!;

    // CurrentAsset is needed by CallVoid/CallRet/CallCdoRet; set around every patch in a simple
    // disposable scope so the helper signatures stay short.
    private static void SetAsset(UAsset asset) => CurrentAsset = asset;

    // Wrap all patch entry points with asset context.
    static Picto15Batch04Kit()
    {
        // no-op
    }

    public static void Verify(string modDir, Action<bool, string> check)
    {
        foreach (var spec in Specs)
        {
            var bpPath = Path.Combine(modDir, Pictos15Support.PassiveDir, "BP_LU_" + spec.Id + ".uasset");
            var daPath = Path.Combine(modDir, Pictos15Support.GearDir, "DA_GearPictos_" + spec.Id + ".uasset");
            check(File.Exists(bpPath), spec.Id + ": BP clone exists");
            check(File.Exists(daPath), spec.Id + ": gear DA clone exists");
            if (!File.Exists(bpPath)) continue;
            CurrentAsset = PictosCreateKit.OpenAsset(bpPath);
            var asset = CurrentAsset;
            var names = asset.GetNameMapIndexList().Select(n => n?.Value ?? "").ToHashSet(StringComparer.Ordinal);
            check(names.Contains("BP_LU_" + spec.Id + "_C"), spec.Id + ": class identity BP_LU_" + spec.Id + "_C");
            var uber = Pictos15Support.FindUbergraph(asset);
            check(uber?.ScriptBytecode is { Length: > 0 }, spec.Id + ": ubergraph has bytecode");
            if (uber?.ScriptBytecode is not { Length: > 0 }) continue;

            var stmts = uber.ScriptBytecode.ToList();
            var starts = PartyFiveKit.StatementStarts(asset, stmts);
            var startsSet = starts.ToHashSet();
            var exprs = FlatExpressions(uber.ScriptBytecode);

            // Every event thunk entry literal must land exactly on a ubergraph statement start.
            var thunks = FindThunkEntries(asset, uber);
            check(thunks.Count > 0, spec.Id + ": event thunk(s) found");
            check(thunks.Count > 0 && thunks.All(t => t.Entry.Value >= 0
                && startsSet.Contains((uint)t.Entry.Value)),
                spec.Id + ": every thunk entry lands on a ubergraph statement start");

            // All flow offsets must land on statement starts.
            try
            {
                PartyFiveKit.VerifyJumps(asset, uber);
                check(true, spec.Id + ": all jumps land on statement starts");
            }
            catch (Exception ex)
            {
                check(false, spec.Id + ": jump verification failed: " + ex.Message);
            }

            var bossConsts = exprs.OfType<EX_ObjectConst>()
                .Where(oc => oc.Value.IsImport())
                .Select(oc => ImportObjName(asset, oc.Value))
                .Where(n => n.StartsWith("BP_DataAsset_Archetype_", StringComparison.Ordinal))
                .ToHashSet(StringComparer.Ordinal);
            bool bossCoverage = spec.Id.EndsWith("1", StringComparison.Ordinal);
            // Only WitheringMark1 and FractureMark1 are Tier I rows with a boss gate.
            if (spec.Id.StartsWith("WitheringMark", StringComparison.Ordinal)
                || spec.Id.StartsWith("FractureMark", StringComparison.Ordinal))
            {
                if (bossCoverage)
                    check(BossArchetypes.All(bossConsts.Contains),
                        spec.Id + ": boss archetype gate covers all " + BossArchetypes.Length + " boss archetypes");
                else
                    check(bossConsts.Count == 0, spec.Id + ": Tier II has no boss gate");
            }

            if (spec.Id == DetonatingMarkId)
            {
                check(names.Contains(DetonatingLevelDivisorKey) && !names.Contains(DonorDeathBombKey),
                    spec.Id + ": level-divisor key retargeted to " + DetonatingLevelDivisorKey);
                check(exprs.OfType<EX_NameConst>().Any(n => n.Value.ToString() == DetonatingLevelDivisorKey),
                    spec.Id + ": graph carries level-divisor key NameConst");
                check(exprs.OfType<EX_Context>().Any(c =>
                    c.ContextExpression is EX_FinalFunction ff
                    && ImportObjName(asset, ff.StackNode) == "GetDataTableRowFromName"
                    && ff.Parameters.Length >= 2
                    && ff.Parameters[1] is EX_NameConst nc && nc.Value.ToString() == DetonatingLevelDivisorKey),
                    spec.Id + ": GetDataTableRowFromName reads level-divisor key");

                // Detonating Mark gate receiver: killed actor's AC_jRPG_CharacterStats.BattleBuffComponent.HasBuffOfClass(Marked)
                bool markedGate = HasHasBuffCall(exprs, asset, MarkedCls,
                    r => IsBuffComponentReceiver(r, "K2Node_CustomEvent_Character", viaActorStats: true));
                check(markedGate, spec.Id + ": Marked gate receiver is killed character BattleBuffComponent");

                int gateIdx = stmts.FindIndex(st => st is EX_LetBool lb && IsLocalExpr(lb.VariableExpression, "E33MarkedAtDeath"));
                bool gateOrder = gateIdx >= 2 && gateIdx + 2 < stmts.Count
                    && stmts[gateIdx - 2] is EX_LocalVirtualFunction isv && isv.VirtualFunctionName.ToString() == "IsBuffTarget"
                    && stmts[gateIdx - 1] is EX_PopExecutionFlowIfNot
                    && stmts[gateIdx] is EX_LetBool glb
                    && HasHasBuffCall(FlatExpressions(new[] { glb.AssignmentExpression }), asset, MarkedCls,
                        r => IsBuffComponentReceiver(r, "K2Node_CustomEvent_Character", viaActorStats: true))
                    && stmts[gateIdx + 1] is EX_PopExecutionFlowIfNot gp
                    && IsLocalExpr(gp.BooleanExpression, "E33MarkedAtDeath")
                    && stmts[gateIdx + 2] is EX_Jump gj && startsSet.Contains(gj.CodeOffset);
                // Ensure the post-gate Jump targets the DeathBomb enemy-loop setup (GetBattleManager).
                int loopSetupIdx = stmts.FindIndex(st => st is EX_LetObj lo
                    && lo.VariableExpression is EX_LocalVariable lv && PtrName(lv.Variable) == "CallFunc_GetBattleManager_ReturnValue");
                gateOrder = gateOrder && loopSetupIdx >= 0 && stmts[gateIdx + 2] is EX_Jump gj2
                    && gj2.CodeOffset == starts[loopSetupIdx];
                check(gateOrder, spec.Id + ": Marked gate precedes explosion loop entry");

                var mdbCalls = CallsNamed(exprs, "MakeDamageBuilder");
                check(mdbCalls.Count == 1, spec.Id + ": exactly one MakeDamageBuilder call");
                if (mdbCalls.Count == 1 && mdbCalls[0].ContextExpression is EX_LocalVirtualFunction mlv)
                {
                    var p = mlv.Parameters;
                    bool ok = p.Length == 8
                        && p[1] is EX_LocalVariable
                        && IsLocalExpr(p[2], "E33DetonatingMultiplier")
                        && IsDoubleConst(p[3], 1.0)
                        && p[4] is EX_LocalVariable
                        && IsByteConst(p[5], 6)
                        && p[6] is EX_StringConst
                        && p[7] is EX_Self;
                    check(ok, spec.Id + ": MakeDamageBuilder final multiplier uses Level / 5 local");
                }
                bool getLevelData = exprs.OfType<EX_Context>().Any(c =>
                    c.ContextExpression is EX_LocalVirtualFunction lv
                    && lv.VirtualFunctionName.ToString() == "GetCharacterData"
                    && lv.Parameters is { Length: 1 } gp && IsLocalExpr(gp[0], "E33DetonatingCharData"));
                check(getLevelData, spec.Id + ": GetCharacterData(out E33DetonatingCharData) present");
                check(exprs.OfType<EX_Context>().Any(c =>
                    c.ContextExpression is EX_InstanceVariable iv
                    && PtrName(iv.Variable) == "CurrentLevel"),
                    spec.Id + ": reads BP_CharacterData.CurrentLevel");
                check(ContainsCallName(exprs, "Conv_IntToDouble")
                    && ContainsCallName(exprs, "Divide_DoubleDouble"),
                    spec.Id + ": computes Level as double / level divisor");
                check(exprs.OfType<EX_Let>().Any(l =>
                    IsLocalExpr(l.Variable, "E33DetonatingMultiplier")
                    && l.Expression is EX_CallMath cm
                    && ImportObjName(asset, cm.StackNode) == "Divide_DoubleDouble"),
                    spec.Id + ": writes E33DetonatingMultiplier = Level / 5");
            }
            else if (spec.Id.StartsWith("WitheringMark", StringComparison.Ordinal))
            {
                check(!ContainsCallName(exprs, "GetMaxHP"), spec.Id + ": old GetMaxHP path removed");
                check(!ContainsCallName(exprs, "AddStraightDamageFlat"), spec.Id + ": old flat straight-damage path removed");
                check(HasHasBuffCall(exprs, asset, MarkedCls,
                    r => IsBuffComponentReceiver(r, "E33EnemyStats", viaActorStats: false)),
                    spec.Id + ": Marked check receiver is E33EnemyStats.BattleBuffComponent");
                check(exprs.OfType<EX_ObjectConst>().Any(oc => oc.Value.IsImport()
                    && ImportObjName(asset, oc.Value) == MarkedCls), spec.Id + ": Marked buff class referenced");

                var mdbCalls = CallsNamed(exprs, "MakeDamageBuilder");
                check(mdbCalls.Count == 1, spec.Id + ": exactly one MakeDamageBuilder call");
                if (mdbCalls.Count == 1 && mdbCalls[0].ContextExpression is EX_LocalVirtualFunction mlv)
                {
                    var p = mlv.Parameters;
                    bool ok = p.Length == 8
                        && IsLocalExpr(p[0], "E33EnemyStats")
                        && IsByteConst(p[1], 7)
                        && IsDoubleConst(p[2], 1.0)
                        && IsDoubleConst(p[3], 0.0)
                        && IsInterfaceCastOfTarget(p[4], asset, DamageSourceCls)
                        && IsByteConst(p[5], 6)
                        && IsStringConst(p[6], spec.Id)
                        && p[7] is EX_Self;
                    check(ok, spec.Id + ": exact MakeDamageBuilder params (target, byte7, 1.0, 0.0 breakbar, source, reason6, string, Self)");
                }

                var hpCalls = CallsNamed(exprs, "AddStraightDamageAsMaxHPPercent");
                check(hpCalls.Count == 1, spec.Id + ": exactly one AddStraightDamageAsMaxHPPercent call");
                double expectedFraction = spec.Id == "WitheringMark2" ? 0.0033333333333 : 0.01;
                if (hpCalls.Count == 1)
                {
                    var c = hpCalls[0];
                    var lv = (EX_LocalVirtualFunction)c.ContextExpression;
                    bool ok = IsLocalExpr(c.ObjectExpression, "E33Builder")
                        && lv.Parameters is { Length: 4 } pp
                        && IsDoubleConst(pp[0], expectedFraction)
                        && pp[1] is EX_True
                        && pp[2] is EX_False
                        && IsStringConst(pp[3], spec.Id);
                    check(ok, spec.Id + $": AddStraightDamageAsMaxHPPercent({expectedFraction}, true, false, id)");
                }

                var dealCalls = CallsNamed(exprs, "DealDamages");
                check(dealCalls.Count == 1 && dealCalls[0].ObjectExpression is EX_LocalVariable dlv
                    && PtrName(dlv.Variable) == "E33Builder"
                    && dealCalls[0].ContextExpression is EX_LocalVirtualFunction dlf
                    && dlf.Parameters is { Length: 2 } dp
                    && IsLocalExpr(dp[0], "E33HasHit")
                    && IsLocalExpr(dp[1], "E33BattleDamages"),
                    spec.Id + ": DealDamages called on builder with out locals");

                // Target loop actual structure and skip jumps.
                bool loopTarget = exprs.OfType<EX_FinalFunction>().Any(ff =>
                        ImportObjName(asset, ff.StackNode) == "Array_Get"
                        && ff.Parameters is { Length: 3 } ap
                        && IsLocalExpr(ap[2], "E33EnemyItem"))
                    && stmts.OfType<EX_LetObj>().Any(lo => IsLocalExpr(lo.VariableExpression, "E33EnemyStats")
                        && lo.AssignmentExpression is EX_Context pc
                        && IsInstanceExpr(pc.ContextExpression, "AC_jRPG_CharacterStats")
                        && IsLocalExpr(pc.ObjectExpression, "E33EnemyItem"));
                check(loopTarget, spec.Id + ": loop targets BattleManager.Enemies -> AC_jRPG_CharacterStats");

                int idxIncIdx = stmts.FindIndex(st => st is EX_Let l
                    && IsLocalVariableExpr(l.Variable, "E33Idx") && l.Expression is EX_CallMath);
                check(idxIncIdx > 0, spec.Id + ": loop index increment present");
                uint nextOffset = idxIncIdx > 0 ? starts[idxIncIdx] : uint.MaxValue;

                int deadIdx = stmts.FindIndex(st => st is EX_LetBool lb && IsLocalExpr(lb.VariableExpression, "E33Dead"));
                bool deadOk = deadIdx > 0 && deadIdx + 3 < stmts.Count
                    && stmts[deadIdx] is EX_LetBool dlb
                    && dlb.AssignmentExpression is EX_Context dc
                    && dc.ContextExpression is EX_LocalVirtualFunction dcall && dcall.VirtualFunctionName.ToString() == "IsDead"
                    && IsLocalExpr(dc.ObjectExpression, "E33EnemyStats")
                    && stmts[deadIdx + 1] is EX_JumpIfNot djn && IsLocalExpr(djn.BooleanExpression, "E33Dead")
                    && djn.CodeOffset == starts[deadIdx + 3]
                    && stmts[deadIdx + 2] is EX_Jump dj && dj.CodeOffset == nextOffset;
                check(deadOk, spec.Id + ": IsDead skip jump lands on loop-next");

                int markedIdx = stmts.FindIndex(st => st is EX_LetBool lb && IsLocalExpr(lb.VariableExpression, "E33Marked"));
                bool markedSkip = markedIdx > 0 && markedIdx + 1 < stmts.Count
                    && stmts[markedIdx + 1] is EX_JumpIfNot mjn
                    && IsLocalExpr(mjn.BooleanExpression, "E33Marked")
                    && mjn.CodeOffset == nextOffset;
                check(markedSkip, spec.Id + ": unmarked skip jump lands on loop-next");

                int condIdx = stmts.FindIndex(st => st is EX_LetBool lb && IsLocalExpr(lb.VariableExpression, "E33Cond"));
                check(condIdx > 0 && condIdx + 1 < stmts.Count
                    && stmts[condIdx + 1] is EX_JumpIfNot cjn
                    && IsLocalExpr(cjn.BooleanExpression, "E33Cond")
                    && cjn.CodeOffset == starts[stmts.Count - 2],
                    spec.Id + ": loop end condition jumps to return");

                if (spec.Id == "WitheringMark1")
                {
                    int bossJumpIdx = stmts.FindIndex(st => st is EX_JumpIfNot jn
                        && IsLocalExpr(jn.BooleanExpression, "E33IsBoss"));
                    check(bossJumpIdx > 0 && bossJumpIdx + 2 < stmts.Count
                        && stmts[bossJumpIdx] is EX_JumpIfNot bjn
                        && bjn.CodeOffset == starts[bossJumpIdx + 2]
                        && stmts[bossJumpIdx + 1] is EX_Jump bj
                        && bj.CodeOffset == nextOffset
                        && exprs.OfType<EX_LocalVirtualFunction>().Any(lv => lv.VirtualFunctionName.ToString() == "GetArchetype"),
                        spec.Id + ": boss skip jump lands on loop-next (GetArchetype gate)");
                }
                else
                {
                    check(!exprs.OfType<EX_LocalVariable>().Any(lv => PtrName(lv.Variable) == "E33IsBoss")
                        && !exprs.OfType<EX_LocalVirtualFunction>().Any(lv => lv.VirtualFunctionName.ToString() == "GetArchetype"),
                        spec.Id + ": Tier II has no boss gate code");
                }
            }
            else if (spec.Id.StartsWith("FractureMark", StringComparison.Ordinal))
            {
                check(HasHasBuffCall(exprs, asset, MarkedCls,
                    r => IsBuffComponentReceiver(r, "CallFunc_GetTargetCharacter_TargetCharacter", viaActorStats: false)),
                    spec.Id + ": target Marked check uses BuffAddAction target BattleBuffComponent");
                check(HasHasBuffCall(exprs, asset, StunCls,
                    r => IsBuffComponentReceiver(r, "E33EnemyStats", viaActorStats: false)),
                    spec.Id + ": already-Stunned check uses enemy BattleBuffComponent");
                check(exprs.OfType<EX_ObjectConst>().Any(oc => oc.Value.IsImport()
                    && ImportObjName(asset, oc.Value) == StunCls), spec.Id + ": Stun buff class referenced");
                check(ContainsCallName(exprs, "GetObjectClass")
                    && exprs.OfType<EX_CallMath>().Any(cm => ImportObjName(asset, cm.StackNode) == "EqualEqual_ClassClass"),
                    spec.Id + ": break trigger still gates on Stun class add");

                var addBreakCalls = CallsNamed(exprs, "AddBreakBarDamagePercentage");
                check(addBreakCalls.Count == 1, spec.Id + ": exactly one AddBreakBarDamagePercentage call");
                if (addBreakCalls.Count == 1)
                {
                    var c = addBreakCalls[0];
                    var lv = (EX_LocalVirtualFunction)c.ContextExpression;
                    bool ok = IsLocalExpr(c.ObjectExpression, "E33EnemyStats")
                        && lv.Parameters is { Length: 3 } pp
                        && IsDoubleConst(pp[0], 1.0)
                        && IsLocalExpr(pp[1], "CallFunc_GetSourceCharacter_SourceCharacter")
                        && IsStringConst(pp[2], spec.Id);
                    check(ok, spec.Id + ": AddBreakBarDamagePercentage(1.0, real source, id)");
                }

                var tryBreakCalls = CallsNamed(exprs, "TryPerformBreakStun");
                check(tryBreakCalls.Count == 1, spec.Id + ": exactly one TryPerformBreakStun call");
                if (tryBreakCalls.Count == 1)
                {
                    var c = tryBreakCalls[0];
                    var lv = (EX_LocalVirtualFunction)c.ContextExpression;
                    bool ok = IsLocalExpr(c.ObjectExpression, "E33EnemyStats")
                        && lv.Parameters is { Length: 3 } pp
                        && IsLocalExpr(pp[0], "CallFunc_GetSourceCharacter_SourceCharacter")
                        && IsByteConst(pp[1], 2)
                        && IsLocalExpr(pp[2], "E33BreakSuccess");
                    check(ok, spec.Id + ": TryPerformBreakStun(real source, reason 2, out success)");
                }

                var setStackCalls = exprs.OfType<EX_CallMath>()
                    .Where(cm => ImportObjName(asset, cm.StackNode) == "SetIntPropertyByName"
                        && cm.Parameters is { Length: 3 } sp
                        && sp[1] is EX_NameConst sn && sn.Value.ToString() == "StackCount")
                    .Select(cm => cm.Parameters[2] is EX_IntConst ic ? ic.Value : -1)
                    .ToList();
                var getStackCalls = CallsNamed(exprs, "GetStackCount");
                check(getStackCalls.Count > 0
                    && getStackCalls[0].ObjectExpression is EX_Self
                    && getStackCalls[0].ContextExpression is EX_LocalVirtualFunction glf
                    && glf.Parameters is { Length: 1 } gp && IsLocalExpr(gp[0], "E33GuardVal"),
                    spec.Id + ": re-entrancy guard reads StackCount into E33GuardVal");
                check(setStackCalls.Contains(2) && setStackCalls.Contains(1),
                    spec.Id + ": re-entrancy guard sets StackCount 2 then restores 1");

                int guardIdx = stmts.FindIndex(st => st is EX_LetBool lb && IsLocalExpr(lb.VariableExpression, "E33GuardIdle"));
                int resetIdx = stmts.FindIndex(st => st is EX_CallMath cm
                    && ImportObjName(asset, cm.StackNode) == "SetIntPropertyByName"
                    && cm.Parameters is { Length: 3 } rp
                    && rp[1] is EX_NameConst rn && rn.Value.ToString() == "StackCount"
                    && IsIntConst(rp[2], 1));
                check(guardIdx > 0 && resetIdx > guardIdx && resetIdx + 1 < stmts.Count
                    && stmts[resetIdx + 1] is EX_Return
                    && stmts[resetIdx + 2] is EX_EndOfScript,
                    spec.Id + ": guard restore precedes return, plain return path intact");
                int returnIdx = resetIdx > 0 ? resetIdx + 1 : -1;
                bool guardJump = guardIdx > 0 && guardIdx + 1 < stmts.Count
                    && stmts[guardIdx] is EX_LetBool glb
                    && glb.AssignmentExpression is EX_CallMath gcm
                    && ImportObjName(asset, gcm.StackNode) == "EqualEqual_IntInt"
                    && gcm.Parameters is { Length: 2 } gpp
                    && IsLocalExpr(gpp[0], "E33GuardVal") && IsIntConst(gpp[1], 1)
                    && stmts[guardIdx + 1] is EX_JumpIfNot gjn
                    && IsLocalExpr(gjn.BooleanExpression, "E33GuardIdle")
                    && returnIdx > 0 && gjn.CodeOffset == starts[returnIdx];
                check(guardJump, spec.Id + ": non-idle nested guard jumps to plain return without reset");

                int idxIncIdx = stmts.FindIndex(st => st is EX_Let l
                    && IsLocalVariableExpr(l.Variable, "E33Idx") && l.Expression is EX_CallMath);
                check(idxIncIdx > 0, spec.Id + ": loop index increment present");
                uint nextOffset = idxIncIdx > 0 ? starts[idxIncIdx] : uint.MaxValue;

                int markedIdx = stmts.FindIndex(st => st is EX_LetBool lb && IsLocalExpr(lb.VariableExpression, "E33TargetMarked"));
                check(markedIdx > 0 && markedIdx + 1 < stmts.Count
                    && stmts[markedIdx + 1] is EX_JumpIfNot mjn
                    && IsLocalExpr(mjn.BooleanExpression, "E33TargetMarked")
                    && returnIdx > 0 && mjn.CodeOffset == starts[returnIdx],
                    spec.Id + ": unmarked trigger exits to plain return");

                int sameIdx = stmts.FindIndex(st => st is EX_LetBool lb && IsLocalExpr(lb.VariableExpression, "E33SameTarget"));
                check(sameIdx > 0 && sameIdx + 3 < stmts.Count
                    && stmts[sameIdx + 1] is EX_JumpIfNot sjn && IsLocalExpr(sjn.BooleanExpression, "E33SameTarget")
                    && sjn.CodeOffset == starts[sameIdx + 3]
                    && stmts[sameIdx + 2] is EX_Jump sj && sj.CodeOffset == nextOffset,
                    spec.Id + ": target self-skip jump lands on loop-next");

                int deadIdx = stmts.FindIndex(st => st is EX_LetBool lb && IsLocalExpr(lb.VariableExpression, "E33Dead"));
                check(deadIdx > 0 && deadIdx + 3 < stmts.Count
                    && stmts[deadIdx + 1] is EX_JumpIfNot djn && IsLocalExpr(djn.BooleanExpression, "E33Dead")
                    && djn.CodeOffset == starts[deadIdx + 3]
                    && stmts[deadIdx + 2] is EX_Jump dj && dj.CodeOffset == nextOffset,
                    spec.Id + ": dead skip jump lands on loop-next");

                int stunnedIdx = stmts.FindIndex(st => st is EX_LetBool lb && IsLocalExpr(lb.VariableExpression, "E33Stunned"));
                check(stunnedIdx > 0 && stunnedIdx + 3 < stmts.Count
                    && stmts[stunnedIdx] is EX_LetBool slb
                    && HasHasBuffCall(FlatExpressions(new[] { slb.AssignmentExpression }), asset, StunCls,
                        r => IsBuffComponentReceiver(r, "E33EnemyStats", viaActorStats: false))
                    && stmts[stunnedIdx + 1] is EX_JumpIfNot ujn && IsLocalExpr(ujn.BooleanExpression, "E33Stunned")
                    && ujn.CodeOffset == starts[stunnedIdx + 3]
                    && stmts[stunnedIdx + 2] is EX_Jump uj && uj.CodeOffset == nextOffset,
                    spec.Id + ": already-Stunned skip jump lands on loop-next");

                int condIdx = stmts.FindIndex(st => st is EX_LetBool lb && IsLocalExpr(lb.VariableExpression, "E33Cond"));
                check(condIdx > 0 && condIdx + 1 < stmts.Count
                    && stmts[condIdx + 1] is EX_JumpIfNot cjn
                    && IsLocalExpr(cjn.BooleanExpression, "E33Cond")
                    && resetIdx > 0 && cjn.CodeOffset == starts[resetIdx],
                    spec.Id + ": loop end condition jumps to guard reset");

                // Early donor validation exits must also target plainReturn.
                int earlyExitCount = stmts.OfType<EX_JumpIfNot>().Count(jn =>
                    returnIdx > 0 && jn.CodeOffset == starts[returnIdx]);
                check(earlyExitCount >= 3, spec.Id + ": validation, marked and guard exits all target plain return");

                if (spec.Id == "FractureMark1")
                {
                    int bossJumpIdx = stmts.FindIndex(st => st is EX_JumpIfNot jn
                        && IsLocalExpr(jn.BooleanExpression, "E33IsBoss"));
                    check(bossJumpIdx > 0 && bossJumpIdx + 2 < stmts.Count
                        && stmts[bossJumpIdx] is EX_JumpIfNot bjn
                        && bjn.CodeOffset == starts[bossJumpIdx + 2]
                        && stmts[bossJumpIdx + 1] is EX_Jump bj
                        && bj.CodeOffset == nextOffset
                        && exprs.OfType<EX_LocalVirtualFunction>().Any(lv => lv.VirtualFunctionName.ToString() == "GetArchetype"),
                        spec.Id + ": boss skip jump lands on loop-next (GetArchetype gate)");
                }
                else
                {
                    check(!exprs.OfType<EX_LocalVariable>().Any(lv => PtrName(lv.Variable) == "E33IsBoss")
                        && !exprs.OfType<EX_LocalVirtualFunction>().Any(lv => lv.VirtualFunctionName.ToString() == "GetArchetype"),
                        spec.Id + ": Tier II has no boss gate code");
                }
            }
        }

        // Tables: passive costs / categories and balancing rows (missing table is a failure).
        var pePath = PictosCreateKit.FindAsset(modDir, "DT_PassiveEffects.uasset");
        check(pePath != null, "DT_PassiveEffects present");
        if (pePath != null)
        {
            var pe = new DataTableEditor(pePath);
            foreach (var spec in Specs)
            {
                bool ok = pe.TryGetRow(spec.Id, out var row);
                check(ok, spec.Id + ": passive row present");
                if (!ok) continue;
                var cost = row!.Value.FirstOrDefault(f => DataTableEditor.CleanName(f.Name) == "LuminaCost") as IntPropertyData;
                check(cost?.Value == spec.LuminaCost, spec.Id + ": LuminaCost " + spec.LuminaCost);
                var cats = row.Value.FirstOrDefault(f => DataTableEditor.CleanName(f.Name) == "Categories") as ArrayPropertyData;
                check(cats?.Value is { Length: > 0 }, spec.Id + ": categories tagged");
            }
        }
        var balPath = PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset");
        check(balPath != null, "DT_Balancing_Luminas present");
        if (balPath != null)
        {
            var bal = new DataTableEditor(balPath);
            bool ok = bal.TryGetRow(DetonatingLevelDivisorKey, out var row);
            double val = -1;
            if (ok)
            {
                var f = row!.Value.FirstOrDefault(p => DataTableEditor.CleanName(p.Name) == "FloatValue");
                if (f is FloatPropertyData fp) val = fp.Value;
                else if (f is DoublePropertyData dp) val = dp.Value;
            }
            check(ok && Math.Abs(val - DetonatingLevelDivisor) < 1e-6,
                DetonatingLevelDivisorKey + " = " + DetonatingLevelDivisor);
        }
    }
}
