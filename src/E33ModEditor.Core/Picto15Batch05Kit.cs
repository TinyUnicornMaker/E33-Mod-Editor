using System.Reflection;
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
/// Batch 05 of the 1.5 Update picto build: Mark bound / clock / rot.
///  - Bound Mark I-V: taking damage while Marked echoes a multiple of that
///    damage to all Marked enemies.
///  - Clock Mark: at turn start, applies Mark to a random living character.
///  - Rotting Mark: Marked enemies cannot be healed (Mark-gated heal denial,
///    no damage on heal).
/// </summary>
public static class Picto15Batch05Kit
{
    public const string BatchName = "Batch 05 — Mark bound / clock / rot";

    private const string MarkBuffPkg = "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Marked";
    private const string MarkBuffCls = "BP_BattleBuff_Marked_C";

    private const string DonorIconRow = "MarkOnBreak";

    public static readonly Pictos15Support.PictoSpec[] Specs =
    {
        Bound(1, 5, 1.0),
        Bound(2, 10, 3.0),
        Bound(3, 15, 5.0),
        Bound(4, 30, 10.0),
        Bound(5, 100, 100.0),
        new("ClockMark", "Clock Mark",
            "At turn start, apply Mark to a random target (ally or enemy).",
            12, 1, new[] { "Mark", "Luck", "StatusEffects" },
            "BP_LU_Foretell_OnTwilightSwitchApplyMarkAOE",
            "DoubleBurn", Pictos15Support.DefaultDonorDa,
            DonorIconRow: DonorIconRow),
        new("RottingMark", "Rotting Mark",
            "Marked enemies cannot be healed.",
            20, 4, new[] { "Mark", "Debuff", "StatusEffects" },
            "BP_LU_MarkOnBreak",
            "DoubleBurn", Pictos15Support.DefaultDonorDa,
            DonorIconRow: DonorIconRow),
    };

    public static readonly double[] BoundMultipliers = { 1.0, 3.0, 5.0, 10.0, 100.0 };

    public static IEnumerable<(string Id, string DisplayName)> CreatedPictos =>
        Specs.Select(s => (s.Id, s.DisplayName));

    public static readonly string[] Parked = Array.Empty<string>();

    private static Pictos15Support.PictoSpec Bound(int tier, int lumina, double mult) =>
        new("BoundMark" + tier, "Bound Mark " + Roman(tier),
            $"When you take damage while Marked, deal {mult:0}x that damage to all Marked enemies.",
            lumina, tier, new[] { "Mark", "Damage" },
            "BP_LU_HealingMark",
            "DoubleBurn", Pictos15Support.DefaultDonorDa,
            DonorIconRow: DonorIconRow);

    private static string Roman(int n) => n switch
    {
        1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", _ => n.ToString(),
    };

    public static int Apply(string modDir)
    {
        // PictosCreateKit.CopyCreateTables(modDir) is run once by the pack
        // pipeline before the kits; re-copying here would overwrite rows created
        // by earlier kits.
        int n = 0;

        for (int i = 0; i < 5; i++)
        {
            var spec = Specs[i];
            double mult = BoundMultipliers[i];
            Pictos15Support.Create(modDir, spec, patchBp: asset => PatchBoundMarkBp(asset, spec.Id, mult));
            n++;
        }

        var clock = Specs.First(s => s.Id == "ClockMark");
        Pictos15Support.Create(modDir, clock, patchBp: PatchClockMarkBp);
        n++;

        var rot = Specs.First(s => s.Id == "RottingMark");
        CreateRottingMark(modDir, rot);
        n++;

        return n;
    }

    public static void Verify(string modDir, Action<bool, string> check)
    {
        var pePath = PictosCreateKit.FindAsset(modDir, "DT_PassiveEffects.uasset");
        check(pePath is not null, "DT_PassiveEffects staged");
        if (pePath is null) return;
        var pe = JObject.Parse(new DataTableEditor(pePath).Dump());
        var itemPath = PictosCreateKit.FindAsset(modDir, "DT_jRPG_Items.uasset");
        var items = itemPath is not null ? JObject.Parse(new DataTableEditor(itemPath).Dump()) : null;
        var defPath = PictosCreateKit.FindAsset(modDir, "DT_PictosDefinitions.uasset");
        var defs = defPath is not null ? JObject.Parse(new DataTableEditor(defPath).Dump()) : null;
        var iconPath = PictosCreateKit.StagePictoIcons(modDir);
        var icons = JObject.Parse(new DataTableEditor(iconPath).Dump());

        foreach (var s in Specs)
        {
            var row = pe[s.Id] as JObject;
            check(row is not null, s.Id + " passive row staged");
            if (row is not null)
            {
                check((int?)row["LuminaCost"] == s.LuminaCost,
                    $"{s.Id} LuminaCost == {s.LuminaCost}");
                var actualCats = new HashSet<string>(
                    (row["Categories"] as JArray)?.Select(x => {
                        var v = x.ToString();
                        var i = v.LastIndexOf("::", StringComparison.Ordinal);
                        return i >= 0 ? v[(i + 2)..] : v;
                    }) ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
                var expectedCats = s.Tags.Select(Pictos15Support.TagEnum).ToHashSet(StringComparer.Ordinal);
                check(actualCats.SetEquals(expectedCats),
                    $"{s.Id} category enums == [{string.Join(",", expectedCats)}] (got [{string.Join(",", actualCats)}])");
                var buffs = row["BattleBuffs"]?.ToString() ?? "";
                check(buffs.Contains("BP_LU_" + s.Id, StringComparison.Ordinal),
                    s.Id + " passive points at its own BP");
            }
            check(items?[s.Id] is JObject, s.Id + " item row staged");
            if (items?[s.Id] is JObject item)
                check(item["Pictos_Data"]?.ToString().Contains("DA_GearPictos_" + s.Id, StringComparison.Ordinal) == true,
                    s.Id + " item points at its gear DA");
            check(defs?[s.Id] is JObject, s.Id + " definition row staged");
            check(icons[s.Id] is not null, s.Id + " icon row staged");
            check(PictosCreateKit.FindAsset(modDir, "DA_GearPictos_" + s.Id + ".uasset") is not null,
                s.Id + " gear DA staged");
            var bp = PictosCreateKit.FindAsset(modDir, "BP_LU_" + s.Id + ".uasset");
            check(bp is not null, s.Id + " BP staged");
            if (bp is null) continue;
            var asset = Open(bp);
            var names = asset.GetNameMapIndexList()
                .Select(n => n?.Value ?? "").ToHashSet(StringComparer.Ordinal);
            check(names.Contains("BP_LU_" + s.Id + "_C"), s.Id + " class identity");
            if (s.Id == "ClockMark")
                VerifyClockMark(asset, check);
            else if (s.Id == "RottingMark")
                VerifyRottingMark(asset, modDir, check);
            else
                VerifyBoundMark(asset, s.Id, BoundMultipliers[int.Parse(s.Id["BoundMark".Length..]) - 1], check);
        }
    }

    private static void VerifyClockMark(UAsset asset, Action<bool, string> check)
    {
        var uber = Uber(asset);
        var called = CalledFunctions(asset, uber);
        check(called.Contains("IsBuffTarget") && called.Contains("GetAllAliveCharacters")
            && called.Contains("Array_Random") && called.Contains("ActivateBuff")
            && called.Contains("NotifyLuminaPassiveEffectBuff"),
            "ClockMark: wearer gate, all-character random target, Mark apply and notification");
        check(UsesImportObject(asset, uber, "BP_BattleBuff_Marked_C"),
            "ClockMark activates Mark");

        // Length > 0 guard before Array_Random.
        bool hasLength = false, hasGreater = false, hasHasAnyJump = false;
        foreach (var st in uber.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_Let let && IsLocal(let.Variable, "CM_Length")
                    && let.Expression is EX_Context lc
                    && lc.ContextExpression is EX_FinalFunction lf && lf.StackNode.IsImport()
                    && lf.StackNode.ToImport(asset).ObjectName.ToString() == "Array_Length")
                    hasLength = true;
                if (e is EX_LetBool lb && IsLocal(lb.VariableExpression, "CM_HasAny")
                    && lb.AssignmentExpression is EX_CallMath cm && cm.StackNode.IsImport()
                    && cm.StackNode.ToImport(asset).ObjectName.ToString() == "Greater_IntInt"
                    && cm.Parameters.Length == 2 && IsLocal(cm.Parameters[0], "CM_Length")
                    && cm.Parameters[1] is EX_IntConst ic0 && ic0.Value == 0)
                    hasGreater = true;
                if (e is EX_JumpIfNot jn && IsLocal(jn.BooleanExpression, "CM_HasAny"))
                    hasHasAnyJump = true;
            });
        check(hasLength && hasGreater && hasHasAnyJump,
            "ClockMark: length > 0 guard before random target");
        bool hasRandom = false;
        foreach (var st in uber.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_Context c && c.ContextExpression is EX_FinalFunction ff
                    && ff.StackNode.IsImport()
                    && ff.StackNode.ToImport(asset).ObjectName.ToString() == "Array_Random"
                    && ff.Parameters.Length == 3
                    && IsLocal(ff.Parameters[0], "CM_AllChars")
                    && IsLocal(ff.Parameters[1], "CM_Target"))
                    hasRandom = true;
            });
        check(hasRandom, "ClockMark: Array_Random picks CM_Target from all alive characters");

        // Existing-Mark branch: HasBuffOfClass -> GetActiveBuffsByClass -> SetHitCountToRemoveMark(1).
        check(HasMarkHasBuffChain(asset, uber, "CM_TargetStats", out _),
            "ClockMark: HasBuffOfClass check on target BattleBuffComponent");
        bool hasActiveCall = false, hasSetCount = false, hasNotify = false;
        foreach (var st in uber.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_Context c && c.ContextExpression is EX_LocalVirtualFunction vf
                    && vf.VirtualFunctionName.ToString() == "GetActiveBuffsByClass")
                    hasActiveCall = true;
                if (e is EX_Context c2 && c2.ContextExpression is EX_LocalVirtualFunction vf2
                    && vf2.VirtualFunctionName.ToString() == "SetHitCountToRemoveMark"
                    && vf2.Parameters.Length == 1 && vf2.Parameters[0] is EX_IntConst hit && hit.Value == 1)
                    hasSetCount = true;
                if (e is EX_Context c3 && c3.ContextExpression is EX_LocalVirtualFunction vf3
                    && vf3.VirtualFunctionName.ToString() == "NotifyLuminaPassiveEffectBuff")
                    hasNotify = true;
            });
        check(hasActiveCall && hasSetCount,
            "ClockMark: already-Marked target refreshes existing Mark hit count to 1 (no duplicate stack)");
        check(hasNotify, "ClockMark: notifies the passive after apply/refresh");

        // Active turn-start handler is statement #1; unused Foretell event entry
        // is neutralized to a direct return. No tutorial/component binding remains.
        check(StubEntryPointsToStatementIndex(asset, uber, "OnCharacterTurnStart", 1),
            "ClockMark OnCharacterTurnStart entry valid (handler start)");
        check(StubEntryPointsToStatementKind(asset, uber, "SupernovaAOE", typeof(EX_Return)),
            "ClockMark unused SupernovaAOE event neutralized to return");
        check(!called.Contains("GetComponentByClass") && !called.Contains("OneTimeDisplayTutorialCard"),
            "ClockMark has no Foretell/tutorial leftovers");
    }

    private static void VerifyRottingMark(UAsset asset, string modDir, Action<bool, string> check)
    {
        var uber = Uber(asset);
        var called = CalledFunctions(asset, uber);
        check(called.Contains("IsPlayerTeamCharacter")
            && called.Contains("GetCharacterBattleBase")
            && called.Contains("ActivateBuff")
            && called.Contains("SpawnObject"),
            "RottingMark filters enemies and applies its hidden debuff");
        check(UsesImportObject(asset, uber, "BP_BattleBuff_Marked_C"),
            "RottingMark keys on the vanilla Mark buff class");
        check(UsesImportObject(asset, uber, "BP_LU_RottingMark_Buff_C"),
            "RottingMark spawns its hidden debuff class");
        check(StubEntryPointsToStatementIndex(asset, uber, "ProcessAddBuffAction", 1),
            "RottingMark ProcessAddBuffAction entry valid (handler start)");

        var buff = PictosCreateKit.FindAsset(modDir, "BP_LU_RottingMark_Buff.uasset");
        check(buff is not null, "RottingMark hidden debuff BP staged");
        if (buff is null) return;
        var ba = Open(buff);
        var bnames = ba.GetNameMapIndexList().Select(n => n?.Value ?? "").ToHashSet(StringComparer.Ordinal);
        check(bnames.Contains("BP_LU_RottingMark_Buff_C"), "hidden debuff class identity");

        var heal = Fn(ba, "ProcessHeal");
        check(HasCanonicalSelfMarkGate(ba, heal, "RM_HasMark"),
            "hidden debuff ProcessHeal uses canonical self.TargetCharacterStats.BattleBuffComponent.HasBuffOfClass(Mark)");
        check(!HasMalformedSelfStatsWrapper(ba, heal),
            "hidden debuff ProcessHeal has no TargetCharacterStats.TargetCharacterStats wrapper");
        var healCalled = CalledFunctions(ba, heal);
        check(!healCalled.Contains("MakeDamageBuilder") && !healCalled.Contains("DealDamages")
            && !healCalled.Contains("AddStraightDamageFlat")
            && !healCalled.Contains("AddStraightDamageAsMaxHPPercent")
            && !healCalled.Contains("PlayInvertedVFX"),
            "hidden debuff ProcessHeal only negates healing (no damage/VFX branch)");
        bool setsPrevented = false, skipsOnNoMark = false;
        foreach (var st in heal.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_LetBool lb && lb.VariableExpression is EX_Context c
                    && c.ObjectExpression is EX_LocalVariable lv && LocalName(lv) == "Heal"
                    && PtrName(c.RValuePointer) == "IsPrevented"
                    && lb.AssignmentExpression is EX_True)
                    setsPrevented = true;
                if (e is EX_JumpIfNot jn && IsLocal(jn.BooleanExpression, "RM_HasMark"))
                    skipsOnNoMark = true;
            });
        check(setsPrevented, "hidden debuff ProcessHeal sets Heal.IsPrevented when Marked");
        check(skipsOnNoMark, "hidden debuff ProcessHeal leaves healing untouched once Mark is gone");

        var buber = Uber(ba);
        var bcalled = CalledFunctions(ba, buber);
        check(bcalled.Contains("ActivateBuff") && bcalled.Contains("DeactivateBuff")
            && bcalled.Contains("MarkBuffForRemoval") && bcalled.Contains("HasBuffOfClass"),
            "hidden debuff parent activate/deactivate + self-removal lifecycle");
        check(HasCanonicalSelfMarkGate(ba, buber, "RM_BuffHasMark"),
            "hidden debuff OnCharacterTurnStart checks canonical self Mark chain");
        check(StubEntryPointsToStatementKind(ba, buber, "ActivateBuff", typeof(EX_LocalFinalFunction))
            && StubEntryPointsToStatementKind(ba, buber, "DeactivateBuff", typeof(EX_LocalFinalFunction))
            && StubEntryPointsToStatementKind(ba, buber, "OnCharacterTurnStart", typeof(EX_LetBool)),
            "hidden debuff event stubs enter the neutralized blocks");
        string[] banned =
        {
            "SpawnSystemAtLocation", "SetScalarParameterValueOnMaterials", "PlaySound2D",
            "OneTimeDisplayTutorialCard", "FeedbackBuffTriggeredOnTarget",
        };
        check(!banned.Any(bcalled.Contains),
            "hidden debuff ubergraph has no Inverted VFX/material/tutorial/sound/feedback");
        var vfx = Fn(ba, "PlayInvertedVFX");
        check(CalledFunctions(ba, vfx).Count == 0
            && (vfx.ScriptBytecode?.Length ?? 0) <= 2,
            "hidden debuff PlayInvertedVFX is a no-op return");

        // CDO presentation neutralized.
        bool cdoFound = false, iconNull = false, typeHidden = false, textOk = false, descOk = false;
        foreach (var exp in ba.Exports.OfType<NormalExport>())
        {
            if (!exp.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal)) continue;
            cdoFound = true;
            foreach (var p in exp.Data)
            {
                var n = DataTableEditor.CleanName(p.Name);
                if (n == "Icon" && p is ObjectPropertyData op)
                    iconNull = op.Value is null || op.Value.IsNull() || op.Value.Index == 0;
                else if (n == "Type")
                {
                    if (p is EnumPropertyData ep)
                        typeHidden = ep.Value?.ToString() == "NewEnumerator3";
                    else if (p is BytePropertyData bp)
                        typeHidden = bp.EnumValue?.ToString() == "NewEnumerator3";
                }
                else if (n == "Name" && p is TextPropertyData nt)
                    textOk = (nt.CultureInvariantString?.Value ?? "").Contains("Rotting Mark", StringComparison.Ordinal);
                else if (n == "Description" && p is TextPropertyData dt)
                {
                    var desc = dt.CultureInvariantString?.Value ?? "";
                    descOk = desc.Contains("cannot be healed", StringComparison.Ordinal)
                        && !desc.Contains("damage", StringComparison.OrdinalIgnoreCase);
                }
            }
        }
        check(cdoFound && iconNull, "hidden debuff CDO has no Inverted icon");
        check(typeHidden, "hidden debuff CDO Type is passive/hidden NewEnumerator3");
        check(textOk && descOk, "hidden debuff CDO name/description reflect heal-only denial");
    }

    private static void VerifyBoundMark(UAsset asset, string id, double mult, Action<bool, string> check)
    {
        var uber = Uber(asset);
        var called = CalledFunctions(asset, uber);
        check(called.Contains("IsBuffTarget") && called.Contains("HasBuffOfClass")
            && called.Contains("GetBattleManager") && called.Contains("Array_Length")
            && called.Contains("Array_Get") && called.Contains("IsDead")
            && called.Contains("MakeDamageBuilder") && called.Contains("AddStraightDamageFlat")
            && called.Contains("DealDamages"),
            id + " uses wearer/Mark/dead gates + MakeDamageBuilder + DealDamages");

        // Exact multiplier: BM_Amount = ReceivedDamages * mult feeding AddStraightDamageFlat.
        bool amountMultiply = false, addUsesAmount = false;
        foreach (var st in uber.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_Let let && IsLocal(let.Variable, "BM_Amount")
                    && let.Expression is EX_CallMath cm && cm.StackNode.IsImport()
                    && cm.StackNode.ToImport(asset).ObjectName.ToString() == "Multiply_DoubleDouble"
                    && cm.Parameters.Length == 2
                    && IsLocal(cm.Parameters[0], "K2Node_Event_ReceivedDamages")
                    && cm.Parameters[1] is EX_DoubleConst dc && Math.Abs(dc.Value - mult) < 1e-6)
                    amountMultiply = true;
                if (e is EX_Context c && c.ObjectExpression is EX_LocalVariable b
                    && LocalName(b) == "BM_Builder"
                    && c.ContextExpression is EX_LocalVirtualFunction vf
                    && vf.VirtualFunctionName.ToString() == "AddStraightDamageFlat"
                    && vf.Parameters.Length >= 3
                    && IsLocal(vf.Parameters[0], "BM_Amount")
                    && vf.Parameters[1] is EX_True && vf.Parameters[2] is EX_False)
                    addUsesAmount = true;
            });
        check(amountMultiply, $"{id} Amount = ReceivedDamages * {mult:0}");
        check(addUsesAmount, $"{id} AddStraightDamageFlat consumes BM_Amount");

        // Mark chains: wearer gate + enemy filter.
        var markChains = MarkHasBuffChains(asset, uber);
        bool wearerChain = false, enemyChain = false, elemStatsAssigned = false;
        bool hasWearerJump = false, hasEnemyJump = false;
        foreach (var st in uber.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_JumpIfNot jn && IsLocal(jn.BooleanExpression, "BM_WearerMarked")) hasWearerJump = true;
                if (e is EX_JumpIfNot jn2 && IsLocal(jn2.BooleanExpression, "BM_ElemMarked")) hasEnemyJump = true;
                if (e is EX_Let esl && IsLocal(esl.Variable, "BM_ElemStats")
                    && IsElemStatsRead(esl.Expression))
                    elemStatsAssigned = true;
            });
        foreach (var c in markChains)
        {
            if (IsBattleBuffReadOnLocal(c.ObjectExpression, "K2Node_Event_TargetCharacter")
                && PtrName(c.RValuePointer) == "BM_WearerMarked")
                wearerChain = true;
            if (IsBattleBuffReadOnLocal(c.ObjectExpression, "BM_ElemStats")
                && PtrName(c.RValuePointer) == "BM_ElemMarked")
                enemyChain = true;
        }
        check(wearerChain && hasWearerJump,
            id + " wearer Mark gate chain + JumpIfNot BM_WearerMarked");
        check(elemStatsAssigned && enemyChain && hasEnemyJump,
            id + " enemy Mark filter chain: BM_ElemStats = BM_Elem.AC_jRPG_CharacterStats; BM_ElemStats.BattleBuffComponent.HasBuffOfClass(Mark); JumpIfNot BM_ElemMarked");
        check(UsesImportObject(asset, uber, "BP_BattleBuff_Marked_C"),
            id + " gates/targets the Mark buff class");

        // Loop target: BattleManager.Enemies -> Array_Length/Get -> MakeDamageBuilder on Elem stats.
        bool enemiesRead = false, loopLength = false, loopGet = false, builderOnElem = false, dealOnBuilder = false;
        foreach (var st in uber.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_Let let && IsLocal(let.Variable, "BM_Enemies")
                    && IsPropReadOnLocal(let.Expression, "Enemies", "BM_BattleManager"))
                    enemiesRead = true;
                if (e is EX_Let lenLet && IsLocal(lenLet.Variable, "BM_EnemiesLength")
                    && lenLet.Expression is EX_Context lc
                    && lc.ContextExpression is EX_FinalFunction lf && lf.StackNode.IsImport()
                    && lf.StackNode.ToImport(asset).ObjectName.ToString() == "Array_Length"
                    && lf.Parameters.Length == 1 && IsLocal(lf.Parameters[0], "BM_Enemies"))
                    loopLength = true;
                if (e is EX_Context gc && gc.ContextExpression is EX_FinalFunction gf
                    && gf.StackNode.IsImport()
                    && gf.StackNode.ToImport(asset).ObjectName.ToString() == "Array_Get"
                    && gf.Parameters.Length == 3
                    && IsLocal(gf.Parameters[0], "BM_Enemies")
                    && IsLocal(gf.Parameters[2], "BM_Elem"))
                    loopGet = true;
                if (e is EX_Context mdb && mdb.ContextExpression is EX_LocalVirtualFunction mv
                    && mv.VirtualFunctionName.ToString() == "MakeDamageBuilder"
                    && mv.Parameters.Length == 8
                    && IsElemStatsRead(mv.Parameters[0]))
                    builderOnElem = true;
                if (e is EX_Context dd && dd.ObjectExpression is EX_LocalVariable db
                    && LocalName(db) == "BM_Builder"
                    && dd.ContextExpression is EX_LocalVirtualFunction dv
                    && dv.VirtualFunctionName.ToString() == "DealDamages")
                    dealOnBuilder = true;
            });
        check(enemiesRead && loopLength && loopGet,
            id + " loops BattleManager.Enemies via Array_Length/Array_Get into BM_Elem");
        check(builderOnElem && dealOnBuilder,
            id + " MakeDamageBuilder receives BM_Elem.AC_jRPG_CharacterStats and DealDamages is called");

        // Dead-target skip.
        bool isDeadOnElem = false, deadSkipJump = false;
        foreach (var st in uber.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_Context dc && dc.ContextExpression is EX_LocalVirtualFunction dv
                    && dv.VirtualFunctionName.ToString() == "IsDead"
                    && IsLocal(dc.ObjectExpression, "BM_ElemStats"))
                    isDeadOnElem = true;
                if (e is EX_JumpIfNot jn && IsLocal(jn.BooleanExpression, "BM_ElemAlive"))
                    deadSkipJump = true;
            });
        check(isDeadOnElem && deadSkipJump,
            id + " skips IsDead targets before damaging them");

        // Re-entrancy guard on the donor class bool CanHealThisTurn.
        bool guardRead = false, guardTrue = false, guardFalse = false;
        foreach (var st in uber.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_CallMath cm && cm.StackNode.IsImport()
                    && cm.StackNode.ToImport(asset).ObjectName.ToString() == "Not_PreBool"
                    && cm.Parameters.Length == 1
                    && cm.Parameters[0] is EX_InstanceVariable iv && PtrName(iv.Variable) == "CanHealThisTurn")
                    guardRead = true;
                if (e is EX_LetBool lb && lb.VariableExpression is EX_InstanceVariable liv
                    && PtrName(liv.Variable) == "CanHealThisTurn")
                {
                    if (lb.AssignmentExpression is EX_True) guardTrue = true;
                    if (lb.AssignmentExpression is EX_False) guardFalse = true;
                }
            });
        check(guardRead && guardTrue && guardFalse,
            id + " has re-entrancy guard (CanHealThisTurn read/true/false) around echo loop");

        check(StubEntryPointsToStatementIndex(asset, uber, "OnCharacterReceivedDamages", 1),
            id + " OnCharacterReceivedDamages entry valid (handler start)");
    }

    private static string LocalName(EX_LocalVariable lv) => PartyFiveKit.FieldName(lv.Variable);

    private static string PtrName(KismetPropertyPointer? p) =>
        p?.New?.Path?.FirstOrDefault()?.ToString() ?? "";

    private static bool IsLocal(KismetExpression? e, string name) =>
        e is EX_LocalVariable lv && LocalName(lv) == name;

    private static bool IsPropReadOnLocal(KismetExpression? e, string prop, string localName) =>
        e is EX_Context c && c.ContextExpression is EX_InstanceVariable iv
        && PtrName(iv.Variable) == prop && IsLocal(c.ObjectExpression, localName);

    private static bool IsBattleBuffReadOnLocal(KismetExpression? e, string localName) =>
        e is EX_Context c && c.ContextExpression is EX_InstanceVariable iv
        && PtrName(iv.Variable) == "BattleBuffComponent"
        && IsLocal(c.ObjectExpression, localName);

    private static bool IsBattleBuffReadOnElemStatsChain(KismetExpression? e) =>
        e is EX_Context c && c.ContextExpression is EX_InstanceVariable iv
        && PtrName(iv.Variable) == "BattleBuffComponent"
        && c.ObjectExpression is EX_Context stats
        && stats.ContextExpression is EX_InstanceVariable siv
        && PtrName(siv.Variable) == "AC_jRPG_CharacterStats"
        && IsLocal(stats.ObjectExpression, "BM_Elem");

    private static bool IsElemStatsRead(KismetExpression? e) =>
        e is EX_Context c && c.ContextExpression is EX_InstanceVariable iv
        && PtrName(iv.Variable) == "AC_jRPG_CharacterStats"
        && IsLocal(c.ObjectExpression, "BM_Elem");

    private static List<EX_Context> MarkHasBuffChains(UAsset asset, FunctionExport fn)
    {
        var list = new List<EX_Context>();
        foreach (var st in fn.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is not EX_Context c || c.ContextExpression is not EX_LocalVirtualFunction vf) return;
                if (vf.VirtualFunctionName.ToString() != "HasBuffOfClass") return;
                if (vf.Parameters.Length != 1 || vf.Parameters[0] is not EX_ObjectConst oc
                    || oc.Value is null || !oc.Value.IsImport()) return;
                if (asset.Imports[Math.Abs(oc.Value.Index) - 1].ObjectName.ToString() != MarkBuffCls) return;
                list.Add(c);
            });
        return list;
    }

    private static bool HasMarkHasBuffChain(UAsset asset, FunctionExport fn, string localName, out EX_Context? found)
    {
        found = null;
        foreach (var c in MarkHasBuffChains(asset, fn))
        {
            if (c.ObjectExpression is EX_Context bb && bb.ContextExpression is EX_InstanceVariable iv
                && PtrName(iv.Variable) == "BattleBuffComponent"
                && IsLocal(bb.ObjectExpression, localName))
            {
                found = c;
                return true;
            }
        }
        return false;
    }

    /// <summary>Canonical self.TargetCharacterStats.BattleBuffComponent.HasBuffOfClass(Marked):
    /// receiver is a direct InstanceVariable TargetCharacterStats (not a nested
    /// TargetCharacterStats.TargetCharacterStats property-read wrapper).</summary>
    private static bool HasCanonicalSelfMarkGate(UAsset asset, FunctionExport fn, string resultLocal)
    {
        foreach (var c in MarkHasBuffChains(asset, fn))
        {
            if (PtrName(c.RValuePointer) != resultLocal) continue;
            if (c.ObjectExpression is not EX_Context bb) continue;
            if (bb.ContextExpression is not EX_InstanceVariable iv || PtrName(iv.Variable) != "BattleBuffComponent") continue;
            if (bb.ObjectExpression is not EX_InstanceVariable stats || PtrName(stats.Variable) != "TargetCharacterStats") continue;
            return true;
        }
        return false;
    }

    private static bool HasMalformedSelfStatsWrapper(UAsset asset, FunctionExport fn)
    {
        bool bad = false;
        foreach (var st in fn.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_Context c && c.ContextExpression is EX_InstanceVariable iv
                    && PtrName(iv.Variable) == "TargetCharacterStats"
                    && c.ObjectExpression is EX_InstanceVariable obj
                    && PtrName(obj.Variable) == "TargetCharacterStats")
                    bad = true;
            });
        return bad;
    }

    private static bool StubEntryPointsToStatementIndex(UAsset asset, FunctionExport uber, string stubName, int index)
    {
        var offset = StubEntryOffset(asset, uber, stubName);
        if (offset is null) return false;
        uint pos = 0;
        int i = 0;
        foreach (var st in uber.ScriptBytecode ?? Array.Empty<KismetExpression>())
        {
            if (i == index) return pos == offset.Value;
            pos += (uint)st.GetSize(asset);
            i++;
        }
        return false;
    }

    private static bool StubEntryPointsToStatementKind(UAsset asset, FunctionExport uber, string stubName, Type stmtType)
    {
        var offset = StubEntryOffset(asset, uber, stubName);
        if (offset is null) return false;
        uint pos = 0;
        foreach (var st in uber.ScriptBytecode ?? Array.Empty<KismetExpression>())
        {
            if (pos == offset.Value) return st.GetType() == stmtType;
            pos += (uint)st.GetSize(asset);
        }
        return false;
    }

    private static bool StubEntryIsValidStart(UAsset asset, FunctionExport uber, string stubName)
    {
        var offset = StubEntryOffset(asset, uber, stubName);
        if (offset is null) return false;
        var starts = new HashSet<uint>();
        uint pos = 0;
        foreach (var st in uber.ScriptBytecode ?? Array.Empty<KismetExpression>())
        { starts.Add(pos); pos += (uint)st.GetSize(asset); }
        return starts.Contains(offset.Value);
    }

    private static uint? StubEntryOffset(UAsset asset, FunctionExport uber, string stubName)
    {
        FunctionExport stub;
        try { stub = Fn(asset, stubName); } catch { return null; }
        int uberIdx = asset.Exports.IndexOf(uber);
        uint? entry = null;
        foreach (var st in stub.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_LocalFinalFunction ff && !ff.StackNode.IsImport()
                    && Math.Abs(ff.StackNode.Index) - 1 == uberIdx)
                    foreach (var p in ff.Parameters)
                        if (p is EX_IntConst ic) entry = (uint)ic.Value;
            });
        return entry;
    }

    private static HashSet<string> CalledFunctions(UAsset asset, FunctionExport fn)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var st in fn.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                switch (e)
                {
                    case EX_LocalVirtualFunction lvf: set.Add(lvf.VirtualFunctionName.ToString()); break;
                    case EX_VirtualFunction vf: set.Add(vf.VirtualFunctionName.ToString()); break;
                    case EX_FinalFunction ff when ff.StackNode.IsImport():
                        set.Add(ff.StackNode.ToImport(asset).ObjectName.ToString()); break;
                    case EX_CallMath cm when cm.StackNode.IsImport():
                        set.Add(cm.StackNode.ToImport(asset).ObjectName.ToString()); break;
                }
            });
        return set;
    }

    private static bool UsesImportObject(UAsset asset, FunctionExport fn, string importObjectName)
    {
        bool found = false;
        foreach (var st in fn.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_ObjectConst oc && oc.Value is not null && oc.Value.IsImport()
                    && asset.Imports[Math.Abs(oc.Value.Index) - 1].ObjectName.ToString() == importObjectName)
                    found = true;
            });
        return found;
    }

    private static bool UsesDoubleConst(UAsset asset, FunctionExport fn, double value)
    {
        bool found = false;
        foreach (var st in fn.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_DoubleConst dc && Math.Abs(dc.Value - value) < 1e-6) found = true;
            });
        return found;
    }

    private static bool UberEntryIsStatementStart(UAsset asset, FunctionExport uber, string stubName)
    {
        var stub = Fn(asset, stubName);
        int uberIdx = asset.Exports.IndexOf(uber);
        int? entry = null;
        foreach (var st in stub.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_FinalFunction ff && !ff.StackNode.IsImport()
                    && Math.Abs(ff.StackNode.Index) - 1 == uberIdx)
                    foreach (var p in ff.Parameters)
                        if (p is EX_IntConst ic) entry = ic.Value;
            });
        if (entry is null) return false;
        var starts = new HashSet<uint>();
        uint pos = 0;
        foreach (var st in uber.ScriptBytecode ?? Array.Empty<KismetExpression>())
        { starts.Add(pos); pos += (uint)st.GetSize(asset); }
        return starts.Contains((uint)entry.Value);
    }

    // ══════════════════════ Clock Mark ══════════════════════

    /// <summary>
    /// Clock Mark: on the wearer's turn start, pick one random living character
    /// (players + enemies) and apply vanilla Mark. If the target is already
    /// Marked, refresh the existing Mark's hit counter to 1 instead of spawning
    /// a duplicate stack. The donor's unused SupernovaAOE event entry is
    /// neutralized to a direct return.
    /// </summary>
    private static void PatchClockMarkBp(UAsset asset)
    {
        var spec = Specs.First(s => s.Id == "ClockMark");
        Pictos15Support.SetCdoText(asset, spec.DisplayName, spec.Description);
        var uber = Uber(asset);
        EnsureLocal(asset, uber, "EntryPoint", new FGenericProperty
        {
            SerializedType = FName.FromString(asset, "IntProperty"), ElementSize = 4,
        });
        var baseCls = EnsureBlueprintClass(asset,
            "/Game/jRPGTemplate/Blueprints/Basics/BP_jRPG_Character_Battle_Base",
            "BP_jRPG_Character_Battle_Base_C");
        var bmCls = EnsureBlueprintClass(asset,
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_BattleManager",
            "AC_jRPG_BattleManager_C");
        var markCls = EnsureBlueprintClass(asset, MarkBuffPkg, MarkBuffCls);
        var acStatsCls = EnsureBlueprintClass(asset,
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats",
            "AC_jRPG_CharacterBattleStats_C");
        var wrapperCls = EnsureBlueprintClass(asset,
            "/Game/Gameplay/Buffs/BP_BattleBuffInstanceWrapper",
            "BP_BattleBuffInstanceWrapper_C");
        var buffBaseCls = EnsureBlueprintClass(asset,
            "/Game/Gameplay/Buffs/BP_BattleBuffInstance", "BP_BattleBuffInstance_C");
        var arrayLenFn = EnsureKismetFn(asset, "KismetArrayLibrary", "Array_Length");
        var arrayGetFn = EnsureKismetFn(asset, "KismetArrayLibrary", "Array_Get");
        var arrayRandomFn = EnsureKismetFn(asset, "KismetArrayLibrary", "Array_Random");
        var greaterIntFn = EnsureKismetFn(asset, "KismetMathLibrary", "Greater_IntInt");
        var notBoolFn = EnsureKismetFn(asset, "KismetMathLibrary", "Not_PreBool");
        var spawnObjectFn = FindImport(asset, "SpawnObject");
        var arrayLibCdo = EnsureDefaultObject(asset, "/Script/Engine",
            "Default__KismetArrayLibrary", "KismetArrayLibrary", "/Script/Engine");
        var libDefault = FindImport(asset, "Default__FL_jRPG_CustomFunctionLibrary_C");

        var pAllChars = AddLocal(asset, uber, "CM_AllChars", new FArrayProperty
        {
            SerializedType = FName.FromString(asset, "ArrayProperty"), ElementSize = 16,
            Inner = new FObjectProperty
            {
                SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
                PropertyClass = baseCls,
            },
        });
        var pTarget = AddLocal(asset, uber, "CM_Target", new FObjectProperty
        {
            SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
            PropertyClass = baseCls,
        });
        var pOutIndex = AddLocal(asset, uber, "CM_OutIndex", new FGenericProperty
        {
            SerializedType = FName.FromString(asset, "IntProperty"), ElementSize = 4,
        });
        var pLength = AddLocal(asset, uber, "CM_Length", new FGenericProperty
        {
            SerializedType = FName.FromString(asset, "IntProperty"), ElementSize = 4,
        });
        var pHasAny = AddLocal(asset, uber, "CM_HasAny", BoolProp(asset));
        var pWearer = AddLocal(asset, uber, "CM_IsWearer", BoolProp(asset));
        var pBm = AddLocal(asset, uber, "CM_BM", new FObjectProperty
        {
            SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
            PropertyClass = bmCls,
        });
        var pMark = AddLocal(asset, uber, "CM_MarkBuff", new FObjectProperty
        {
            SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
            PropertyClass = markCls,
        });
        var pActivateOk = AddLocal(asset, uber, "CM_ActivateOk", BoolProp(asset));
        var pTargetStats = AddLocal(asset, uber, "CM_TargetStats", new FObjectProperty
        {
            SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
            PropertyClass = acStatsCls,
        });
        var pTargetMarked = AddLocal(asset, uber, "CM_TargetMarked", BoolProp(asset));
        var pTargetUnmarked = AddLocal(asset, uber, "CM_TargetUnmarked", BoolProp(asset));
        var pActiveMarks = AddLocal(asset, uber, "CM_ActiveMarks", new FArrayProperty
        {
            SerializedType = FName.FromString(asset, "ArrayProperty"), ElementSize = 16,
            Inner = new FObjectProperty
            {
                SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
                PropertyClass = wrapperCls,
            },
        });
        var pActiveCount = AddLocal(asset, uber, "CM_ActiveMarkCount", new FGenericProperty
        {
            SerializedType = FName.FromString(asset, "IntProperty"), ElementSize = 4,
        });
        var pHasActive = AddLocal(asset, uber, "CM_HasActiveMark", BoolProp(asset));
        var pWrapper = AddLocal(asset, uber, "CM_MarkWrapper", new FObjectProperty
        {
            SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
            PropertyClass = wrapperCls,
        });
        var pExistingMark = AddLocal(asset, uber, "CM_ExistingMark", new FObjectProperty
        {
            SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
            PropertyClass = buffBaseCls,
        });

        var stmts = new List<KismetExpression>
        {
            new EX_ComputedJump { CodeOffsetExpression = LVar(asset, uber, "EntryPoint") },
        };
        var fixups = new List<(KismetExpression Jump, KismetExpression Target)>();
        void JIf(EX_JumpIfNot j, KismetExpression target) { stmts.Add(j); fixups.Add((j, target)); }
        void Jmp(EX_Jump j, KismetExpression target) { stmts.Add(j); fixups.Add((j, target)); }

        var ret = new EX_Return { ReturnExpression = new EX_Nothing() };
        var notifyStmt = Context(asset,
            new EX_ObjectConst { Value = libDefault },
            new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "NotifyLuminaPassiveEffectBuff"),
                Parameters = new KismetExpression[] { new EX_Self(), new EX_Self() },
            });

        // Wearer turn-start gate.
        stmts.Add(new EX_LocalVirtualFunction
        {
            VirtualFunctionName = N(asset, "IsBuffTarget"),
            Parameters = new KismetExpression[] { LVar(asset, uber, "K2Node_Event_CharacterStats"), LVarP(pWearer) },
        });
        JIf(new EX_JumpIfNot { BooleanExpression = LVarP(pWearer) }, ret);

        // BM = GetBattleManager(Self)
        stmts.Add(new EX_LetObj
        {
            VariableExpression = LVarP(pBm),
            AssignmentExpression = Context(asset,
                new EX_ObjectConst { Value = libDefault },
                new EX_LocalVirtualFunction
                {
                    VirtualFunctionName = N(asset, "GetBattleManager"),
                    Parameters = new KismetExpression[] { new EX_Self() },
                },
                RValuePointer: LocalPtr(asset, uber, "CM_BM")),
        });

        // BM.GetAllAliveCharacters(out AllChars)
        stmts.Add(Context(asset, LVarP(pBm),
            new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "GetAllAliveCharacters"),
                Parameters = new KismetExpression[] { LVarP(pAllChars) },
            }));

        // Length = Array_Length(AllChars); if length <= 0 return.
        stmts.Add(new EX_Let
        {
            Value = LocalPtr(asset, uber, "CM_Length"),
            Variable = LVarP(pLength),
            Expression = Context(asset,
                new EX_ObjectConst { Value = arrayLibCdo },
                new EX_FinalFunction
                {
                    StackNode = arrayLenFn,
                    Parameters = new KismetExpression[] { LVarP(pAllChars) },
                },
                RValuePointer: LocalPtr(asset, uber, "CM_Length")),
        });
        stmts.Add(LetBoolCallMath(asset, uber, pHasAny, greaterIntFn,
            LVarP(pLength), new EX_IntConst { Value = 0 }));
        JIf(new EX_JumpIfNot { BooleanExpression = LVarP(pHasAny) }, ret);

        // Array_Random(AllChars, out Target, out OutIndex)
        stmts.Add(Context(asset,
            new EX_ObjectConst { Value = arrayLibCdo },
            new EX_FinalFunction
            {
                StackNode = arrayRandomFn,
                Parameters = new KismetExpression[]
                {
                    LVarP(pAllChars), LVarP(pTarget), LVarP(pOutIndex),
                },
            }));

        // TargetStats = Target.AC_jRPG_CharacterStats
        stmts.Add(new EX_Let
        {
            Value = LocalPtr(asset, uber, "CM_TargetStats"),
            Variable = LVarP(pTargetStats),
            Expression = ReadProp(asset, LVarP(pTarget), baseCls, "AC_jRPG_CharacterStats"),
        });

        // TargetMarked = TargetStats.BattleBuffComponent.HasBuffOfClass(Marked)
        var bbReadForHas = ReadProp(asset, LVarP(pTargetStats), acStatsCls, "BattleBuffComponent");
        var hasMarkCall = new EX_Context
        {
            ObjectExpression = bbReadForHas,
            RValuePointer = LocalPtr(asset, uber, "CM_TargetMarked"),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "HasBuffOfClass"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = markCls } },
            },
        };
        stmts.Add(new EX_LetBool
        {
            VariableExpression = LVarP(pTargetMarked),
            AssignmentExpression = hasMarkCall,
        });
        stmts.Add(LetBoolCallMath(asset, uber, pTargetUnmarked, notBoolFn, LVarP(pTargetMarked)));

        // Refresh block target (entered only when already Marked).
        var refreshStmt = Context(asset,
            ReadProp(asset, LVarP(pTargetStats), acStatsCls, "BattleBuffComponent"),
            new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "GetActiveBuffsByClass"),
                Parameters = new KismetExpression[]
                {
                    new EX_ObjectConst { Value = markCls },
                    LVarP(pActiveMarks),
                },
            });
        JIf(new EX_JumpIfNot { BooleanExpression = LVarP(pTargetUnmarked) }, refreshStmt);

        // Unmarked target: spawn a fresh Mark and activate it on the target.
        stmts.Add(new EX_LetObj
        {
            VariableExpression = LVarP(pMark),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = spawnObjectFn,
                Parameters = new KismetExpression[]
                {
                    new EX_ObjectConst { Value = markCls },
                    new EX_Self(),
                },
            },
        });
        stmts.Add(Context(asset, LVarP(pTargetStats),
            new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "ActivateBuff"),
                Parameters = new KismetExpression[]
                {
                    LVarP(pMark),
                    new EX_ByteConst { Value = 4 },
                    LVar(asset, uber, "K2Node_Event_CharacterStats"),
                    LVarP(pActivateOk),
                },
            }));
        Jmp(new EX_Jump { CodeOffset = 0 }, notifyStmt);

        // Already Marked target: find the existing Mark buff and reset its hit count to 1.
        stmts.Add(refreshStmt);
        stmts.Add(new EX_Let
        {
            Value = LocalPtr(asset, uber, "CM_ActiveMarkCount"),
            Variable = LVarP(pActiveCount),
            Expression = Context(asset,
                new EX_ObjectConst { Value = arrayLibCdo },
                new EX_FinalFunction
                {
                    StackNode = arrayLenFn,
                    Parameters = new KismetExpression[] { LVarP(pActiveMarks) },
                },
                RValuePointer: LocalPtr(asset, uber, "CM_ActiveMarkCount")),
        });
        stmts.Add(LetBoolCallMath(asset, uber, pHasActive, greaterIntFn,
            LVarP(pActiveCount), new EX_IntConst { Value = 0 }));
        JIf(new EX_JumpIfNot { BooleanExpression = LVarP(pHasActive) }, notifyStmt);

        // Index = 0; Array_Get(ActiveMarks, 0, out Wrapper)
        stmts.Add(new EX_Let
        {
            Value = LocalPtr(asset, uber, "CM_OutIndex"),
            Variable = LVarP(pOutIndex),
            Expression = new EX_IntConst { Value = 0 },
        });
        stmts.Add(Context(asset,
            new EX_ObjectConst { Value = arrayLibCdo },
            new EX_FinalFunction
            {
                StackNode = arrayGetFn,
                Parameters = new KismetExpression[]
                {
                    LVarP(pActiveMarks), LVarP(pOutIndex), LVarP(pWrapper),
                },
            }));
        // ExistingMark = Wrapper.BattleBuffInstance
        stmts.Add(new EX_Let
        {
            Value = LocalPtr(asset, uber, "CM_ExistingMark"),
            Variable = LVarP(pExistingMark),
            Expression = ReadProp(asset, LVarP(pWrapper), wrapperCls, "BattleBuffInstance"),
        });
        // ExistingMark.SetHitCountToRemoveMark(1)
        stmts.Add(Context(asset, LVarP(pExistingMark),
            new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "SetHitCountToRemoveMark"),
                Parameters = new KismetExpression[] { new EX_IntConst { Value = 1 } },
            }));

        stmts.Add(notifyStmt);
        stmts.Add(ret);
        stmts.Add(new EX_EndOfScript());

        uint pos = 0;
        var offsets = new Dictionary<KismetExpression, uint>(ReferenceEqualityComparer.Instance);
        foreach (var s in stmts) { offsets[s] = pos; pos += (uint)s.GetSize(asset); }
        foreach (var (jump, target) in fixups)
        {
            if (!offsets.TryGetValue(target, out var to))
                throw new InvalidDataException("ClockMark target not laid out");
            switch (jump)
            {
                case EX_Jump j: j.CodeOffset = to; break;
                case EX_JumpIfNot jn: jn.CodeOffset = to; break;
            }
        }
        uint handlerOff = offsets[stmts[1]];
        uber.ScriptBytecode = stmts.ToArray();
        uber.ScriptBytecodeSize = (int)pos;
        MayhemFixKit.RecalcContextSkips(asset, uber);
        ValidateJumps(asset, uber, "ClockMark");
        SetUbergraphEntry(asset, uber, "OnCharacterTurnStart", handlerOff);
        SetUbergraphEntry(asset, uber, "SupernovaAOE", offsets[ret]);
    }

    // ══════════════════════ Rotting Mark ══════════════════════

    private static void CreateRottingMark(string modDir, Pictos15Support.PictoSpec spec)
    {
        const string buffStem = "BP_LU_RottingMark_Buff";
        var buffDest = Path.Combine(modDir, "Sandfall/Content/Gameplay/Buffs/GenericBuff", buffStem + ".uasset");
        CloneRottingMarkBuff(modDir, buffDest, buffStem);
        Pictos15Support.Create(modDir, spec, patchBp: asset => PatchRottingMarkBp(asset, buffStem));
    }

    private static void CloneRottingMarkBuff(string modDir, string dest, string stem)
    {
        PictosCreateKit.EnsureExtracted("BP_BattleBuff_Inverted");
        var src = FileCopy.FindTablesAsset("BP_BattleBuff_Inverted.uasset")
            ?? throw new FileNotFoundException("BP_BattleBuff_Inverted.uasset");
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        PictosCreateKit.CopyPair(src, dest);
        var asset = PictosCreateKit.OpenAsset(dest);
        PictosCreateKit.RetargetPackage(asset, dest, "BP_BattleBuff_Inverted", stem);

        // Strip the Inverted presentation (VFX/material/tutorial/sound/feedback)
        // and make the clone a quiet, self-expiring Mark rider.
        // Unverified in-game: exact heal paths (Regen/boss/overheal/lifesteal) and
        // whether a cleanse that ignores buff Type can still remove this hidden
        // rider while Mark persists. Type=NewEnumerator3 matches passive/hidden
        // buffs and is expected to keep it off visible status bars/cleanses, but
        // that UI/cleanse filter is not yet tested in-game.
        NeutralizeRottingMarkBuffGraph(asset);

        // Mark-gate ProcessHeal: if the holder no longer has Mark, leave the heal untouched.
        var healFn = Fn(asset, "ProcessHeal");
        PatchProcessHealMarkGate(asset, healFn);
        Pictos15Support.SetCdoText(asset, "Rotting Mark",
            "Marked enemies cannot be healed.");

        // Neutralize CDO presentation: no Inverted icon and use the passive/hidden
        // buff Type so it does not register as a visible/cleansable debuff. The
        // lifecycle is tied to Mark by OnCharacterTurnStart (MarkBuffForRemoval).
        foreach (var export in asset.Exports.OfType<NormalExport>())
        {
            if (!export.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal)) continue;
            foreach (var p in export.Data)
            {
                var n = DataTableEditor.CleanName(p.Name);
                if (n == "Icon" && p is ObjectPropertyData op)
                    op.Value = FPackageIndex.FromRawIndex(0);
                else if (n == "Type")
                {
                    if (p is EnumPropertyData ep)
                        ep.Value = FName.FromString(asset, "NewEnumerator3");
                    else if (p is BytePropertyData bp)
                    {
                        bp.ByteType = BytePropertyType.FName;
                        bp.EnumValue = FName.FromString(asset, "NewEnumerator3");
                    }
                }
            }
        }
        asset.Write(dest);
    }

    /// <summary>
    /// Replaces BP_BattleBuff_Inverted's presentation ubergraph with minimal
    /// parent-only ActivateBuff/DeactivateBuff calls and a Mark-lifecycle
    /// OnCharacterTurnStart (removes itself once the holder no longer has Mark).
    /// PlayInvertedVFX becomes a no-op return. This drops the Inverted
    /// feedback popup, SFX, material negative overlay, tutorial card and VFX.
    /// </summary>
    private static void NeutralizeRottingMarkBuffGraph(UAsset asset)
    {
        var uber = Uber(asset);
        EnsureLocal(asset, uber, "EntryPoint", new FGenericProperty
        {
            SerializedType = N(asset, "IntProperty"), ElementSize = 4,
        });
        var markCls = EnsureBlueprintClass(asset, MarkBuffPkg, MarkBuffCls);
        var acStatsCls = EnsureBlueprintClass(asset,
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats",
            "AC_jRPG_CharacterBattleStats_C");
        var buffBaseCls = EnsureBlueprintClass(asset,
            "/Game/Gameplay/Buffs/BP_BattleBuffInstance", "BP_BattleBuffInstance_C");
        var parentActivate = FindImport(asset, "ActivateBuff");
        var parentDeactivate = FindImport(asset, "DeactivateBuff");
        var pHasMark = AddLocal(asset, uber, "RM_BuffHasMark", BoolProp(asset));

        var ret = new EX_Return { ReturnExpression = new EX_Nothing() };
        var stmts = new List<KismetExpression>
        {
            new EX_ComputedJump { CodeOffsetExpression = LVar(asset, uber, "EntryPoint") },
        };
        var fixups = new List<(KismetExpression Jump, KismetExpression Target)>();

        // ActivateBuff block: only parent activation (no FX/feedback/material).
        var activateStmt = new EX_LocalFinalFunction
        {
            StackNode = parentActivate,
            Parameters = new KismetExpression[] { LVar(asset, uber, "K2Node_Event_CharacterStats_1") },
        };
        stmts.Add(activateStmt);
        var actJump = new EX_Jump { CodeOffset = 0 };
        stmts.Add(actJump);
        fixups.Add((actJump, ret));

        // DeactivateBuff block: only parent deactivation (no material reset loop).
        var deactivateStmt = new EX_LocalFinalFunction
        {
            StackNode = parentDeactivate,
            Parameters = Array.Empty<KismetExpression>(),
        };
        stmts.Add(deactivateStmt);
        var deactJump = new EX_Jump { CodeOffset = 0 };
        stmts.Add(deactJump);
        fixups.Add((deactJump, ret));

        // OnCharacterTurnStart block: remove self when the holder no longer has Mark.
        var statsProp = PropPtr(asset, buffBaseCls, "TargetCharacterStats");
        var bbProp = PropPtr(asset, acStatsCls, "BattleBuffComponent");
        var bbRead = new EX_Context
        {
            ObjectExpression = new EX_InstanceVariable { Variable = ClonePtr(asset, statsProp) },
            RValuePointer = ClonePtr(asset, bbProp),
            ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(asset, bbProp) },
        };
        var hasCall = new EX_Context
        {
            ObjectExpression = bbRead,
            RValuePointer = LocalPtr(asset, uber, "RM_BuffHasMark"),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "HasBuffOfClass"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = markCls } },
            },
        };
        var turnStartStmt = new EX_LetBool
        {
            VariableExpression = LVarP(pHasMark),
            AssignmentExpression = hasCall,
        };
        stmts.Add(turnStartStmt);
        var removeStmt = new EX_LocalVirtualFunction
        {
            VirtualFunctionName = N(asset, "MarkBuffForRemoval"),
            Parameters = Array.Empty<KismetExpression>(),
        };
        var jifRemove = new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = LVarP(pHasMark) };
        stmts.Add(jifRemove);
        fixups.Add((jifRemove, removeStmt));
        var turnJumpRet = new EX_Jump { CodeOffset = 0 };
        stmts.Add(turnJumpRet);
        fixups.Add((turnJumpRet, ret));
        stmts.Add(removeStmt);
        stmts.Add(ret);
        stmts.Add(new EX_EndOfScript());

        var offsets = new Dictionary<KismetExpression, uint>(ReferenceEqualityComparer.Instance);
        uint pos = 0;
        foreach (var st in stmts) { offsets[st] = pos; pos += (uint)st.GetSize(asset); }
        foreach (var (jump, target) in fixups)
        {
            if (!offsets.TryGetValue(target, out var to))
                throw new InvalidDataException("RottingMarkBuff target not laid out");
            switch (jump)
            {
                case EX_Jump j: j.CodeOffset = to; break;
                case EX_JumpIfNot jn: jn.CodeOffset = to; break;
            }
        }
        uber.ScriptBytecode = stmts.ToArray();
        uber.ScriptBytecodeSize = (int)pos;
        MayhemFixKit.RecalcContextSkips(asset, uber);
        ValidateJumps(asset, uber, "RottingMarkBuff/ExecuteUbergraph");
        SetUbergraphEntry(asset, uber, "ActivateBuff", offsets[activateStmt]);
        SetUbergraphEntry(asset, uber, "DeactivateBuff", offsets[deactivateStmt]);
        SetUbergraphEntry(asset, uber, "OnCharacterTurnStart", offsets[turnStartStmt]);

        // Hit/consume VFX helper becomes a pure no-op return.
        var vfxFn = Fn(asset, "PlayInvertedVFX");
        var vfxStmts = new KismetExpression[]
        {
            new EX_Return { ReturnExpression = new EX_Nothing() },
            new EX_EndOfScript(),
        };
        uint vfxSize = 0;
        foreach (var st in vfxStmts) vfxSize += (uint)st.GetSize(asset);
        vfxFn.ScriptBytecode = vfxStmts;
        vfxFn.ScriptBytecodeSize = (int)vfxSize;
    }

    private static void PatchProcessHealMarkGate(UAsset asset, FunctionExport fn)
    {
        var markCls = EnsureBlueprintClass(asset, MarkBuffPkg, MarkBuffCls);
        var acStatsCls = EnsureBlueprintClass(asset,
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats",
            "AC_jRPG_CharacterBattleStats_C");
        var buffBaseCls = EnsureBlueprintClass(asset,
            "/Game/Gameplay/Buffs/BP_BattleBuffInstance", "BP_BattleBuffInstance_C");

        var pHasMark = AddUniqueBool(asset, fn, "RM_HasMark");
        var old = fn.ScriptBytecode?.ToList()
            ?? throw new InvalidDataException("Inverted ProcessHeal missing bytecode");
        if (old.Count < 10 || old[^1] is not EX_EndOfScript)
            throw new InvalidDataException("Inverted ProcessHeal unexpected shape");

        // Vanilla Inverted layout:
        //   [0..5]  already-prevented / zero-amount early out and guards
        //   [6]     Heal.IsPrevented = true
        //   [7..]   Reason == 1 gate, damage builder, VFX and flow juggling
        //   [-3..]  DummyOut = false; Return; EndOfScript
        // Rotting Mark keeps only the heal denial: insert a Mark gate before
        // setting IsPrevented and delete the reason/damage/VFX block entirely.
        const int setPreventedIdx = 6;
        if (old[setPreventedIdx] is not EX_LetBool preventedLet
            || preventedLet.VariableExpression is not EX_Context pc
            || pc.ObjectExpression is not EX_LocalVariable plv || LocalName(plv) != "Heal"
            || PtrName(pc.RValuePointer) != "IsPrevented"
            || preventedLet.AssignmentExpression is not EX_True)
            throw new InvalidDataException("Inverted ProcessHeal prevent-heal assignment not found");

        int endObjIdx = old.Count - 3;
        if (old[endObjIdx] is not EX_LetBool)
            throw new InvalidDataException("Inverted ProcessHeal cleanup statement not found");

        // Build Mark-presence gate: only deny the heal while the holder is
        // still Marked. Once Mark is gone, fall through to cleanup/return and
        // leave the heal untouched.
        var statsProp = PropPtr(asset, buffBaseCls, "TargetCharacterStats");
        var bbProp = PropPtr(asset, acStatsCls, "BattleBuffComponent");
        var bbRead = new EX_Context
        {
            // canonical chain: self.TargetCharacterStats.BattleBuffComponent
            ObjectExpression = new EX_InstanceVariable { Variable = ClonePtr(asset, statsProp) },
            RValuePointer = ClonePtr(asset, bbProp),
            ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(asset, bbProp) },
        };
        var hasCall = new EX_Context
        {
            ObjectExpression = bbRead,
            RValuePointer = LocalPtr(asset, fn, "RM_HasMark"),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "HasBuffOfClass"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = markCls } },
            },
        };
        var letHas = new EX_LetBool
        {
            VariableExpression = LVarP(pHasMark),
            AssignmentExpression = hasCall,
        };
        var skip = new EX_JumpIfNot
        {
            CodeOffset = 0,
            BooleanExpression = LVarP(pHasMark),
        };

        // Record old statement offsets by identity before dropping the damage
        // branch so retained jumps can be remapped onto the new layout.
        var oldStart = new Dictionary<KismetExpression, uint>(ReferenceEqualityComparer.Instance);
        var oldOffsetToStmt = new Dictionary<uint, KismetExpression>();
        {
            uint p = 0;
            foreach (var s in old)
            {
                oldStart[s] = p;
                oldOffsetToStmt[p] = s;
                p += (uint)s.GetSize(asset);
            }
        }

        var neu = new List<KismetExpression>();
        neu.AddRange(old.Take(setPreventedIdx));
        neu.AddRange(new KismetExpression[] { letHas, skip });
        neu.Add(old[setPreventedIdx]);
        neu.Add(old[endObjIdx]);       // DummyOut = false
        neu.Add(old[endObjIdx + 1]);   // Return
        neu.Add(old[endObjIdx + 2]);   // EndOfScript

        var newStart = new Dictionary<KismetExpression, uint>(ReferenceEqualityComparer.Instance);
        {
            uint p = 0;
            foreach (var s in neu)
            {
                newStart[s] = p;
                p += (uint)s.GetSize(asset);
            }
            fn.ScriptBytecode = neu.ToArray();
            fn.ScriptBytecodeSize = (int)p;
        }
        skip.CodeOffset = newStart[old[endObjIdx]];

        foreach (var s in neu)
        {
            if (!oldStart.ContainsKey(s)) continue;
            MayhemFixKit.Walk(new[] { s }, e =>
            {
                switch (e)
                {
                    case EX_Jump j when oldOffsetToStmt.TryGetValue(j.CodeOffset, out var jo)
                                         && newStart.TryGetValue(jo, out var nj):
                        j.CodeOffset = nj; break;
                    case EX_JumpIfNot jn when !ReferenceEquals(jn, skip)
                        && oldOffsetToStmt.TryGetValue(jn.CodeOffset, out var jno)
                        && newStart.TryGetValue(jno, out var njn):
                        jn.CodeOffset = njn; break;
                    case EX_PushExecutionFlow pf when oldOffsetToStmt.TryGetValue(pf.PushingAddress, out var pfo)
                        && newStart.TryGetValue(pfo, out var npf):
                        pf.PushingAddress = npf; break;
                }
            });
        }
        MayhemFixKit.RecalcContextSkips(asset, fn);
        ValidateJumps(asset, fn, "RottingMarkBuff/ProcessHeal");
    }

    private static void PatchRottingMarkBp(UAsset asset, string buffStem)
    {
        var spec = Specs.First(s => s.Id == "RottingMark");
        Pictos15Support.SetCdoText(asset, spec.DisplayName, spec.Description);
        var uber = Uber(asset);
        EnsureLocal(asset, uber, "EntryPoint", new FGenericProperty
        {
            SerializedType = FName.FromString(asset, "IntProperty"), ElementSize = 4,
        });
        var markCls = EnsureBlueprintClass(asset, MarkBuffPkg, MarkBuffCls);
        var rotBufCls = EnsureBlueprintClass(asset,
            "/Game/Gameplay/Buffs/GenericBuff/" + buffStem, buffStem + "_C");
        var baseCls = EnsureBlueprintClass(asset,
            "/Game/jRPGTemplate/Blueprints/Basics/BP_jRPG_Character_Battle_Base",
            "BP_jRPG_Character_Battle_Base_C");
        var acStatsCls = EnsureBlueprintClass(asset,
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats",
            "AC_jRPG_CharacterBattleStats_C");
        var buffBaseCls = EnsureBlueprintClass(asset,
            "/Game/Gameplay/Buffs/BP_BattleBuffInstance", "BP_BattleBuffInstance_C");
        var actionCls = EnsureBlueprintClass(asset,
            "/Game/Gameplay/Battle/Action_AddBuff", "Action_AddBuff_C");
        var getObjClassFn = FindImport(asset, "GetObjectClass");
        var equalClassFn = FindImport(asset, "EqualEqual_ClassClass");
        var spawnObjectFn = EnsureKismetFn(asset, "GameplayStatics", "SpawnObject");
        var notBoolFn = EnsureKismetFn(asset, "KismetMathLibrary", "Not_PreBool");

        var pClassName = ExistingLocal(asset, uber, "CallFunc_GetObjectClass_ReturnValue");
        var pEqual = AddLocal(asset, uber, "RM_IsMark", BoolProp(asset));
        var pTargetStats = AddLocal(asset, uber, "RM_TargetStats", new FObjectProperty
        {
            SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
            PropertyClass = acStatsCls,
        });
        var pBase = AddLocal(asset, uber, "RM_Base", new FObjectProperty
        {
            SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
            PropertyClass = baseCls,
        });
        var pBaseValid = AddLocal(asset, uber, "RM_BaseValid", BoolProp(asset));
        var pIsPlayer = AddLocal(asset, uber, "RM_IsPlayerTeam", BoolProp(asset));
        var pNotPlayer = AddLocal(asset, uber, "RM_NotPlayerTeam", BoolProp(asset));
        var pSpawned = AddLocal(asset, uber, "RM_SpawnedBuff", new FObjectProperty
        {
            SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
            PropertyClass = rotBufCls,
        });
        var pActOk = AddLocal(asset, uber, "RM_ActivateOk", BoolProp(asset));
        var pHasDebuff = AddLocal(asset, uber, "RM_HasDebuff", BoolProp(asset));
        var pNotHasDebuff = AddLocal(asset, uber, "RM_NotHasDebuff", BoolProp(asset));

        var body = new List<KismetExpression>();
        var ret = new EX_Return { ReturnExpression = new EX_Nothing() };

        // if (GetObjectClass(BuffAddAction.BuffInstance) != BP_BattleBuff_Marked_C) return;
        body.Add(new EX_LetObj
        {
            VariableExpression = LVarP(pClassName),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = getObjClassFn,
                Parameters = new KismetExpression[] { ReadProp(asset, LVar(asset, uber, "K2Node_Event_BuffAddAction"), actionCls, "BuffInstance") },
            },
        });
        body.Add(new EX_LetBool
        {
            VariableExpression = LVarP(pEqual),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = equalClassFn,
                Parameters = new KismetExpression[]
                {
                    LVarP(pClassName),
                    new EX_ObjectConst { Value = markCls },
                },
            },
        });
        body.Add(new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = LVarP(pEqual) });

        // TargetStats = GetTargetCharacter(BuffAddAction)
        body.Add(Context(asset, LVar(asset, uber, "K2Node_Event_BuffAddAction"),
            new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "GetTargetCharacter"),
                Parameters = new KismetExpression[] { LVarP(pTargetStats) },
            }));

        // GetCharacterBattleBase(TargetStats, out Base, out Valid)
        body.Add(Context(asset, LVarP(pTargetStats),
            new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "GetCharacterBattleBase"),
                Parameters = new KismetExpression[] { LVarP(pBase), LVarP(pBaseValid) },
            }));
        body.Add(new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = LVarP(pBaseValid) });

        // IsPlayerTeam = Base.IsPlayerTeamCharacter()
        body.Add(Context(asset, LVarP(pBase),
            new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "IsPlayerTeamCharacter"),
                Parameters = new KismetExpression[] { LVarP(pIsPlayer) },
            }));
        body.Add(LetBoolCallMath(asset, uber, pNotPlayer, notBoolFn, LVarP(pIsPlayer)));
        body.Add(new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = LVarP(pNotPlayer) });

        // if target already has RottingMark debuff, skip (no duplicate stacking).
        var targetBc = ReadProp(asset, LVarP(pTargetStats), acStatsCls, "BattleBuffComponent");
        var hasDebuffCall = new EX_Context
        {
            ObjectExpression = targetBc,
            RValuePointer = LocalPtr(asset, uber, "RM_HasDebuff"),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "HasBuffOfClass"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = rotBufCls } },
            },
        };
        body.Add(new EX_LetBool
        {
            VariableExpression = LVarP(pHasDebuff),
            AssignmentExpression = hasDebuffCall,
        });
        body.Add(LetBoolCallMath(asset, uber, pNotHasDebuff, notBoolFn, LVarP(pHasDebuff)));
        body.Add(new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = LVarP(pNotHasDebuff) });

        // Spawned = SpawnObject(RottingMarkBuff, Self)
        body.Add(new EX_LetObj
        {
            VariableExpression = LVarP(pSpawned),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = spawnObjectFn,
                Parameters = new KismetExpression[]
                {
                    new EX_ObjectConst { Value = rotBufCls },
                    new EX_Self(),
                },
            },
        });

        // ActivateBuff(Spawned, 4, TargetCharacterStats, out Ok)
        var targetStatsInst = new EX_InstanceVariable
        {
            Variable = PropPtr(asset, buffBaseCls, "TargetCharacterStats"),
        };
        body.Add(Context(asset, LVarP(pTargetStats),
            new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "ActivateBuff"),
                Parameters = new KismetExpression[]
                {
                    LVarP(pSpawned),
                    new EX_ByteConst { Value = 4 },
                    targetStatsInst,
                    LVarP(pActOk),
                },
            }));

        var stmts = new List<KismetExpression>
        {
            new EX_ComputedJump { CodeOffsetExpression = LVar(asset, uber, "EntryPoint") },
        };
        stmts.AddRange(body);
        stmts.Add(ret);
        stmts.Add(new EX_EndOfScript());
        uint handlerOff;
        {
            uint pos = 0;
            var offs = new Dictionary<KismetExpression, uint>();
            foreach (var s in stmts) { offs[s] = pos; pos += (uint)s.GetSize(asset); }
            handlerOff = offs[stmts[1]];
            uint retOff = offs[ret];
            foreach (var s in stmts)
                MayhemFixKit.Walk(new[] { s }, e =>
                {
                    if (e is EX_JumpIfNot jn && jn.CodeOffset == 0) jn.CodeOffset = retOff;
                });
            uber.ScriptBytecode = stmts.ToArray();
            uber.ScriptBytecodeSize = (int)pos;
        }
        MayhemFixKit.RecalcContextSkips(asset, uber);
        ValidateJumps(asset, uber, "RottingMark");
        SetUbergraphEntry(asset, uber, "ProcessAddBuffAction", handlerOff);
    }

    // ══════════════════════ Bound Mark ══════════════════════

    private static void PatchBoundMarkBp(UAsset asset, string id, double multiplier)
    {
        // Untested runtime ordering notes:
        //  - Bound Mark runs from the OnCharacterReceivedDamages listener and
        //    checks the wearer's Mark buff there. The Mark buff's own
        //    OnCharacterReceivedDamages listener decrements/removes Mark; normal
        //    play should see Mark still present (passive activated at battle start
        //    before any battle Mark), but listener ordering on a Mark-consuming or
        //    lethal hit is unverified in-game.
        //  - ReceivedDamages is the post-clamp effective HP damage passed by
        //    NotifyListeners (BattleDamages.CurrentInputDamages_Base overridden
        //    with ReduceHP.EffectiveDamage).
        var spec = Specs.First(s => s.Id == id);
        Pictos15Support.SetCdoText(asset, spec.DisplayName, spec.Description);
        var uber = Uber(asset);

        // Reuse HealingMark's existing class bool CanHealThisTurn as a synchronous
        // re-entrancy guard around the echo-damage loop (avoids Bound Mark
        // recursing if DealDamages re-enters this listener).
        KismetPropertyPointer? guardPtrTpl = null;
        foreach (var st in uber.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (guardPtrTpl is null && e is EX_InstanceVariable iv
                    && PtrName(iv.Variable) == "CanHealThisTurn")
                    guardPtrTpl = iv.Variable;
            });
        if (guardPtrTpl is null)
            throw new InvalidDataException("BoundMark: donor CanHealThisTurn guard property missing");
        KismetExpression GuardRead() => new EX_InstanceVariable { Variable = ClonePtr(asset, guardPtrTpl!) };
        EX_LetBool GuardSet(bool v) => new EX_LetBool
        {
            VariableExpression = new EX_InstanceVariable { Variable = ClonePtr(asset, guardPtrTpl!) },
            AssignmentExpression = v ? new EX_True() : new EX_False(),
        };

        EnsureLocal(asset, uber, "EntryPoint", new FGenericProperty
        {
            SerializedType = FName.FromString(asset, "IntProperty"), ElementSize = 4,
        });
        var markCls = EnsureBlueprintClass(asset, MarkBuffPkg, MarkBuffCls);
        var baseCls = EnsureBlueprintClass(asset,
            "/Game/jRPGTemplate/Blueprints/Basics/BP_jRPG_Character_Battle_Base",
            "BP_jRPG_Character_Battle_Base_C");
        var bmCls = EnsureBlueprintClass(asset,
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_BattleManager",
            "AC_jRPG_BattleManager_C");
        var acStatsCls = EnsureBlueprintClass(asset,
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats",
            "AC_jRPG_CharacterBattleStats_C");
        var builderCls = EnsureBlueprintClass(asset,
            "/Game/Gameplay/Battle/BP_BattleDamageBuilder", "BP_BattleDamageBuilder_C");
        var damagesCls = EnsureBlueprintClass(asset,
            "/Game/Gameplay/Battle/BP_BattleDamages", "BP_BattleDamages_C");
        var ifaceCls = EnsureBlueprintClass(asset,
            "/Game/Gameplay/Battle/IBattleDamageSource", "IBattleDamageSource_C");
        var buffBaseCls = EnsureBlueprintClass(asset,
            "/Game/Gameplay/Buffs/BP_BattleBuffInstance", "BP_BattleBuffInstance_C");
        var libDefault = FindImport(asset, "Default__FL_jRPG_CustomFunctionLibrary_C");
        var helpersCdo = EnsureDefaultObject(asset, "/Game/Gameplay/Battle/FL_BattleHelpers",
            "Default__FL_BattleHelpers_C", "FL_BattleHelpers_C", "/Game/Gameplay/Battle/FL_BattleHelpers");
        var arrayLibCdo = EnsureDefaultObject(asset, "/Script/Engine",
            "Default__KismetArrayLibrary", "KismetArrayLibrary", "/Script/Engine");
        var arrayLengthFn = EnsureKismetFn(asset, "KismetArrayLibrary", "Array_Length");
        var arrayGetFn = EnsureKismetFn(asset, "KismetArrayLibrary", "Array_Get");
        var greaterDblFn = EnsureKismetFn(asset, "KismetMathLibrary", "Greater_DoubleDouble");
        var multiplyDblFn = EnsureKismetFn(asset, "KismetMathLibrary", "Multiply_DoubleDouble");
        var greaterIntFn = EnsureKismetFn(asset, "KismetMathLibrary", "Greater_IntInt");
        var lessIntFn = EnsureKismetFn(asset, "KismetMathLibrary", "Less_IntInt");
        var addIntFn = EnsureKismetFn(asset, "KismetMathLibrary", "Add_IntInt");
        var notBoolFn = EnsureKismetFn(asset, "KismetMathLibrary", "Not_PreBool");

        var pWearer = AddLocal(asset, uber, "BM_TargetIsWearer", BoolProp(asset));
        var pMarked = AddLocal(asset, uber, "BM_WearerMarked", BoolProp(asset));
        var pHasDamage = AddLocal(asset, uber, "BM_HasDamage", BoolProp(asset));
        var pNotEchoing = AddLocal(asset, uber, "BM_NotEchoing", BoolProp(asset));
        var pElemDead = AddLocal(asset, uber, "BM_ElemDead", BoolProp(asset));
        var pElemAlive = AddLocal(asset, uber, "BM_ElemAlive", BoolProp(asset));
        var pBm = AddLocal(asset, uber, "BM_BattleManager", new FObjectProperty
        {
            SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
            PropertyClass = bmCls,
        });
        var pEnemies = AddLocal(asset, uber, "BM_Enemies", new FArrayProperty
        {
            SerializedType = FName.FromString(asset, "ArrayProperty"), ElementSize = 16,
            Inner = new FObjectProperty
            {
                SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
                PropertyClass = baseCls,
            },
        });
        var pLength = AddLocal(asset, uber, "BM_EnemiesLength", new FGenericProperty
        {
            SerializedType = FName.FromString(asset, "IntProperty"), ElementSize = 4,
        });
        var pCounter = AddLocal(asset, uber, "BM_LoopCounter", new FGenericProperty
        {
            SerializedType = FName.FromString(asset, "IntProperty"), ElementSize = 4,
        });
        var pIndex = AddLocal(asset, uber, "BM_ArrayIndex", new FGenericProperty
        {
            SerializedType = FName.FromString(asset, "IntProperty"), ElementSize = 4,
        });
        var pLoopCond = AddLocal(asset, uber, "BM_LoopCond", BoolProp(asset));
        var pElem = AddLocal(asset, uber, "BM_Elem", new FObjectProperty
        {
            SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
            PropertyClass = baseCls,
        });
        var pElemMarked = AddLocal(asset, uber, "BM_ElemMarked", BoolProp(asset));
        var pElemStats = AddLocal(asset, uber, "BM_ElemStats", new FObjectProperty
        {
            SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
            PropertyClass = acStatsCls,
        });
        var pDamageSource = AddLocal(asset, uber, "BM_DamageSource", new FInterfaceProperty
        {
            SerializedType = FName.FromString(asset, "InterfaceProperty"), ElementSize = 16,
            InterfaceClass = ifaceCls,
        });
        var pAmount = AddLocal(asset, uber, "BM_Amount", new FGenericProperty
        {
            SerializedType = FName.FromString(asset, "DoubleProperty"), ElementSize = 8,
        });
        var pBuilder = AddLocal(asset, uber, "BM_Builder", new FObjectProperty
        {
            SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
            PropertyClass = builderCls,
        });
        var pHasHit = AddLocal(asset, uber, "BM_HasHit", BoolProp(asset));
        var pBattleDamages = AddLocal(asset, uber, "BM_OutBattleDamages", new FObjectProperty
        {
            SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8,
            PropertyClass = damagesCls,
        });

        var stmts = new List<KismetExpression>();
        var fixups = new List<(KismetExpression Jump, KismetExpression Target)>();
        void JIf(EX_JumpIfNot j, KismetExpression target) { stmts.Add(j); fixups.Add((j, target)); }
        void Jmp(EX_Jump j, KismetExpression target) { stmts.Add(j); fixups.Add((j, target)); }

        stmts.Add(new EX_ComputedJump { CodeOffsetExpression = LVar(asset, uber, "EntryPoint") });

        var ret = new EX_Return { ReturnExpression = new EX_Nothing() };
        var resetGuard = GuardSet(false);

        // if (!IsBuffTarget(TargetCharacter)) return;
        stmts.Add(new EX_LocalVirtualFunction
        {
            VirtualFunctionName = N(asset, "IsBuffTarget"),
            Parameters = new KismetExpression[]
            {
                LVar(asset, uber, "K2Node_Event_TargetCharacter"),
                LVarP(pWearer),
            },
        });
        JIf(new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = LVarP(pWearer) }, ret);

        // WearerMarked = TargetCharacter.BattleBuffComponent.HasBuffOfClass(Marked)
        var wearerBc = ReadProp(asset, LVar(asset, uber, "K2Node_Event_TargetCharacter"),
            acStatsCls, "BattleBuffComponent");
        var wearerMarkedCall = new EX_Context
        {
            ObjectExpression = wearerBc,
            RValuePointer = LocalPtr(asset, uber, "BM_WearerMarked"),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "HasBuffOfClass"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = markCls } },
            },
        };
        stmts.Add(new EX_LetBool
        {
            VariableExpression = LVarP(pMarked),
            AssignmentExpression = wearerMarkedCall,
        });
        JIf(new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = LVarP(pMarked) }, ret);

        // HasDamage = ReceivedDamages > 0
        stmts.Add(LetBoolCallMath(asset, uber, pHasDamage, greaterDblFn,
            LVar(asset, uber, "K2Node_Event_ReceivedDamages"), new EX_DoubleConst { Value = 0.0 }));
        JIf(new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = LVarP(pHasDamage) }, ret);

        // Re-entrancy guard: if an echo is already resolving, drop this nested event.
        stmts.Add(LetBoolCallMath(asset, uber, pNotEchoing, notBoolFn, GuardRead()));
        JIf(new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = LVarP(pNotEchoing) }, ret);
        stmts.Add(GuardSet(true));

        // Amount = ReceivedDamages * multiplier
        stmts.Add(new EX_Let
        {
            Value = LocalPtr(asset, uber, "BM_Amount"),
            Variable = LVarP(pAmount),
            Expression = new EX_CallMath
            {
                StackNode = multiplyDblFn,
                Parameters = new KismetExpression[]
                {
                    LVar(asset, uber, "K2Node_Event_ReceivedDamages"),
                    new EX_DoubleConst { Value = multiplier },
                },
            },
        });

        // DamageSource = ObjToInterfaceCast(TargetCharacter)
        stmts.Add(new EX_Let
        {
            Value = EmptyPtr(),
            Variable = LVarP(pDamageSource),
            Expression = new EX_ObjToInterfaceCast
            {
                ClassPtr = ifaceCls,
                Target = LVar(asset, uber, "K2Node_Event_TargetCharacter"),
            },
        });

        // BM = GetBattleManager(Self)
        stmts.Add(new EX_LetObj
        {
            VariableExpression = LVarP(pBm),
            AssignmentExpression = Context(asset,
                new EX_ObjectConst { Value = libDefault },
                new EX_LocalVirtualFunction
                {
                    VirtualFunctionName = N(asset, "GetBattleManager"),
                    Parameters = new KismetExpression[] { new EX_Self() },
                },
                RValuePointer: LocalPtr(asset, uber, "BM_BattleManager")),
        });

        // Enemies = BM.Enemies
        stmts.Add(new EX_Let
        {
            Value = LocalPtr(asset, uber, "BM_Enemies"),
            Variable = LVarP(pEnemies),
            Expression = ReadProp(asset, LVarP(pBm), bmCls, "Enemies"),
        });

        // Length = Array_Length(Enemies)
        stmts.Add(new EX_Let
        {
            Value = LocalPtr(asset, uber, "BM_EnemiesLength"),
            Variable = LVarP(pLength),
            Expression = Context(asset,
                new EX_ObjectConst { Value = arrayLibCdo },
                new EX_FinalFunction
                {
                    StackNode = arrayLengthFn,
                    Parameters = new KismetExpression[] { LVarP(pEnemies) },
                },
                RValuePointer: LocalPtr(asset, uber, "BM_EnemiesLength")),
        });

        // Counter = 0; Index = 0
        stmts.Add(new EX_Let
        {
            Value = LocalPtr(asset, uber, "BM_LoopCounter"),
            Variable = LVarP(pCounter),
            Expression = new EX_IntConst { Value = 0 },
        });
        stmts.Add(new EX_Let
        {
            Value = LocalPtr(asset, uber, "BM_ArrayIndex"),
            Variable = LVarP(pIndex),
            Expression = new EX_IntConst { Value = 0 },
        });
        // Jump into loop condition check
        var loopCondStmt = new EX_LetBool
        {
            VariableExpression = LVarP(pLoopCond),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = lessIntFn,
                Parameters = new KismetExpression[] { LVarP(pCounter), LVarP(pLength) },
            },
        };
        Jmp(new EX_Jump { CodeOffset = 0 }, loopCondStmt);
        stmts.Add(loopCondStmt);
        JIf(new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = LVarP(pLoopCond) }, resetGuard);

        // Index = Counter
        stmts.Add(new EX_Let
        {
            Value = LocalPtr(asset, uber, "BM_ArrayIndex"),
            Variable = LVarP(pIndex),
            Expression = LVarP(pCounter),
        });

        // Array_Get(Enemies, Index, out Elem)
        stmts.Add(Context(asset,
            new EX_ObjectConst { Value = arrayLibCdo },
            new EX_FinalFunction
            {
                StackNode = arrayGetFn,
                Parameters = new KismetExpression[]
                {
                    LVarP(pEnemies), LVarP(pIndex), LVarP(pElem),
                },
            }));

        // ElemStats = Elem.AC_jRPG_CharacterStats
        stmts.Add(new EX_Let
        {
            Value = LocalPtr(asset, uber, "BM_ElemStats"),
            Variable = LVarP(pElemStats),
            Expression = ReadProp(asset, LVarP(pElem), baseCls, "AC_jRPG_CharacterStats"),
        });

        // ElemMarked = ElemStats.BattleBuffComponent.HasBuffOfClass(Marked)
        var elemBc = ReadProp(asset, LVarP(pElemStats), acStatsCls, "BattleBuffComponent");
        var elemMarkedCall = new EX_Context
        {
            ObjectExpression = elemBc,
            RValuePointer = LocalPtr(asset, uber, "BM_ElemMarked"),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "HasBuffOfClass"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = markCls } },
            },
        };
        stmts.Add(new EX_LetBool
        {
            VariableExpression = LVarP(pElemMarked),
            AssignmentExpression = elemMarkedCall,
        });

        // continueTarget: Counter++ then jump loopCond
        var nextCounterStmt = new EX_Let
        {
            Value = LocalPtr(asset, uber, "BM_LoopCounter"),
            Variable = LVarP(pCounter),
            Expression = new EX_CallMath
            {
                StackNode = addIntFn,
                Parameters = new KismetExpression[] { LVarP(pCounter), new EX_IntConst { Value = 1 } },
            },
        };
        JIf(new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = LVarP(pElemMarked) }, nextCounterStmt);

        // Skip dead targets: IsDead() -> ElemAlive = !IsDead; if not alive continue.
        var isDeadCall = new EX_Context
        {
            ObjectExpression = LVarP(pElemStats),
            RValuePointer = LocalPtr(asset, uber, "BM_ElemDead"),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "IsDead"),
                Parameters = Array.Empty<KismetExpression>(),
            },
        };
        stmts.Add(new EX_LetBool
        {
            VariableExpression = LVarP(pElemDead),
            AssignmentExpression = isDeadCall,
        });
        stmts.Add(LetBoolCallMath(asset, uber, pElemAlive, notBoolFn, LVarP(pElemDead)));
        JIf(new EX_JumpIfNot { CodeOffset = 0, BooleanExpression = LVarP(pElemAlive) }, nextCounterStmt);

        // Builder = MakeDamageBuilder(TargetStats, element, multiplier, breakbar, source, reason, debug, Self)
        stmts.Add(new EX_LetObj
        {
            VariableExpression = LVarP(pBuilder),
            AssignmentExpression = Context(asset,
                new EX_ObjectConst { Value = helpersCdo },
                new EX_LocalVirtualFunction
                {
                    VirtualFunctionName = N(asset, "MakeDamageBuilder"),
                    Parameters = new KismetExpression[]
                    {
                        ReadProp(asset, LVarP(pElem), baseCls, "AC_jRPG_CharacterStats"),
                        new EX_ByteConst { Value = 6 }, // Physical
                        new EX_DoubleConst { Value = 1.0 },
                        new EX_DoubleConst { Value = 1.0 },
                        LVarP(pDamageSource),
                        new EX_ByteConst { Value = 6 }, // Lumina reason
                        new EX_StringConst { Value = "Bound Mark" },
                        new EX_Self(),
                    },
                },
                RValuePointer: LocalPtr(asset, uber, "BM_Builder")),
        });

        // Builder.AddStraightDamageFlat(Amount, true, false, "Bound Mark")
        stmts.Add(Context(asset, LVarP(pBuilder),
            new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "AddStraightDamageFlat"),
                Parameters = new KismetExpression[]
                {
                    LVarP(pAmount),
                    new EX_True(),
                    new EX_False(),
                    new EX_StringConst { Value = "Bound Mark" },
                },
            }));

        // Builder.DealDamages(out HasHit, out BattleDamages)
        stmts.Add(Context(asset, LVarP(pBuilder),
            new EX_LocalVirtualFunction
            {
                VirtualFunctionName = N(asset, "DealDamages"),
                Parameters = new KismetExpression[]
                {
                    LVarP(pHasHit), LVarP(pBattleDamages),
                },
            }));

        stmts.Add(nextCounterStmt);
        var backJump = new EX_Jump { CodeOffset = 0 };
        stmts.Add(backJump);
        fixups.Add((backJump, loopCondStmt));

        stmts.Add(resetGuard);
        stmts.Add(ret);
        stmts.Add(new EX_EndOfScript());

        // Layout and resolve fixups.
        uint pos = 0;
        var offs = new Dictionary<KismetExpression, uint>();
        foreach (var s in stmts) { offs[s] = pos; pos += (uint)s.GetSize(asset); }
        foreach (var (jump, target) in fixups)
        {
            if (!offs.TryGetValue(target, out var targetOff))
                throw new InvalidDataException("BoundMark target not in layout");
            switch (jump)
            {
                case EX_Jump j: j.CodeOffset = targetOff; break;
                case EX_JumpIfNot jn: jn.CodeOffset = targetOff; break;
            }
        }
        uber.ScriptBytecode = stmts.ToArray();
        uber.ScriptBytecodeSize = (int)pos;
        MayhemFixKit.RecalcContextSkips(asset, uber);
        ValidateJumps(asset, uber, "BoundMark");
        uint handlerOff = offs[stmts[1]];
        uint retOff = offs[ret];
        SetUbergraphEntry(asset, uber, "OnCharacterReceivedDamages", handlerOff);
        SetUbergraphEntry(asset, uber, "OnCharacterTurnStart", retOff);
    }

    // ══════════════════════ helpers ══════════════════════

    private static UAsset Open(string path)
    {
        var map = DataTableEditor.Mappings;
        return map is not null
            ? new UAsset(path, EngineVersion.VER_UE5_4, map)
            : new UAsset(path, EngineVersion.VER_UE5_4);
    }

    private static FName N(UAsset a, string s) => FName.FromString(a, s);

    private static FunctionExport Uber(UAsset asset) =>
        asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal))
        ?? throw new InvalidDataException("ubergraph not found");

    private static FunctionExport Fn(UAsset asset, string name) =>
        asset.Exports.OfType<FunctionExport>().FirstOrDefault(f => f.ObjectName.ToString() == name)
        ?? throw new InvalidDataException("function not found: " + name);

    private static KismetPropertyPointer LocalPtr(UAsset asset, FunctionExport fn, string name) =>
        new(new FFieldPath(new[] { N(asset, name) }, FPackageIndex.FromExport(asset.Exports.IndexOf(fn))));

    private static KismetPropertyPointer PropPtr(UAsset asset, FPackageIndex owner, string name) =>
        new(new FFieldPath(new[] { N(asset, name) }, owner));

    private static KismetPropertyPointer ClonePtr(UAsset asset, KismetPropertyPointer p)
    {
        var path = (p.New?.Path ?? Array.Empty<FName>()).Select(n => N(asset, n.ToString())).ToArray();
        return new KismetPropertyPointer(new FFieldPath(path, p.New?.ResolvedOwner!));
    }

    private static KismetPropertyPointer EmptyPtr() =>
        new(new FFieldPath(Array.Empty<FName>(), FPackageIndex.FromRawIndex(0)));

    private static EX_LocalVariable LVar(UAsset asset, FunctionExport fn, string name) =>
        new() { Variable = LocalPtr(asset, fn, name) };

    private static EX_LocalVariable LVarP(KismetPropertyPointer p) => new() { Variable = p };

    private static EX_Context Context(UAsset asset, KismetExpression obj, KismetExpression ctx,
        KismetPropertyPointer? RValuePointer = null) =>
        new()
        {
            ObjectExpression = obj,
            ContextExpression = ctx,
            RValuePointer = RValuePointer ?? EmptyPtr(),
        };

    private static EX_Context ReadProp(UAsset asset, KismetExpression obj, FPackageIndex owner, string prop)
    {
        var ptr = PropPtr(asset, owner, prop);
        return new EX_Context
        {
            ObjectExpression = obj,
            RValuePointer = ptr,
            ContextExpression = new EX_InstanceVariable { Variable = ClonePtr(asset, ptr) },
        };
    }

    private static FBoolProperty BoolProp(UAsset a) => new()
    {
        SerializedType = N(a, "BoolProperty"), ElementSize = 1,
        FieldSize = 1, ByteOffset = 0, ByteMask = 1, FieldMask = 255,
        NativeBool = true,
    };

    private static FProperty ShallowCloneProp(FProperty p)
    {
        var m = typeof(FProperty).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (FProperty)m.Invoke(p, null)!;
    }

    private static void NormalizeArrayDim(FProperty prop)
    {
        prop.ArrayDim = EArrayDim.TArray;
        if (prop is FArrayProperty array && array.Inner is not null) NormalizeArrayDim(array.Inner);
    }

    private static KismetPropertyPointer EnsureLocal(UAsset asset, FunctionExport fn, string name, FProperty prop)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        var existing = props.FirstOrDefault(p => p.Name.ToString() == name);
        if (existing is null)
        {
            prop.Name = N(asset, name);
            if (prop is FArrayProperty far && far.Inner is not null)
            {
                far.Inner.Name = prop.Name;
                if (far.Inner is FArrayProperty innerArr && innerArr.Inner is not null)
                    innerArr.Inner.Name = prop.Name;
            }
            prop.PropertyFlags = EPropertyFlags.CPF_None;
            prop.RepIndex = 0;
            NormalizeArrayDim(prop);
            props.Add(prop);
            fn.LoadedProperties = props.ToArray();
        }
        else NormalizeArrayDim(existing);
        return LocalPtr(asset, fn, name);
    }

    private static KismetPropertyPointer AddLocal(UAsset asset, FunctionExport fn, string name, FProperty prop) =>
        EnsureLocal(asset, fn, name, prop);

    private static KismetPropertyPointer ExistingLocal(UAsset asset, FunctionExport fn, string name)
    {
        var p = (fn.LoadedProperties ?? Array.Empty<FProperty>())
            .FirstOrDefault(x => x.Name.ToString() == name)
            ?? throw new InvalidDataException($"local {name} missing in {fn.ObjectName}");
        NormalizeArrayDim(p);
        return LocalPtr(asset, fn, name);
    }

    private static KismetPropertyPointer AddUniqueBool(UAsset asset, FunctionExport fn, string name) =>
        AddLocal(asset, fn, name, BoolProp(asset));

    private static FPackageIndex FindImport(UAsset asset, string objectName)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
            if (asset.Imports[i].ObjectName.ToString() == objectName)
                return FPackageIndex.FromImport(i);
        throw new InvalidDataException("import not found: " + objectName);
    }

    private static FPackageIndex? TryFindImport(UAsset asset, string objectName, string? className = null)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() != objectName) continue;
            if (className is not null && imp.ClassName.ToString() != className) continue;
            return FPackageIndex.FromImport(i);
        }
        return null;
    }

    private static FPackageIndex EnsureBlueprintClass(UAsset asset, string packagePath, string className)
    {
        var existing = TryFindImport(asset, className, "BlueprintGeneratedClass")
            ?? TryFindImport(asset, className);
        if (existing is not null) return existing;
        var pkg = TryFindImport(asset, packagePath, "Package")
            ?? asset.AddImport(new Import("/Script/CoreUObject", "Package",
                FPackageIndex.FromRawIndex(0), packagePath, false, asset));
        return asset.AddImport(new Import("/Script/Engine", "BlueprintGeneratedClass",
            pkg, className, false, asset));
    }

    private static FPackageIndex EnsureKismetFn(UAsset asset, string library, string functionName)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() != functionName) continue;
            if (!imp.OuterIndex.IsImport()) continue;
            var outer = asset.Imports[Math.Abs(imp.OuterIndex.Index) - 1];
            if (outer.ObjectName.ToString() == library) return FPackageIndex.FromImport(i);
        }
        // Clone a sibling under the same library.
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (!imp.OuterIndex.IsImport()) continue;
            var outer = asset.Imports[Math.Abs(imp.OuterIndex.Index) - 1];
            if (outer.ObjectName.ToString() != library) continue;
            if (imp.ClassName.ToString() != "Object" && imp.ClassName.ToString() != "Function") continue;
            return asset.AddImport(new Import(
                imp.ClassPackage.ToString(), imp.ClassName.ToString(), imp.OuterIndex,
                functionName, false, asset));
        }
        // No sibling: build the library class import and a CoreUObject Object function import.
        FPackageIndex? libClass = TryFindImport(asset, library, "Class");
        if (libClass is null)
        {
            var enginePkg = TryFindImport(asset, "/Script/Engine", "Package")
                ?? asset.AddImport(new Import("/Script/CoreUObject", "Package",
                    FPackageIndex.FromRawIndex(0), "/Script/Engine", false, asset));
            libClass = asset.AddImport(new Import("/Script/CoreUObject", "Class",
                enginePkg, library, false, asset));
        }
        return asset.AddImport(new Import("/Script/CoreUObject", "Object",
            libClass, functionName, false, asset));
    }

    private static FPackageIndex EnsureDefaultObject(UAsset asset, string packagePath,
        string objectName, string className, string classPackage)
    {
        var existing = TryFindImport(asset, objectName);
        if (existing is not null) return existing;
        var pkg = TryFindImport(asset, packagePath, "Package")
            ?? asset.AddImport(new Import("/Script/CoreUObject", "Package",
                FPackageIndex.FromRawIndex(0), packagePath, false, asset));
        return asset.AddImport(new Import(classPackage, className, pkg, objectName, false, asset));
    }

    private static EX_LetBool LetBoolCallMath(UAsset asset, FunctionExport fn,
        KismetPropertyPointer lhs, FPackageIndex callFn, params KismetExpression[] args)
    {
        return new EX_LetBool
        {
            VariableExpression = LVarP(lhs),
            AssignmentExpression = new EX_CallMath { StackNode = callFn, Parameters = args },
        };
    }

    private static void SetUbergraphEntry(UAsset asset, FunctionExport uber, string functionName, uint offset)
    {
        var fn = Fn(asset, functionName);
        if (fn.ScriptBytecode is null) throw new InvalidDataException(functionName + " has no bytecode");
        int uberIdx = asset.Exports.IndexOf(uber);
        bool set = false;
        foreach (var st in fn.ScriptBytecode)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is not EX_FinalFunction ff) return;
                if (ff.StackNode.IsImport()) return;
                if (Math.Abs(ff.StackNode.Index) - 1 != uberIdx) return;
                foreach (var p in ff.Parameters)
                    if (p is EX_IntConst ic) { ic.Value = (int)offset; set = true; }
            });
        if (!set) throw new InvalidDataException("no ubergraph entry const in " + functionName);
    }

    private static void ValidateJumps(UAsset asset, FunctionExport fn, string tag)
    {
        var starts = new HashSet<uint>();
        uint pos = 0;
        foreach (var st in fn.ScriptBytecode!) { starts.Add(pos); pos += (uint)st.GetSize(asset); }
        var bad = new List<string>();
        uint p = 0;
        foreach (var st in fn.ScriptBytecode!)
            st.Visit(asset, ref p, (e, _) =>
            {
                switch (e)
                {
                    case EX_Jump j when !starts.Contains(j.CodeOffset): bad.Add($"Jump->{j.CodeOffset}"); break;
                    case EX_JumpIfNot jn when !starts.Contains(jn.CodeOffset): bad.Add($"JumpIfNot->{jn.CodeOffset}"); break;
                    case EX_PushExecutionFlow pf when !starts.Contains(pf.PushingAddress): bad.Add($"PushFlow->{pf.PushingAddress}"); break;
                    case EX_SwitchValue sv:
                        if (!starts.Contains(sv.EndGotoOffset)) bad.Add($"SwitchEnd->{sv.EndGotoOffset}");
                        if (sv.Cases != null)
                            for (int i = 0; i < sv.Cases.Length; i++)
                                if (!starts.Contains(sv.Cases[i].NextOffset)) bad.Add($"SwitchCase->{sv.Cases[i].NextOffset}");
                        break;
                }
            });
        if (bad.Count > 0)
            throw new InvalidDataException($"[batch05:{tag}] {fn.ObjectName} has dangling targets: {string.Join(", ", bad)}");
    }

    private static void RemapTargets(UAsset asset, KismetExpression expr, Dictionary<uint, uint> map)
    {
        MayhemFixKit.Walk(new[] { expr }, e =>
        {
            switch (e)
            {
                case EX_Jump j when map.TryGetValue(j.CodeOffset, out var nj): j.CodeOffset = nj; break;
                case EX_JumpIfNot jn when map.TryGetValue(jn.CodeOffset, out var njn): jn.CodeOffset = njn; break;
                case EX_PushExecutionFlow pf when map.TryGetValue(pf.PushingAddress, out var np): pf.PushingAddress = np; break;
                case EX_SwitchValue sv:
                    if (map.TryGetValue(sv.EndGotoOffset, out var nsv)) sv.EndGotoOffset = nsv;
                    if (sv.Cases != null)
                        for (int i = 0; i < sv.Cases.Length; i++)
                            if (map.TryGetValue(sv.Cases[i].NextOffset, out var nc))
                                sv.Cases[i] = new FKismetSwitchCase(sv.Cases[i].CaseIndexValueTerm, nc, sv.Cases[i].CaseTerm);
                    break;
            }
        });
    }
}
