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
/// 1.5 Batch 07: Burn/Status core pictos, Drunken Master, Fumble Strike, and the
/// confirmed global Dizzy 10% per-hit miss change.
/// </summary>
public static class Picto15Batch07Kit
{
    public const string BatchName = "1.5 Batch 07 — Burn/Status core + Dizzy miss";

    public static readonly Pictos15Support.PictoSpec[] Specs =
    {
        new("BurningHeart1", "Burning Heart I",
            "Deal 5% more Fire damage while Burning.",
            3, 1, new[] { "Burn", "Damage", "Element" },
            "BP_LU_25PercentMoreDamageOnBurnEnemies"),
        new("BurningHeart2", "Burning Heart II",
            "Deal 10% more Fire damage while Burning.",
            5, 2, new[] { "Burn", "Damage", "Element" },
            "BP_LU_25PercentMoreDamageOnBurnEnemies"),
        new("BurningHeart3", "Burning Heart III",
            "Deal 15% more Fire damage while Burning.",
            8, 3, new[] { "Burn", "Damage", "Element" },
            "BP_LU_25PercentMoreDamageOnBurnEnemies"),
        new("BurningHeart4", "Burning Heart IV",
            "Deal 20% more Fire damage while Burning.",
            10, 4, new[] { "Burn", "Damage", "Element" },
            "BP_LU_25PercentMoreDamageOnBurnEnemies"),
        new("BurningHeart5", "Burning Heart V",
            "Deal 25% more Fire damage while Burning.",
            15, 5, new[] { "Burn", "Damage", "Element" },
            "BP_LU_25PercentMoreDamageOnBurnEnemies"),
        new("Backdraft", "Backdraft",
            "When an enemy hits you while Burning, apply Burn to the attacker equal to your Level ÷ 3 (minimum 1).",
            3, 1, new[] { "Burn", "StatusEffects" },
            "BP_LU_Foretell_ApplyBurnOnHitTakenOnSun"),
        new("ImmolatingDeath", "Immolating Death",
            "When killed while Burning, deal 1x damage to all enemies. Each Burn stack increases damage by 10%, compounding.",
            25, 1, new[] { "Burn", "Death", "Damage" },
            "BP_LU_DeathBomb"),
        new("ScheduledNap", "Scheduled Nap",
            "Once every 3 turns, apply Exhaust to yourself for 1 turn and Regen for 2 turns.",
            3, 1, new[] { "StatusEffects", "Buff", "Heal" },
            "BP_LU_Warming"),
        new("FireEater", "Fire Eater",
            "At turn start, consume 2 of your Burn stacks to gain 1 AP. Once per turn.",
            5, 1, new[] { "Burn", "AP", "StatusEffects" },
            "BP_LU_SelfBurnButDmg+"),
        new("DrunkenMaster", "Drunken Master",
            "Gain 3 AP whenever you miss while Dizzy.",
            3, 1, new[] { "AP", "StatusEffects", "Luck" },
            "BP_LU_25PercentMoreDamageOnBurnEnemies"),
    };

    private static readonly float[] BurningHeartPct = { 0.05f, 0.10f, 0.15f, 0.20f, 0.25f };

    /// <summary>English source text for the global Dizzy miss-chance description.</summary>
    public const string DizzyDescriptionKey = "BUFF_Dizzy_Description";
    public const string DizzyDescriptionEnglish =
        "The character's aim is shakier. Skills and Base Attacks have a 10% chance to miss.";

    public static IEnumerable<(string Id, string DisplayName)> CreatedPictos =>
        Specs.Select(s => (s.Id, s.DisplayName));

    public const string BackdraftId = "Backdraft";
    public const string BackdraftLevelDivisorKey = "Backdraft_LevelDivisor";
    private const double BackdraftLevelDivisor = 3.0;

    public static readonly string[] Parked =
    {
        "Fumble Strike — pending safe on-miss skill-rate damage redirection implementation",
    };

    public static int Apply(string modDir)
    {
        // Global Dizzy/DamageReason patch is not a picto row and is not counted
        // in the returned picto count.
        ApplyGlobalDizzyAndDrunkenMaster(modDir);

        int n = 0;
        for (int i = 0; i < 5; i++)
        {
            var spec = Specs[i];
            float pct = BurningHeartPct[i];
            Pictos15Support.Create(modDir, spec,
                patchBp: asset => PatchBurningHeart(asset, spec.Id, pct),
                replacements: new[] { ("BurnAffinity_DamageIncrease", spec.Id + "_DamageIncrease") });
            EnsureBalancingFloat(modDir, "BurnAffinity_DamageIncrease", spec.Id + "_DamageIncrease", pct);
            n++;
        }

        var bdSpec = Specs.First(s => s.Id == BackdraftId);
        Pictos15Support.Create(modDir, bdSpec,
            patchBp: asset => PatchBackdraft(asset, BackdraftId),
            replacements: new[] { ("Foretell_ApplyBurnOnHitTakenOnSun_BurnStackAmount", BackdraftLevelDivisorKey) });
        EnsureBalancingFloat(modDir, "Foretell_ApplyBurnOnHitTakenOnSun_BurnStackAmount",
            BackdraftLevelDivisorKey, (float)BackdraftLevelDivisor);
        n++;

        // ImmolatingDeath: no balancing row is needed after the fixed DeathBomb
        // multiplier read is removed and replaced with 1.1 ^ BurnStacks.
        var idSpec = Specs.First(s => s.Id == "ImmolatingDeath");
        Pictos15Support.Create(modDir, idSpec, patchBp: PatchImmolatingDeath);
        n++;

        var napSpec = Specs.First(s => s.Id == "ScheduledNap");
        Pictos15Support.Create(modDir, napSpec, patchBp: PatchScheduledNap);
        n++;

        var feSpec = Specs.First(s => s.Id == "FireEater");
        Pictos15Support.Create(modDir, feSpec,
            patchBp: PatchFireEater,
            replacements: new[] { ("SelfBurnButDmg+", "FireEater") });
        n++;

        // Drunken Master itself is a real inert passive marker; its miss
        // trigger lives in the global accuracy-miss hook because the vanilla
        // buff instance API has no on-miss event. Scope: Skills/Base Attacks
        // (DamageReason 1/4) that fail the accuracy roll in TryRoll; Free Aim
        // misses and other miss paths are not covered.
        var dmSpec = Specs.First(s => s.Id == "DrunkenMaster");
        Pictos15Support.Create(modDir, dmSpec, patchBp: asset =>
        {
            MakeCdoNameInline(asset);
            var fn = asset.Exports.OfType<FunctionExport>()
                .FirstOrDefault(f => f.ObjectName.ToString() == "ProcessDealtRawDamages");
            if (fn is not null) NeutralizeOutBoolFunction(asset, fn);
        });
        n++;
        return n;
    }

    public static void Verify(string modDir, Action<bool, string> check)
    {
        // ── Shared table staging for item/definition/icon/ST checks ──
        var pePath = PictosCreateKit.FindAsset(modDir, "DT_PassiveEffects.uasset");
        var defPath = PictosCreateKit.FindAsset(modDir, "DT_PictosDefinitions.uasset");
        var itemsPath = PictosCreateKit.FindAsset(modDir, "DT_jRPG_Items.uasset");
        var compositePath = PictosCreateKit.FindAsset(modDir, "DT_jRPG_Items_Composite.uasset");
        var iconPath = PictosCreateKit.FindAsset(modDir, "DT_PictoIcons.uasset");
        var stPath = PictosCreateKit.FindAsset(modDir, "ST_PassiveEffects.uasset");
        var balPath = PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset");
        var pe = pePath is not null ? JObject.Parse(new DataTableEditor(pePath).Dump()) : null;
        var defs = defPath is not null ? JObject.Parse(new DataTableEditor(defPath).Dump()) : null;
        var items = itemsPath is not null ? JObject.Parse(new DataTableEditor(itemsPath).Dump()) : null;
        var composite = compositePath is not null ? JObject.Parse(new DataTableEditor(compositePath).Dump()) : null;
        var balJson = balPath is not null ? JObject.Parse(new DataTableEditor(balPath).Dump()) : null;
        DataTableEditor? iconEd = iconPath is not null ? new DataTableEditor(iconPath) : null;
        var stDict = stPath is not null ? DataTableEditor.OpenStringTable(stPath) : null;

        // ── Global Dizzy + Drunken Master hook in BP_BattleDamages ──
        var bdPath = PictosCreateKit.FindAsset(modDir, "BP_BattleDamages.uasset");
        check(bdPath is not null, "Dizzy: BP_BattleDamages staged");
        if (bdPath is not null)
        {
            var a = Open(bdPath);
            VerifyCanonicalCalls(a, check, "Dizzy/BP_BattleDamages", new[]
            {
                ("KismetMathLibrary", "EqualEqual_ByteByte"),
                ("KismetMathLibrary", "BooleanOR"),
                ("KismetMathLibrary", "BooleanAND"),
                ("KismetMathLibrary", "Not_PreBool"),
                ("KismetMathLibrary", "Greater_DoubleDouble"),
                ("KismetMathLibrary", "RandomFloat"),
            });
            var fn = a.Exports.OfType<FunctionExport>()
                .FirstOrDefault(f => f.ObjectName.ToString() == "TryRollEnemyDodgeFromStats");
            check(fn?.ScriptBytecode is not null, "Dizzy: TryRollEnemyDodgeFromStats present");
            if (fn?.ScriptBytecode is not null)
            {
                int dizzy = 0, drunken = 0, gainAp = 0, tenPct = 0, twentyPct = 0, hasBuff = 0;
                int reason1 = 0, reason4 = 0;
                bool retTrue = false, retFalse = false;
                MayhemFixKit.Walk(fn.ScriptBytecode, e =>
                {
                    if (e is EX_ObjectConst oc && oc.Value.IsImport())
                    {
                        var nm = oc.Value.ToImport(a).ObjectName.ToString();
                        if (nm == "BP_BattleBuff_Dizzy_C") dizzy++;
                        if (nm == "BP_LU_DrunkenMaster_C") drunken++;
                    }
                    if (e is EX_LocalVirtualFunction vf)
                    {
                        if (vf.VirtualFunctionName.ToString() == "HasBuffOfClass") hasBuff++;
                        if (vf.VirtualFunctionName.ToString() == "GainAP"
                            && vf.Parameters is { Length: 2 }
                            && vf.Parameters[0] is EX_IntConst ic && ic.Value == 3
                            && vf.Parameters[1] is EX_ByteConst bc && bc.Value == 9)
                            gainAp++;
                    }
                    if (e is EX_CallMath cm && cm.StackNode.IsImport()
                        && cm.StackNode.ToImport(a).ObjectName.ToString() == "EqualEqual_ByteByte"
                        && cm.Parameters is { Length: 2 }
                        && cm.Parameters[0] is EX_InstanceVariable iv
                        && PartyFiveKit.FieldName(iv.Variable) == "DamageReason"
                        && cm.Parameters[1] is EX_ByteConst reasonByte)
                    {
                        if (reasonByte.Value == 1) reason1++;
                        if (reasonByte.Value == 4) reason4++;
                    }
                    if (e is EX_LetBool lb && lb.VariableExpression is EX_LocalOutVariable lo
                        && PartyFiveKit.FieldName(lo.Variable) == "ReturnValue")
                    {
                        if (lb.AssignmentExpression is EX_True) retTrue = true;
                        if (lb.AssignmentExpression is EX_False) retFalse = true;
                    }
                    if (e is EX_DoubleConst dc)
                    {
                        if (Math.Abs(dc.Value - 0.9) < 1e-9) tenPct++;
                        if (Math.Abs(dc.Value - 0.2) < 1e-9) twentyPct++;
                    }
                });
                check(dizzy >= 1, "Dizzy: BattleDamages miss roll checks BP_BattleBuff_Dizzy_C");
                check(tenPct >= 1, "Dizzy: 10% miss threshold present (roll > 0.9)");
                check(twentyPct >= 1, "Dizzy: vanilla 20% flying-target accuracy-dodge roll preserved");
                check(reason1 >= 1 && reason4 >= 1, "Dizzy: miss roll is gated to Skill (1) / BaseAttack (4)");
                check(retTrue && retFalse, "Dizzy: TryRoll returns true on miss and false otherwise");
                check(drunken >= 1, "Drunken Master: miss hook checks BP_LU_DrunkenMaster_C");
                check(gainAp >= 1, "Drunken Master: miss hook grants 3 AP");
                check(hasBuff >= 3, "Dizzy/Drunken Master: HasBuffOfClass checks present");
                try { PartyFiveKit.VerifyJumps(a, fn); check(true, "Dizzy: TryRoll jump targets valid"); }
                catch (Exception ex) { check(false, "Dizzy: TryRoll jump targets valid (" + ex.Message + ")"); }
            }
        }

        // ── Dizzy description + selected-language localization ──
        var dizzyPath = PictosCreateKit.FindAsset(modDir, "BP_BattleBuff_Dizzy.uasset");
        check(dizzyPath is not null, "Dizzy: BP_BattleBuff_Dizzy staged");
        if (dizzyPath is not null)
        {
            var a = Open(dizzyPath);
            var cdo = a.Exports.OfType<NormalExport>()
                .FirstOrDefault(e => e.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal));
            var desc = cdo?.Data.OfType<TextPropertyData>()
                .FirstOrDefault(p => DataTableEditor.CleanName(p.Name) == "Description");
            var dtext = desc is null ? "" : (desc.CultureInvariantString?.ToString() ?? desc.Value?.ToString() ?? "");
            var expected = ModLocalization.Inline(DizzyDescriptionKey, DizzyDescriptionEnglish);
            check(desc is not null && desc.HistoryType == TextHistoryType.None
                && dtext == expected && dtext.Contains("10%", StringComparison.Ordinal),
                "Dizzy: description matches selected-language text (" + ModLocalization.Current.Code + ")");
        }
        foreach (var lang in ModLocalization.Supported)
        {
            var vals = ModLocalization.InlineValues(lang.Code);
            check(vals.TryGetValue(DizzyDescriptionKey, out var text) && !string.IsNullOrWhiteSpace(text),
                "Dizzy: inline localization catalog " + lang.Code + " has " + DizzyDescriptionKey);
        }

        // ── Generic per-row presence: items, passive, definition, icon, ST ──
        check(Specs.Length == 10, "Batch 07 has 10 implemented picto rows");
        foreach (var spec in Specs)
        {
            var id = spec.Id;
            var bp = PictosCreateKit.FindAsset(modDir, "BP_LU_" + id + ".uasset");
            var da = PictosCreateKit.FindAsset(modDir, "DA_GearPictos_" + id + ".uasset");
            check(bp is not null, id + " BP written");
            check(da is not null, id + " DA written");
            check(pe?[id]?["LuminaCost"]?.Value<int?>() == spec.LuminaCost,
                id + " DT_PassiveEffects LuminaCost=" + spec.LuminaCost);
            var cats = pe?[id]?["Categories"] as JArray;
            var got = cats?.Select(x => x.ToString().Split("::").Last()).ToHashSet(StringComparer.Ordinal)
                ?? new HashSet<string>();
            var wantTags = spec.Tags.Select(Pictos15Support.TagEnum).ToHashSet(StringComparer.Ordinal);
            check(got.SetEquals(wantTags), id + " tags match");
            var buffs = pe?[id]?["BattleBuffs"]?.ToString() ?? "";
            check(buffs.Contains("BP_LU_" + id, StringComparison.Ordinal)
                && buffs.Contains("Passives/Picto15", StringComparison.Ordinal),
                id + " passive row points at Picto15 clone");
            var defRow = defs?[id];
            check(defRow != null && defRow["BaseStatMultipliers"] is JObject statsObj
                && statsObj.Properties().Any(p => p.Value.Value<float?>() > 0f)
                && defRow["ChromaValueMultiplier"]?.Value<float?>() > 0f,
                id + " DT_PictosDefinitions row has stats/chroma");
            var itemRow = items?[id];
            check(itemRow != null && itemRow.ToString().Contains("DA_GearPictos_" + id, StringComparison.Ordinal),
                id + " DT_jRPG_Items row points at its DA");
            var compRow = composite?[id];
            check(compRow != null && compRow.ToString().Contains("DA_GearPictos_" + id, StringComparison.Ordinal),
                id + " DT_jRPG_Items_Composite row points at its DA");
            check(iconEd?.HasRow(id) == true, id + " DT_PictoIcons row present");
            check(stDict != null
                && stDict.TryGetValue($"PASSIVE_{id}_Name", out var stName) && !string.IsNullOrWhiteSpace(stName)
                && stDict.TryGetValue($"PASSIVE_{id}_Description", out var stDesc) && !string.IsNullOrWhiteSpace(stDesc),
                id + " ST_PassiveEffects Name/Description keys present");
            if (bp is not null)
            {
                var a = Open(bp);
                check(a.GetNameMapIndexList().Any(n => n?.Value == "BP_LU_" + id + "_C"),
                    id + " BP defines its own class");
            }
        }

        // ── Burning Heart: self-Burn + final-element Fire gate + own balancing row ──
        for (int i = 0; i < 5; i++)
        {
            var spec = Specs[i];
            var bp = PictosCreateKit.FindAsset(modDir, "BP_LU_" + spec.Id + ".uasset");
            if (bp is null) continue;
            var a = Open(bp);
            VerifyCanonicalCalls(a, check, spec.Id, new[] { ("KismetMathLibrary", "EqualEqual_ByteByte") });
            var fn = a.Exports.OfType<FunctionExport>()
                .FirstOrDefault(f => f.ObjectName.ToString() == "ProcessDealtRawDamages");
            int srcGet = 0, tgtGet = 0, burnCheck = 0, getter = 0, getterLocal = 0, fireCmp = 0;
            int key = 0, inputElemRefs = 0;
            if (fn?.ScriptBytecode is not null)
            {
                MayhemFixKit.Walk(fn.ScriptBytecode, e =>
                {
                    if (e is EX_LocalVirtualFunction vf)
                    {
                        if (vf.VirtualFunctionName.ToString() == "GetSourceCharacter") srcGet++;
                        if (vf.VirtualFunctionName.ToString() == "GetTargetCharacter") tgtGet++;
                        if (vf.VirtualFunctionName.ToString() == "GetFinalBaseElement")
                        {
                            getter++;
                            if (vf.Parameters is { Length: 1 } && vf.Parameters[0] is EX_LocalVariable lv
                                && PartyFiveKit.FieldName(lv.Variable) == "E33BHFinalElement") getterLocal++;
                        }
                        if (vf.VirtualFunctionName.ToString() == "HasBuffOfClass" && vf.Parameters.Length == 1
                            && vf.Parameters[0] is EX_ObjectConst oc && oc.Value.IsImport()
                            && oc.Value.ToImport(a).ObjectName.ToString() == "BP_BattleBuff_Burn_C") burnCheck++;
                    }
                    if (e is EX_InstanceVariable iv && PartyFiveKit.FieldName(iv.Variable) == "InputAttackElement")
                        inputElemRefs++;
                    if (e is EX_NameConst nc && nc.Value.ToString() == spec.Id + "_DamageIncrease") key++;
                    if (e is EX_CallMath cm && cm.StackNode.IsImport()
                        && cm.StackNode.ToImport(a).ObjectName.ToString() == "EqualEqual_ByteByte"
                        && cm.Parameters is { Length: 2 }
                        && cm.Parameters[0] is EX_LocalVariable lv2
                        && PartyFiveKit.FieldName(lv2.Variable) == "E33BHFinalElement"
                        && cm.Parameters[1] is EX_ByteConst bc && bc.Value == 2) fireCmp++;
                });
                try { PartyFiveKit.VerifyJumps(a, fn); check(true, spec.Id + ": jump targets valid"); }
                catch (Exception ex) { check(false, spec.Id + ": jump targets valid (" + ex.Message + ")"); }
            }
            check(srcGet >= 1 && tgtGet == 0, spec.Id + " checks wearer's own Burn status");
            check(burnCheck >= 1, spec.Id + " HasBuffOfClass(Burn) present");
            check(getter >= 1 && getterLocal >= 1, spec.Id + " calls GetFinalBaseElement(out local)");
            check(fireCmp >= 1, spec.Id + " compares final element byte to Fire (2)");
            check(inputElemRefs == 0, spec.Id + " no direct InputAttackElement read remains");
            check(LocalClean(fn, "E33BHFinalElement"), spec.Id + " E33BHFinalElement local metadata clean");
            check(key >= 1, spec.Id + " uses its own balancing key");
            check(balJson?[spec.Id + "_DamageIncrease"]?["FloatValue"]?.Value<float?>() is float bv
                && Math.Abs(bv - BurningHeartPct[i]) < 1e-5,
                spec.Id + " balancing value = " + BurningHeartPct[i]);
        }

        // ── Backdraft: Source != Target, enemy team, Burn gate, attacker-targeted
        // level-scaled Burn ((Level / 3), minimum 1) with its own divisor row ──
        var bdBp = PictosCreateKit.FindAsset(modDir, "BP_LU_Backdraft.uasset");
        check(bdBp is not null, "Backdraft BP written");
        if (bdBp is not null)
        {
            var a = Open(bdBp);
            VerifyCanonicalCalls(a, check, "Backdraft", new[]
            {
                ("KismetMathLibrary", "NotEqual_ByteByte"),
                ("KismetMathLibrary", "NotEqual_ObjectObject"),
                ("KismetMathLibrary", "Conv_IntToDouble"),
                ("KismetMathLibrary", "Divide_DoubleDouble"),
                ("KismetMathLibrary", "FTrunc"),
                ("KismetMathLibrary", "GreaterEqual_IntInt"),
                ("KismetMathLibrary", "SelectInt"),
            });
            var fn = a.Exports.OfType<FunctionExport>()
                .FirstOrDefault(f => f.ObjectName.ToString() == "ProcessReceivedRawDamages");
            int srcGet = 0, tgtGet = 0, burnCheck = 0, changeStacks = 0, changeTarget = 0, reason2 = 0;
            int neqSelf = 0, getTeam = 0, teamCmp = 0, spawnSrc = 0, foretell = 0;
            int charDataGet = 0, levelRead = 0, divDouble = 0, truncCount = 0, clampSelect = 0;
            int divisorKey = 0;
            if (fn?.ScriptBytecode is not null)
            {
                MayhemFixKit.Walk(fn.ScriptBytecode, e =>
                {
                    if (e is EX_LocalVirtualFunction vf)
                    {
                        if (vf.VirtualFunctionName.ToString() == "GetSourceCharacter") srcGet++;
                        if (vf.VirtualFunctionName.ToString() == "GetTargetCharacter") tgtGet++;
                        if (vf.VirtualFunctionName.ToString() == "GetTeam") getTeam++;
                        if (vf.VirtualFunctionName.ToString() == "GetCharacterData"
                            && vf.Parameters is { Length: 1 }
                            && vf.Parameters[0] is EX_LocalVariable clv
                            && PartyFiveKit.FieldName(clv.Variable) == "E33BdCharData") charDataGet++;
                        if (vf.VirtualFunctionName.ToString() == "HasBuffOfClass"
                            && vf.Parameters is { Length: 1 }
                            && vf.Parameters[0] is EX_ObjectConst oc && oc.Value.IsImport()
                            && oc.Value.ToImport(a).ObjectName.ToString() == "BP_BattleBuff_Burn_C") burnCheck++;
                        if (vf.VirtualFunctionName.ToString() == "ChangeStackCount"
                            && vf.Parameters is { Length: 1 }
                            && vf.Parameters[0] is EX_LocalVariable sv
                            && PartyFiveKit.FieldName(sv.Variable) == "E33BdStacks") changeStacks++;
                    }
                    if (e is EX_Context ctx && ctx.ContextExpression is EX_LocalVirtualFunction cvf
                        && cvf.VirtualFunctionName.ToString() == "ChangeStackCount"
                        && cvf.Parameters is { Length: 1 }
                        && cvf.Parameters[0] is EX_LocalVariable siv
                        && PartyFiveKit.FieldName(siv.Variable) == "E33BdStacks"
                        && ctx.ObjectExpression is EX_LocalVariable lov
                        && PartyFiveKit.FieldName(lov.Variable) == "CallFunc_SpawnObject_ReturnValue")
                        changeTarget++;
                    if (e is EX_Context lctx && lctx.ContextExpression is EX_InstanceVariable liv
                        && PartyFiveKit.FieldName(liv.Variable) == "CurrentLevel"
                        && lctx.ObjectExpression is EX_LocalVariable llv
                        && PartyFiveKit.FieldName(llv.Variable) == "E33BdCharData") levelRead++;
                    if (e is EX_CallMath cm && cm.StackNode.IsImport())
                    {
                        var fnName = cm.StackNode.ToImport(a).ObjectName.ToString();
                        if (fnName == "Divide_DoubleDouble") divDouble++;
                        if (fnName == "FTrunc") truncCount++;
                        if (fnName == "SelectInt" && cm.Parameters is { Length: 3 }
                            && cm.Parameters[1] is EX_IntConst selMin && selMin.Value == 3) clampSelect++;
                        if (fnName == "NotEqual_ObjectObject" && cm.Parameters is { Length: 2 }
                            && cm.Parameters[0] is EX_LocalVariable lv0 && PartyFiveKit.FieldName(lv0.Variable) == "CallFunc_GetSourceCharacter_SourceCharacter"
                            && cm.Parameters[1] is EX_LocalVariable lv1 && PartyFiveKit.FieldName(lv1.Variable) == "CallFunc_GetTargetCharacter_NewParam")
                            neqSelf++;
                        if (fnName == "NotEqual_ByteByte" && cm.Parameters is { Length: 2 })
                        {
                            if (cm.Parameters[1] is EX_ByteConst bc && bc.Value == 2
                                && MayhemFixKit.WalkHas(cm.Parameters[0], x => x is EX_InstanceVariable iv
                                    && PartyFiveKit.FieldName(iv.Variable) == "DamageReason"))
                                reason2++;
                            if (cm.Parameters[0] is EX_LocalVariable t0 && PartyFiveKit.FieldName(t0.Variable) == "E33BdSourceTeam"
                                && cm.Parameters[1] is EX_LocalVariable t1 && PartyFiveKit.FieldName(t1.Variable) == "E33BdTargetTeam")
                                teamCmp++;
                        }
                    }
                    if (e is EX_FinalFunction ff && ff.StackNode.IsImport()
                        && ff.StackNode.ToImport(a).ObjectName.ToString() == "SpawnObject"
                        && ff.Parameters is { Length: >= 2 }
                        && ff.Parameters[1] is EX_LocalVariable slv
                        && PartyFiveKit.FieldName(slv.Variable) == "CallFunc_GetSourceCharacter_SourceCharacter")
                        spawnSrc++;
                    if (e is EX_NameConst nc && nc.Value.ToString() == BackdraftLevelDivisorKey) divisorKey++;
                    if (e is EX_ObjectConst oc2 && oc2.Value.IsImport()
                        && oc2.Value.ToImport(a).ObjectName.ToString().Contains("Foretell", StringComparison.Ordinal)) foretell++;
                });
                try { PartyFiveKit.VerifyJumps(a, fn); check(true, "Backdraft: jump targets valid"); }
                catch (Exception ex) { check(false, "Backdraft: jump targets valid (" + ex.Message + ")"); }
            }
            check(tgtGet >= 1 && burnCheck >= 1, "Backdraft: checks wearer Burning via target Burn status");
            check(reason2 >= 1, "Backdraft: excludes BuffEffect/Burn-tick DamageReason 2");
            check(neqSelf >= 1, "Backdraft: source != target object gate present");
            check(getTeam >= 2 && teamCmp >= 1, "Backdraft: enemy-team gate present (source team != target team)");
            check(spawnSrc >= 1, "Backdraft: spawns Burn on attacker SourceCharacter");
            check(charDataGet >= 1 && levelRead >= 1, "Backdraft: reads wearer BP_CharacterData.CurrentLevel");
            check(divisorKey >= 1, "Backdraft: reads Backdraft_LevelDivisor balancing row");
            check(divDouble >= 1 && truncCount >= 1 && clampSelect >= 1,
                "Backdraft: computes floor(max(Level,3) / divisor) Burn stack count");
            check(changeStacks >= 1 && changeTarget >= 1,
                "Backdraft: ChangeStackCount uses computed E33BdStacks on spawned Burn");
            check(foretell == 0, "Backdraft: Foretell component dependency removed");
            foreach (var ln in new[]
            {
                "E33BdCharData", "E33BdLevel", "E33BdLevelClamped", "E33BdLevelAtLeast3", "E33BdStacks",
            })
                check(LocalClean(fn, ln), "Backdraft: local " + ln + " metadata clean");
            check(balJson?[BackdraftLevelDivisorKey]?["FloatValue"]?.Value<float?>() is float bdv
                && Math.Abs(bdv - (float)BackdraftLevelDivisor) < 1e-5,
                "Backdraft: " + BackdraftLevelDivisorKey + " = " + BackdraftLevelDivisor);
            check(stDict != null
                && stDict.TryGetValue("PASSIVE_Backdraft_Description", out var bdDesc)
                && bdDesc.Contains("Level ÷ 3", StringComparison.Ordinal)
                && bdDesc.Contains("minimum 1", StringComparison.Ordinal),
                "Backdraft description documents Level ÷ 3 scaling and minimum 1 Burn");
        }

        // ── Immolating Death: gate, power exponent, Lumina reason, external stub entries ──
        var idBp = PictosCreateKit.FindAsset(modDir, "BP_LU_ImmolatingDeath.uasset");
        check(idBp is not null, "Immolating Death BP written");
        if (idBp is not null)
        {
            var a = Open(idBp);
            VerifyCanonicalCalls(a, check, "Immolating Death", new[]
            {
                ("KismetMathLibrary", "Greater_IntInt"),
                ("KismetMathLibrary", "MultiplyMultiply_FloatFloat"),
                ("KismetMathLibrary", "Conv_IntToDouble"),
            });
            var uber = a.Exports.OfType<FunctionExport>()
                .FirstOrDefault(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal));
            int burnRead = 0, power = 0, makeDamage = 0, reason6 = 0, deadKey = 0, greaterZero = 0;
            if (uber?.ScriptBytecode is not null)
            {
                var stmts = uber.ScriptBytecode;
                var starts = PartyFiveKit.StatementStarts(a, stmts);
                MayhemFixKit.Walk(stmts, e =>
                {
                    if (e is EX_LocalVirtualFunction vf
                        && vf.VirtualFunctionName.ToString() == "GetActiveBuffCounts"
                        && vf.Parameters is { Length: 1 }
                        && vf.Parameters[0] is EX_ObjectConst oc && oc.Value.IsImport()
                        && oc.Value.ToImport(a).ObjectName.ToString() == "BP_BattleBuff_Burn_C") burnRead++;
                    if (e is EX_CallMath cm && cm.StackNode.IsImport())
                    {
                        var fnName = cm.StackNode.ToImport(a).ObjectName.ToString();
                        if (fnName == "MultiplyMultiply_FloatFloat" && cm.Parameters is { Length: 2 }
                            && cm.Parameters[0] is EX_DoubleConst dc && Math.Abs(dc.Value - 1.1) < 1e-6
                            && cm.Parameters[1] is EX_CallMath conv && conv.StackNode.IsImport()
                            && conv.StackNode.ToImport(a).ObjectName.ToString() == "Conv_IntToDouble"
                            && conv.Parameters is { Length: 1 }
                            && conv.Parameters[0] is EX_LocalVariable cv && PartyFiveKit.FieldName(cv.Variable) == "E33IdBurnStacks")
                            power++;
                        if (fnName == "Greater_IntInt" && cm.Parameters is { Length: 2 }
                            && cm.Parameters[0] is EX_LocalVariable glv && PartyFiveKit.FieldName(glv.Variable) == "E33IdBurnStacks"
                            && cm.Parameters[1] is EX_IntConst gic && gic.Value == 0)
                            greaterZero++;
                    }
                    if (e is EX_LocalVirtualFunction mvf && mvf.VirtualFunctionName.ToString() == "MakeDamageBuilder")
                    {
                        makeDamage++;
                        if (mvf.Parameters is { Length: >= 6 } && mvf.Parameters[5] is EX_ByteConst mbc && mbc.Value == 6)
                            reason6++;
                    }
                    if (e is EX_NameConst nc && nc.Value.ToString() == "DeathBombPhysical_FinalDamageMultiplier") deadKey++;
                });
                check(burnRead >= 1, "Immolating Death: reads wearer Burn stacks");
                check(greaterZero >= 1, "Immolating Death: gates on BurnStacks > 0");
                check(power >= 1, "Immolating Death: computes 1.1 ^ BurnStacks via Pow(1.1, int->double)");
                check(makeDamage == 1 && reason6 == 1, "Immolating Death: MakeDamageBuilder keeps Lumina reason arg 6");
                check(deadKey == 0, "Immolating Death: dead DeathBomb balancing read removed");
                check(balJson?["ImmolatingDeath_FinalDamageMultiplier"] is null,
                    "Immolating Death: no dead balancing row staged");

                // DeathbombOnDeath entry points at the gate; all thunk entry literals are starts.
                var finalStarts = starts.ToHashSet();
                int gateIdx = -1;
                for (int i = 0; i < stmts.Length; i++)
                {
                    if (MayhemFixKit.WalkHas(stmts[i], e => e is EX_LocalVirtualFunction vf
                        && vf.VirtualFunctionName.ToString() == "GetActiveBuffCounts")) { gateIdx = i; break; }
                }
                int returnStmt = -1;
                for (int i = stmts.Length - 1; i >= 0; i--)
                    if (stmts[i] is EX_Return) { returnStmt = i; break; }
                check(gateIdx >= 0 && returnStmt >= 0, "Immolating Death: gate and return statements present");
                EX_JumpIfNot? gateJump = null;
                if (gateIdx >= 0)
                {
                    for (int i = gateIdx; i < Math.Min(gateIdx + 4, stmts.Length); i++)
                        if (stmts[i] is EX_JumpIfNot jn
                            && jn.BooleanExpression is EX_LocalVariable jlv
                            && PartyFiveKit.FieldName(jlv.Variable) == "E33IdHasBurn")
                            gateJump = jn;
                }
                check(gateJump != null && returnStmt >= 0
                    && gateJump.CodeOffset == starts[returnStmt],
                    "Immolating Death: burn gate failure returns before explosion");

                int thunkEntries = 0, badThunks = 0, deathEntryOk = 0, activateEntryOk = 0;
                foreach (var ef in a.Exports.OfType<FunctionExport>())
                {
                    if (ReferenceEquals(ef, uber)) continue;
                    foreach (var st in ef.ScriptBytecode ?? Array.Empty<KismetExpression>())
                        MayhemFixKit.Walk(new[] { st }, e =>
                        {
                            if (e is not EX_LocalFinalFunction lf) return;
                            foreach (var p in lf.Parameters ?? Array.Empty<KismetExpression>())
                            {
                                if (p is not EX_IntConst ic) continue;
                                thunkEntries++;
                                if (!finalStarts.Contains((uint)ic.Value)) badThunks++;
                                if (ef.ObjectName.ToString() == "DeathbombOnDeath"
                                    && gateIdx >= 0 && ic.Value == (int)starts[gateIdx]) deathEntryOk++;
                                if (ef.ObjectName.ToString() == "ActivateBuff") activateEntryOk++;
                            }
                        });
                }
                check(thunkEntries >= 2, "Immolating Death: external thunks present");
                check(badThunks == 0, "Immolating Death: every external thunk entry is a statement start");
                check(deathEntryOk >= 1, "Immolating Death: DeathbombOnDeath enters burn gate before explosion");
                check(activateEntryOk >= 1, "Immolating Death: ActivateBuff entry literal is a statement start");

                // ActivateBuff must enter the BindDelegate statement so the
                // DeathbombOnDeath delegate is initialized before
                // AddMulticastDelegate consumes it (battle-entry crash fix).
                int actEntry = -1;
                var actFn = a.Exports.OfType<FunctionExport>()
                    .FirstOrDefault(f => f.ObjectName.ToString() == "ActivateBuff");
                if (actFn?.ScriptBytecode is not null)
                {
                    MayhemFixKit.Walk(actFn.ScriptBytecode, e =>
                    {
                        if (e is EX_IntConst aic) actEntry = aic.Value;
                    });
                }
                int actIdx = starts.IndexOf((uint)actEntry);
                int bindIdx = actIdx >= 0 && stmts[actIdx] is EX_Jump actJump
                    ? starts.IndexOf(actJump.CodeOffset) : -1;
                check(bindIdx >= 0 && stmts[bindIdx] is EX_BindDelegate bind
                    && bind.FunctionName.ToString() == "DeathbombOnDeath",
                    "Immolating Death: ActivateBuff jump lands on DeathbombOnDeath BindDelegate");
                bool loopPushOk = false;
                for (int i = 0; i < stmts.Length; i++)
                {
                    if (stmts[i] is not EX_PushExecutionFlow pf) continue;
                    int tgt = starts.IndexOf(pf.PushingAddress);
                    if (tgt >= 0 && MayhemFixKit.WalkHas(stmts[tgt], e => e is EX_CallMath cm
                        && cm.StackNode.IsImport()
                        && cm.StackNode.ToImport(a).ObjectName.ToString() == "Add_IntInt"
                        && cm.Parameters is { Length: 2 }
                        && cm.Parameters[1] is EX_IntConst inc && inc.Value == 1))
                        loopPushOk = true;
                }
                check(loopPushOk, "Immolating Death: loop PushExecutionFlow targets Add_IntInt(1) increment");
                try { PartyFiveKit.VerifyJumps(a, uber); check(true, "Immolating Death: Ubergraph jump targets valid"); }
                catch (Exception ex) { check(false, "Immolating Death: Ubergraph jump targets valid (" + ex.Message + ")"); }
            }
        }

        // ── Scheduled Nap: 3-turn cadence, counter reset clean locals, durations ──
        var napBp = PictosCreateKit.FindAsset(modDir, "BP_LU_ScheduledNap.uasset");
        check(napBp is not null, "Scheduled Nap BP written");
        if (napBp is not null)
        {
            var a = Open(napBp);
            VerifyCanonicalCalls(a, check, "Scheduled Nap", new[]
            {
                ("KismetMathLibrary", "Add_IntInt"),
                ("KismetMathLibrary", "GreaterEqual_IntInt"),
                ("GameplayStatics", "SpawnObject"),
                ("KismetSystemLibrary", "SetIntPropertyByName"),
            });
            var uber = a.Exports.OfType<FunctionExport>()
                .FirstOrDefault(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal));
            int exhaust = 0, regen = 0, ge3 = 0, inc = 0, reset = 0, dur0 = 0, dur1 = 0, activate = 0;
            if (uber?.ScriptBytecode is not null)
            {
                MayhemFixKit.Walk(uber.ScriptBytecode, e =>
                {
                    if (e is EX_ObjectConst oc && oc.Value.IsImport())
                    {
                        var nm = oc.Value.ToImport(a).ObjectName.ToString();
                        if (nm == "BP_BattleBuff_Exhaust_C") exhaust++;
                        if (nm == "BP_BattleBuff_Regen_C") regen++;
                    }
                    if (e is EX_CallMath cm && cm.StackNode.IsImport())
                    {
                        var fnName = cm.StackNode.ToImport(a).ObjectName.ToString();
                        if (fnName == "Add_IntInt" && cm.Parameters is { Length: 2 }
                            && cm.Parameters[0] is EX_InstanceVariable civ
                            && PartyFiveKit.FieldName(civ.Variable) == "WarmingBuffStackCount"
                            && cm.Parameters[1] is EX_IntConst ci && ci.Value == 1) inc++;
                        if (fnName == "GreaterEqual_IntInt" && cm.Parameters is { Length: 2 }
                            && cm.Parameters[0] is EX_LocalVariable glv && PartyFiveKit.FieldName(glv.Variable) == "E33NapNext"
                            && cm.Parameters[1] is EX_IntConst gic && gic.Value == 3) ge3++;
                        if (fnName == "SetIntPropertyByName" && cm.Parameters is { Length: 3 }
                            && cm.Parameters[1] is EX_NameConst nc && nc.Value.ToString() == "TurnDuration"
                            && cm.Parameters[2] is EX_IntConst dur)
                        {
                            if (dur.Value == 0) dur0++;
                            if (dur.Value == 1) dur1++;
                        }
                    }
                    if (e is EX_Let let && let.Expression is EX_IntConst ic0 && ic0.Value == 0
                        && PartyFiveKit.FieldName(let.Value) == "WarmingBuffStackCount") reset++;
                    if (e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "ActivateBuff"
                        && vf.Parameters is { Length: 4 } && vf.Parameters[0] is EX_LocalVariable alv
                        && PartyFiveKit.FieldName(alv.Variable) == "E33NapBuff") activate++;
                    if (e is EX_LocalVirtualFunction vf2 && vf2.VirtualFunctionName.ToString() == "GetActiveBuffCounts") { }
                });
                try { PartyFiveKit.VerifyJumps(a, uber); check(true, "Scheduled Nap: Ubergraph jump targets valid"); }
                catch (Exception ex) { check(false, "Scheduled Nap: Ubergraph jump targets valid (" + ex.Message + ")"); }
            }
            check(exhaust >= 1, "Scheduled Nap: spawns/activates Exhaust");
            check(regen >= 1, "Scheduled Nap: spawns/activates Regen");
            check(inc >= 1 && ge3 >= 1 && reset >= 1, "Scheduled Nap: counter increment, >=3 cadence and reset to 0 present");
            check(dur0 >= 1 && dur1 >= 1, "Scheduled Nap: pre-increment Exhaust 0 + Regen 1 -> actual 1 + 2 turn durations");
            check(activate >= 2, "Scheduled Nap: ActivateBuff targets spawned buff local");
            foreach (var ln in new[] { "E33NapNext", "E33NapDue", "E33NapBuff", "E33NapActivated" })
                check(LocalClean(uber, ln), "Scheduled Nap: local " + ln + " metadata clean");
        }

        // ── Fire Eater: stacks >=2, consume exactly 2, consumed==2 check before GainAP ──
        var feBp = PictosCreateKit.FindAsset(modDir, "BP_LU_FireEater.uasset");
        check(feBp is not null, "Fire Eater BP written");
        if (feBp is not null)
        {
            var a = Open(feBp);
            VerifyCanonicalCalls(a, check, "Fire Eater", new[]
            {
                ("KismetMathLibrary", "GreaterEqual_IntInt"),
                ("KismetMathLibrary", "EqualEqual_IntInt"),
            });
            var uber = a.Exports.OfType<FunctionExport>()
                .FirstOrDefault(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal));
            int idxGet = -1, idxGe = -1, idxRemove = -1, idxEq = -1, idxGain = -1;
            int jumpGe = -1, jumpEq = -1;
            if (uber?.ScriptBytecode is { } stmts)
            {
                for (int i = 0; i < stmts.Length; i++)
                {
                    var st = stmts[i];
                    MayhemFixKit.Walk(new[] { st }, e =>
                    {
                        if (e is EX_LocalVirtualFunction vf)
                        {
                            if (vf.VirtualFunctionName.ToString() == "GetActiveBuffCounts"
                                && vf.Parameters is { Length: 1 }
                                && vf.Parameters[0] is EX_ObjectConst oc && oc.Value.IsImport()
                                && oc.Value.ToImport(a).ObjectName.ToString() == "BP_BattleBuff_Burn_C"
                                && idxGet < 0) idxGet = i;
                            if (vf.VirtualFunctionName.ToString() == "TryRemoveBuffStacks"
                                && vf.Parameters is { Length: 3 }
                                && vf.Parameters[0] is EX_ObjectConst oc2 && oc2.Value.IsImport()
                                && oc2.Value.ToImport(a).ObjectName.ToString() == "BP_BattleBuff_Burn_C"
                                && vf.Parameters[1] is EX_IntConst ic2 && ic2.Value == 2
                                && vf.Parameters[2] is EX_LocalVariable clv
                                && PartyFiveKit.FieldName(clv.Variable) == "E33FeConsumed"
                                && idxRemove < 0) idxRemove = i;
                            if (vf.VirtualFunctionName.ToString() == "GainAP"
                                && vf.Parameters is { Length: 2 }
                                && vf.Parameters[0] is EX_IntConst ic3 && ic3.Value == 1
                                && vf.Parameters[1] is EX_ByteConst bc && bc.Value == 9
                                && idxGain < 0) idxGain = i;
                        }
                        if (e is EX_CallMath cm && cm.StackNode.IsImport())
                        {
                            var fnName = cm.StackNode.ToImport(a).ObjectName.ToString();
                            if (fnName == "GreaterEqual_IntInt" && cm.Parameters is { Length: 2 }
                                && cm.Parameters[0] is EX_LocalVariable glv && PartyFiveKit.FieldName(glv.Variable) == "E33FeStacks"
                                && cm.Parameters[1] is EX_IntConst gic && gic.Value == 2
                                && idxGe < 0) idxGe = i;
                            if (fnName == "EqualEqual_IntInt" && cm.Parameters is { Length: 2 }
                                && cm.Parameters[0] is EX_LocalVariable clv2 && PartyFiveKit.FieldName(clv2.Variable) == "E33FeConsumed"
                                && cm.Parameters[1] is EX_IntConst ic4 && ic4.Value == 2
                                && idxEq < 0) idxEq = i;
                        }
                    });
                    if (st is EX_JumpIfNot jn && jn.BooleanExpression is EX_LocalVariable jlv)
                    {
                        var jnName = PartyFiveKit.FieldName(jlv.Variable);
                        if (jnName == "E33FeGe2") jumpGe = i;
                        if (jnName == "E33FeConsumed2") jumpEq = i;
                    }
                }
                try { PartyFiveKit.VerifyJumps(a, uber); check(true, "Fire Eater: Ubergraph jump targets valid"); }
                catch (Exception ex) { check(false, "Fire Eater: Ubergraph jump targets valid (" + ex.Message + ")"); }
            }
            check(idxGet >= 0 && idxGe >= 0 && idxGe > idxGet, "Fire Eater: reads Burn stacks on self and checks >=2");
            check(idxRemove >= 0 && idxRemove > idxGe && jumpGe > idxGe && jumpGe < idxRemove,
                "Fire Eater: removes 2 Burn stacks after >=2 gate");
            check(idxEq >= 0 && idxEq > idxRemove && jumpEq > idxEq && jumpEq < idxGain,
                "Fire Eater: checks consumed == 2 before GainAP");
            check(idxGain >= 0, "Fire Eater: gains 1 AP via GainAP(1, 9)");
            foreach (var ln in new[] { "E33FeStacks", "E33FeConsumed", "E33FeGe2", "E33FeConsumed2" })
                check(LocalClean(uber, ln), "Fire Eater: local " + ln + " metadata clean");
        }

        // ── Drunken Master marker body inert ──
        var dmBp = PictosCreateKit.FindAsset(modDir, "BP_LU_DrunkenMaster.uasset");
        check(dmBp is not null, "Drunken Master BP written");
        if (dmBp is not null)
        {
            var a = Open(dmBp);
            var fn = a.Exports.OfType<FunctionExport>()
                .FirstOrDefault(f => f.ObjectName.ToString() == "ProcessDealtRawDamages");
            bool inert = fn?.ScriptBytecode is { Length: 3 }
                && fn.ScriptBytecode[0] is EX_LetBool lb
                && lb.AssignmentExpression is EX_False;
            check(inert, "Drunken Master: passive body inert (effects handled by accuracy-miss hook)");
        }
    }

    private static bool LocalClean(FunctionExport? fn, string name)
    {
        if (fn is null) return false;
        var p = (fn.LoadedProperties ?? Array.Empty<FProperty>())
            .FirstOrDefault(x => x.Name.ToString() == name);
        return p is not null
            && p.PropertyFlags == EPropertyFlags.CPF_None
            && p.RepIndex == 0
            && p.ArrayDim == EArrayDim.TArray
            && p.ElementSize > 0
            && p.MetaDataMap is null;
    }

    private static void VerifyCanonicalCalls(UAsset a, Action<bool, string> check, string label,
        params (string Lib, string Fn)[] expected)
    {
        foreach (var (lib, fn) in expected)
        {
            bool found = false, bad = false;
            foreach (var imp in a.Imports)
            {
                if (imp.ObjectName.ToString() != fn) continue;
                if (!imp.OuterIndex.IsImport()) continue;
                var outer = a.Imports[Math.Abs(imp.OuterIndex.Index) - 1];
                if (outer.ObjectName.ToString() != lib) continue;
                if (IsCanonicalCallImport(a, imp, outer, lib)) found = true;
                else bad = true;
            }
            check(found && !bad, $"{label}: canonical {lib}.{fn} import (Class -> Object)");
        }
    }

    // ─────────────────────── global Dizzy + Drunken Master ───────────────────────

    /// <summary>
    /// Idempotently re-applies the global Dizzy 10% miss + Drunken Master miss
    /// hook after later kits restage or delete BP_BattleDamages.
    /// </summary>
    public static int ApplyGlobalDizzyHooks(string modDir)
    {
        ApplyGlobalDizzyAndDrunkenMaster(modDir);
        return 0;
    }

    private static void ApplyGlobalDizzyAndDrunkenMaster(string modDir)
    {
        StageVanilla(modDir, "BP_BattleBuff_Dizzy", "BP_BattleBuff",
            "Sandfall/Content/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Dizzy.uasset");
        var dizzyPath = PictosCreateKit.FindAsset(modDir, "BP_BattleBuff_Dizzy.uasset")!;
        var dz = Open(dizzyPath);
        var cdo = dz.Exports.OfType<NormalExport>()
            .FirstOrDefault(e => e.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal))
            ?? throw new InvalidDataException("BP_BattleBuff_Dizzy has no CDO");
        var desc = cdo.Data.OfType<TextPropertyData>()
            .FirstOrDefault(p => DataTableEditor.CleanName(p.Name) == "Description");
        if (desc is not null)
            SetInlineText(desc, ModLocalization.Inline(DizzyDescriptionKey, DizzyDescriptionEnglish));
        dz.Write(dizzyPath);

        StageVanilla(modDir, "BP_BattleDamages", "battle_damages",
            "Sandfall/Content/Gameplay/Battle/BP_BattleDamages.uasset");
        var bdPath = PictosCreateKit.FindAsset(modDir, "BP_BattleDamages.uasset")!;
        var asset = Open(bdPath);
        if (asset.Exports.OfType<FunctionExport>()
            .Any(f => f.ObjectName.ToString() == "TryRollEnemyDodgeFromStats"
                && MayhemFixKit.WalkHas(f.ScriptBytecode ?? Array.Empty<KismetExpression>(), e =>
                    e is EX_ObjectConst oc && oc.Value.IsImport()
                    && oc.Value.ToImport(asset).ObjectName.ToString() == "BP_BattleBuff_Dizzy_C")))
            return; // already patched
        PatchTryRollForDizzy(asset);
        asset.Write(bdPath);
    }

    private static void PatchTryRollForDizzy(UAsset asset)
    {
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "TryRollEnemyDodgeFromStats")
            ?? throw new InvalidDataException("BP_BattleDamages.TryRollEnemyDodgeFromStats missing");
        var old = fn.ScriptBytecode ?? throw new InvalidDataException("TryRoll has no bytecode");

        EX_InstanceVariable damageReason = old
            .SelectMany(WalkExprs).OfType<EX_InstanceVariable>()
            .First(e => PartyFiveKit.FieldName(e.Variable) == "DamageReason");
        EX_InstanceVariable targetCharacter = old
            .SelectMany(WalkExprs).OfType<EX_InstanceVariable>()
            .First(e => PartyFiveKit.FieldName(e.Variable) == "TargetCharacter");
        var sourceFn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "GetSourceCharacter");
        EX_InstanceVariable sourceCharacter = (sourceFn?.ScriptBytecode ?? Array.Empty<KismetExpression>())
            .SelectMany(WalkExprs).OfType<EX_InstanceVariable>()
            .First(e => PartyFiveKit.FieldName(e.Variable) == "SourceCharacter");

        var acClass = LuneSkillsKit.EnsureObjectImport(asset,
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats",
            "AC_jRPG_CharacterBattleStats_C", "BlueprintGeneratedClass", "/Script/Engine");
        var dizzyClass = LuneSkillsKit.EnsureObjectImport(asset,
            "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Dizzy",
            "BP_BattleBuff_Dizzy_C", "BlueprintGeneratedClass", "/Script/Engine");
        var drunkenClass = LuneSkillsKit.EnsureObjectImport(asset,
            Pictos15Support.PassiveGameDir + "/BP_LU_DrunkenMaster",
            "BP_LU_DrunkenMaster_C", "BlueprintGeneratedClass", "/Script/Engine");

        var boolMiss = EnsureLocal(asset, fn, "E33DsMiss", LocalKind.Bool);
        var boolNotDeath = EnsureLocal(asset, fn, "E33DsNotDeath", LocalKind.Bool);
        var boolR1 = EnsureLocal(asset, fn, "E33DsR1", LocalKind.Bool);
        var boolR4 = EnsureLocal(asset, fn, "E33DsR4", LocalKind.Bool);
        var boolReason = EnsureLocal(asset, fn, "E33DsReason", LocalKind.Bool);
        var boolFlying = EnsureLocal(asset, fn, "E33DsFlying", LocalKind.Bool);
        var boolRoll = EnsureLocal(asset, fn, "E33DsRollBool", LocalKind.Bool);
        var boolDizzy = EnsureLocal(asset, fn, "E33DsDizzy", LocalKind.Bool);
        var boolDrunken = EnsureLocal(asset, fn, "E33DsDrunken", LocalKind.Bool);
        var doubleRoll = EnsureLocal(asset, fn, "E33DsRoll", LocalKind.Double);
        var retVal = ExistsLocal(fn, "ReturnValue")
            ? LocalPtr(asset, fn, "ReturnValue")
            : throw new InvalidDataException("TryRoll ReturnValue local missing");

        var eqByte = LuneSkillsKit.EnsureKismetMathFn(asset, "EqualEqual_ByteByte");
        var boolOr = LuneSkillsKit.EnsureKismetMathFn(asset, "BooleanOR");
        var boolAnd = LuneSkillsKit.EnsureKismetMathFn(asset, "BooleanAND");
        var notBool = LuneSkillsKit.EnsureKismetMathFn(asset, "Not_PreBool");
        var greater = LuneSkillsKit.EnsureKismetMathFn(asset, "Greater_DoubleDouble");
        var randomFloat = LuneSkillsKit.EnsureKismetMathFn(asset, "RandomFloat");

        KismetExpression L(KismetPropertyPointer ptr) => new EX_LocalVariable { Variable = ptr };
        KismetExpression LOut(KismetPropertyPointer ptr) => new EX_LocalOutVariable { Variable = ptr };
        KismetExpression Call(FPackageIndex math, params KismetExpression[] ps) =>
            new EX_CallMath { StackNode = math, Parameters = ps };
        KismetExpression Inst(EX_InstanceVariable src) => (KismetExpression)MayhemFixKit.CloneKismet(src);

        KismetExpression ReadBc(KismetExpression statsObj)
        {
            var bcPtr = new KismetPropertyPointer(new FFieldPath(
                new[] { FName.FromString(asset, "BattleBuffComponent") }, acClass));
            return new EX_Context
            {
                ObjectExpression = statsObj,
                RValuePointer = bcPtr,
                ContextExpression = new EX_InstanceVariable { Variable = bcPtr },
            };
        }
        EX_LetBool HasBuff(KismetExpression statsObj, KismetPropertyPointer boolLocal, FPackageIndex buffClass)
        {
            var call = new EX_Context
            {
                ObjectExpression = ReadBc(statsObj),
                RValuePointer = boolLocal,
                ContextExpression = new EX_LocalVirtualFunction
                {
                    VirtualFunctionName = FName.FromString(asset, "HasBuffOfClass"),
                    Parameters = new KismetExpression[] { new EX_ObjectConst { Value = buffClass } },
                },
            };
            return new EX_LetBool { VariableExpression = L(boolLocal), AssignmentExpression = call };
        }

        var stmts = new List<KismetExpression>();
        var fixups = new List<(KismetExpression Jump, int Target)>();
        int Add(KismetExpression e) { stmts.Add(e); return stmts.Count - 1; }
        void JumpTo(EX_Jump j, int target) => fixups.Add((j, target));
        void JumpIfNotTo(EX_JumpIfNot j, int target) => fixups.Add((j, target));

        // if (IsDeathTouch()) return false;
        Add(new EX_LetBool
        {
            VariableExpression = L(boolMiss),
            AssignmentExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "IsDeathTouch"),
                Parameters = Array.Empty<KismetExpression>(),
            },
        });
        Add(new EX_LetBool { VariableExpression = L(boolNotDeath), AssignmentExpression = Call(notBool, L(boolMiss)) });
        var jDeath = new EX_JumpIfNot { BooleanExpression = L(boolNotDeath) };
        Add(jDeath);

        // if (DamageReason != 1 && DamageReason != 4) return false;
        Add(new EX_LetBool { VariableExpression = L(boolR1), AssignmentExpression = Call(eqByte, Inst(damageReason), new EX_ByteConst { Value = 1 }) });
        Add(new EX_LetBool { VariableExpression = L(boolR4), AssignmentExpression = Call(eqByte, Inst(damageReason), new EX_ByteConst { Value = 4 }) });
        Add(new EX_LetBool { VariableExpression = L(boolReason), AssignmentExpression = Call(boolOr, L(boolR1), L(boolR4)) });
        var jReasonBad = new EX_JumpIfNot { BooleanExpression = L(boolReason) };
        Add(jReasonBad);

        // Vanilla accuracy-dodge roll for flying targets: RandomFloat() > 0.2 (.20 chance to miss).
        Add(new EX_LetBool
        {
            VariableExpression = L(boolFlying),
            AssignmentExpression = new EX_Context
            {
                ObjectExpression = Inst(targetCharacter),
                RValuePointer = boolFlying,
                ContextExpression = new EX_LocalVirtualFunction
                {
                    VirtualFunctionName = FName.FromString(asset, "IsFlyingCharacter"),
                    Parameters = Array.Empty<KismetExpression>(),
                },
            },
        });
        var jNotFlying = new EX_JumpIfNot { BooleanExpression = L(boolFlying) };
        Add(jNotFlying);
        Add(new EX_Let { Value = doubleRoll, Variable = L(doubleRoll), Expression = Call(randomFloat) });
        Add(new EX_LetBool { VariableExpression = L(boolRoll), AssignmentExpression = Call(greater, L(doubleRoll), new EX_DoubleConst { Value = 0.2 }) });
        Add(new EX_LetBool { VariableExpression = L(boolMiss), AssignmentExpression = L(boolRoll) });
        var jAfterFlying = new EX_Jump { CodeOffset = 0 };
        Add(jAfterFlying);

        var notFlying = stmts.Count;
        Add(new EX_LetBool { VariableExpression = L(boolMiss), AssignmentExpression = new EX_False() });
        var afterFlying = stmts.Count;
        JumpIfNotTo(jNotFlying, afterFlying);
        JumpTo(jAfterFlying, afterFlying);

        // If still not a miss, Dizzy adds a 10% per-hit miss chance on this skill/base hit.
        var tryDizzy = stmts.Count;
        var jSkipDizzy = new EX_JumpIfNot { BooleanExpression = L(boolMiss) };
        Add(jSkipDizzy); // if miss already true -> fall through to miss-success
        var jToSuccess1 = new EX_Jump { CodeOffset = 0 };
        Add(jToSuccess1);

        var dizzyBranch = stmts.Count;
        JumpIfNotTo(jSkipDizzy, dizzyBranch);
        Add(HasBuff(Inst(sourceCharacter), boolDizzy, dizzyClass));
        var jNoDizzy = new EX_JumpIfNot { BooleanExpression = L(boolDizzy) };
        Add(jNoDizzy);
        Add(new EX_Let { Value = doubleRoll, Variable = L(doubleRoll), Expression = Call(randomFloat) });
        Add(new EX_LetBool { VariableExpression = L(boolMiss), AssignmentExpression = Call(greater, L(doubleRoll), new EX_DoubleConst { Value = 0.9 }) });
        var jNoDizzyMiss = new EX_JumpIfNot { BooleanExpression = L(boolMiss) };
        Add(jNoDizzyMiss);

        // Miss success: return true; if the attacker is Dizzy and wears Drunken Master, grant 3 AP.
        var missSuccess = stmts.Count;
        JumpTo(jToSuccess1, missSuccess);
        Add(HasBuff(Inst(sourceCharacter), boolDrunken, drunkenClass));
        var jNoDrunken = new EX_JumpIfNot { BooleanExpression = L(boolDrunken) };
        Add(jNoDrunken);
        Add(HasBuff(Inst(sourceCharacter), boolDizzy, dizzyClass));
        var jNotDizzyAfter = new EX_JumpIfNot { BooleanExpression = L(boolDizzy) };
        Add(jNotDizzyAfter);
        Add(new EX_Context
        {
            ObjectExpression = Inst(sourceCharacter),
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GainAP"),
                Parameters = new KismetExpression[] { new EX_IntConst { Value = 3 }, new EX_ByteConst { Value = 9 } },
            },
        });
        var trueLabel = stmts.Count;
        JumpIfNotTo(jNoDrunken, trueLabel);
        JumpIfNotTo(jNotDizzyAfter, trueLabel);
        Add(new EX_LetBool { VariableExpression = LOut(retVal), AssignmentExpression = new EX_True() });
        var jReturn = new EX_Jump { CodeOffset = 0 };
        Add(jReturn);

        var falseLabel = stmts.Count;
        JumpIfNotTo(jDeath, falseLabel);
        JumpIfNotTo(jReasonBad, falseLabel);
        JumpIfNotTo(jNoDizzy, falseLabel);
        JumpIfNotTo(jNoDizzyMiss, falseLabel);
        Add(new EX_LetBool { VariableExpression = LOut(retVal), AssignmentExpression = new EX_False() });

        var retLabel = stmts.Count;
        JumpTo(jReturn, retLabel);
        Add(new EX_Return { ReturnExpression = new EX_Nothing() });
        Add(new EX_EndOfScript());

        fn.ScriptBytecode = stmts.ToArray();
        var starts = new List<uint>();
        uint pos = 0;
        foreach (var s in stmts) { starts.Add(pos); pos += (uint)s.GetSize(asset); }
        foreach (var (jump, target) in fixups)
        {
            switch (jump)
            {
                case EX_Jump j: j.CodeOffset = starts[target]; break;
                case EX_JumpIfNot jn: jn.CodeOffset = starts[target]; break;
            }
        }
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    private static void PatchBackdraft(UAsset asset, string id)
    {
        MakeCdoNameInline(asset);
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "ProcessReceivedRawDamages")
            ?? throw new InvalidDataException(id + ": ProcessReceivedRawDamages missing");
        var old = (fn.ScriptBytecode ?? throw new InvalidDataException(id + ": no bytecode")).ToList();
        if (old.Count < 19) throw new InvalidDataException(id + ": unexpected donor shape");

        var targetPtr = LocalPtr(asset, fn, "CallFunc_GetTargetCharacter_NewParam");
        var sourcePtr = LocalPtr(asset, fn, "CallFunc_GetSourceCharacter_SourceCharacter");
        var boolTarget = LocalPtr(asset, fn, "CallFunc_IsBuffTarget_IsTarget");
        var boolBurn = EnsureLocal(asset, fn, "E33BdBurn", LocalKind.Bool);
        var boolHit = EnsureLocal(asset, fn, "E33BdHitDamage", LocalKind.Bool);
        var boolNotSelf = EnsureLocal(asset, fn, "E33BdSourceNotTarget", LocalKind.Bool);
        var boolEnemyTeam = EnsureLocal(asset, fn, "E33BdEnemyTeam", LocalKind.Bool);
        var byteSourceTeam = EnsureLocal(asset, fn, "E33BdSourceTeam", LocalKind.Byte);
        var byteTargetTeam = EnsureLocal(asset, fn, "E33BdTargetTeam", LocalKind.Byte);
        var charDataCls = FindOrEnsureClassImport(asset,
            "BP_CharacterData_C", "/Game/Gameplay/CharacterData/BP_CharacterData");
        var objCharData = EnsureLocal(asset, fn, "E33BdCharData", LocalKind.Object);
        var charDataProp = (fn.LoadedProperties ?? Array.Empty<FProperty>())
            .OfType<FObjectProperty>()
            .FirstOrDefault(p => p.Name.ToString() == "E33BdCharData");
        if (charDataProp is not null) charDataProp.PropertyClass = charDataCls;
        var intLevel = EnsureLocal(asset, fn, "E33BdLevel", LocalKind.Int);
        var intLevelClamped = EnsureLocal(asset, fn, "E33BdLevelClamped", LocalKind.Int);
        var boolLevelAtLeast3 = EnsureLocal(asset, fn, "E33BdLevelAtLeast3", LocalKind.Bool);
        var intStacks = EnsureLocal(asset, fn, "E33BdStacks", LocalKind.Int);
        KismetExpression L(KismetPropertyPointer ptr) => new EX_LocalVariable { Variable = ptr };
        var emptyPtr = new KismetPropertyPointer(new FFieldPath());
        var acClass = FindClassImport(asset, "AC_jRPG_CharacterBattleStats_C",
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats");
        var burnClass = FindClassImport(asset, "BP_BattleBuff_Burn_C",
            "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Burn");
        var bcPtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "BattleBuffComponent") }, acClass));
        var bcRead = new EX_Context
        {
            ObjectExpression = L(targetPtr),
            RValuePointer = bcPtr,
            ContextExpression = new EX_InstanceVariable { Variable = bcPtr },
        };
        var hasBurnCall = new EX_Context
        {
            ObjectExpression = bcRead,
            RValuePointer = boolBurn,
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "HasBuffOfClass"),
                Parameters = new KismetExpression[] { new EX_ObjectConst { Value = burnClass } },
            },
        };

        var stmts = new List<KismetExpression>();
        var fixups = new List<(KismetExpression Jump, int Target)>();
        // target = BattleDamages.GetTargetCharacter()
        stmts.Add(MayhemFixKit.CloneKismet(old[0]));
        // source = BattleDamages.GetSourceCharacter()
        stmts.Add(MayhemFixKit.CloneKismet(old[8]));

        // Exclude Burn ticks / buff-effect DoT (DamageReason == 2): only real hits.
        var bdClass = FindClassImport(asset, "BP_BattleDamages_C",
            "/Game/Gameplay/Battle/BP_BattleDamages");
        var reasonPtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "DamageReason") }, bdClass));
        KismetExpression bdObj;
        if (old[0] is EX_Context c0 && c0.ObjectExpression is not null)
            bdObj = MayhemFixKit.CloneKismet(c0.ObjectExpression);
        else throw new InvalidDataException(id + ": BattleDamages param read missing");
        var reasonRead = new EX_Context
        {
            ObjectExpression = bdObj,
            RValuePointer = reasonPtr,
            ContextExpression = new EX_InstanceVariable { Variable = reasonPtr },
        };
        var neqByte = EnsureMathFn(asset, "NotEqual_ByteByte");
        var neqObj = EnsureMathFn(asset, "NotEqual_ObjectObject");
        stmts.Add(new EX_LetBool
        {
            VariableExpression = L(boolHit),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = neqByte,
                Parameters = new KismetExpression[] { reasonRead, new EX_ByteConst { Value = 2 } },
            },
        });
        var jDot = new EX_JumpIfNot { BooleanExpression = L(boolHit) };
        stmts.Add(jDot);

        // Wearer-only passive + real attacker gate (not self, opposing team).
        stmts.Add(new EX_LocalVirtualFunction
        {
            VirtualFunctionName = FName.FromString(asset, "IsBuffTarget"),
            Parameters = new KismetExpression[] { L(targetPtr), L(boolTarget) },
        });
        var jNotTarget = new EX_JumpIfNot { BooleanExpression = L(boolTarget) };
        stmts.Add(jNotTarget);

        stmts.Add(new EX_LetBool
        {
            VariableExpression = L(boolNotSelf),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = neqObj,
                Parameters = new KismetExpression[] { L(sourcePtr), L(targetPtr) },
            },
        });
        var jSelf = new EX_JumpIfNot { BooleanExpression = L(boolNotSelf) };
        stmts.Add(jSelf);

        stmts.Add(new EX_Context
        {
            ObjectExpression = L(sourcePtr),
            RValuePointer = emptyPtr,
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetTeam"),
                Parameters = new KismetExpression[] { L(byteSourceTeam) },
            },
        });
        stmts.Add(new EX_Context
        {
            ObjectExpression = L(targetPtr),
            RValuePointer = emptyPtr,
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetTeam"),
                Parameters = new KismetExpression[] { L(byteTargetTeam) },
            },
        });
        stmts.Add(new EX_LetBool
        {
            VariableExpression = L(boolEnemyTeam),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = neqByte,
                Parameters = new KismetExpression[] { L(byteSourceTeam), L(byteTargetTeam) },
            },
        });
        var jSameTeam = new EX_JumpIfNot { BooleanExpression = L(boolEnemyTeam) };
        stmts.Add(jSameTeam);

        // target.BattleBuffComponent.HasBuffOfClass(Burn) -> boolBurn
        stmts.Add(new EX_LetBool { VariableExpression = L(boolBurn), AssignmentExpression = hasBurnCall });
        var jNotBurn = new EX_JumpIfNot { BooleanExpression = L(boolBurn) };
        stmts.Add(jNotBurn);

        // Tail: SpawnObject(Burn on attacker source), level divisor row,
        // BurnMultiplier=1.0, character-level Burn stack count, ChangeStackCount,
        // ActivateBuff on source with target as instigator, notify, Out, Return, End.
        int tailStart = 8;
        var tail = old.Skip(tailStart).ToList();
        int setMultIdx = tail.FindIndex(s => s is EX_CallMath cm
            && cm.StackNode.IsImport()
            && cm.StackNode.ToImport(asset).ObjectName.ToString() == "SetDoublePropertyByName"
            && cm.Parameters.Length >= 3
            && cm.Parameters[1] is EX_NameConst nc && nc.Value.ToString() == "BurnMultiplier");
        if (setMultIdx < 0)
            throw new InvalidDataException(id + ": donor BurnMultiplier write not found");
        var setMult = (EX_CallMath)tail[setMultIdx];
        // The donor's balancing-row lookup now reads Backdraft_LevelDivisor (3.0);
        // keep the spawned Burn buff at the normal per-stack multiplier of 1.0.
        var divisorExpr = (KismetExpression)MayhemFixKit.CloneKismet(setMult.Parameters[2]);
        setMult.Parameters[2] = new EX_DoubleConst { Value = 1.0 };

        var convInt = EnsureMathFn(asset, "Conv_IntToDouble");
        var divideDouble = EnsureMathFn(asset, "Divide_DoubleDouble");
        var truncFn = EnsureMathFn(asset, "FTrunc");
        var geInt = EnsureMathFn(asset, "GreaterEqual_IntInt");
        var selectInt = EnsureMathFn(asset, "SelectInt");
        KismetPropertyPointer CurrentLevelPtr() => new(new FFieldPath(
            new[] { FName.FromString(asset, "CurrentLevel") }, charDataCls));
        var readLevel = new EX_Let
        {
            Value = intLevel,
            Variable = L(intLevel),
            Expression = new EX_Context
            {
                ObjectExpression = L(objCharData),
                RValuePointer = CurrentLevelPtr(),
                ContextExpression = new EX_InstanceVariable { Variable = CurrentLevelPtr() },
            },
        };
        var getCharData = new EX_Context
        {
            ObjectExpression = L(targetPtr),
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetCharacterData"),
                Parameters = new KismetExpression[] { L(objCharData) },
            },
        };
        var setLevelGe3 = new EX_LetBool
        {
            VariableExpression = L(boolLevelAtLeast3),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = geInt,
                Parameters = new KismetExpression[] { L(intLevel), new EX_IntConst { Value = 3 } },
            },
        };
        var setLevelClamped = new EX_Let
        {
            Value = intLevelClamped,
            Variable = L(intLevelClamped),
            Expression = new EX_CallMath
            {
                StackNode = selectInt,
                Parameters = new KismetExpression[]
                {
                    L(intLevel), new EX_IntConst { Value = 3 }, L(boolLevelAtLeast3),
                },
            },
        };
        var setStacks = new EX_Let
        {
            Value = intStacks,
            Variable = L(intStacks),
            Expression = new EX_CallMath
            {
                StackNode = truncFn,
                Parameters = new KismetExpression[]
                {
                    new EX_CallMath
                    {
                        StackNode = divideDouble,
                        Parameters = new KismetExpression[]
                        {
                            new EX_CallMath
                            {
                                StackNode = convInt,
                                Parameters = new KismetExpression[] { L(intLevelClamped) },
                            },
                            divisorExpr,
                        },
                    },
                },
            },
        };
        var change = new EX_Context
        {
            ObjectExpression = L(LocalPtr(asset, fn, "CallFunc_SpawnObject_ReturnValue")),
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "ChangeStackCount"),
                Parameters = new KismetExpression[] { L(intStacks) },
            },
        };
        // Compute the Burn stack count after the divisor row has been read and
        // BurnMultiplier set, before ActivateBuff.
        tail.InsertRange(setMultIdx + 1, new KismetExpression[]
        {
            getCharData, readLevel, setLevelGe3, setLevelClamped, setStacks, change,
        });
        stmts.AddRange(tail);
        int retIdx = stmts.Count - 2;
        for (int i = stmts.Count - 1; i >= 0; i--)
            if (stmts[i] is EX_Return) { retIdx = i; break; }
        fixups.Add((jDot, retIdx));
        fixups.Add((jNotTarget, retIdx));
        fixups.Add((jSelf, retIdx));
        fixups.Add((jSameTeam, retIdx));
        fixups.Add((jNotBurn, retIdx));
        FinishFunction(asset, fn, stmts, fixups);
    }

    private static void PatchImmolatingDeath(UAsset asset)
    {
        MakeCdoNameInline(asset);
        var uber = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal))
            ?? throw new InvalidDataException("ImmolatingDeath Ubergraph missing");
        var vanillaStmts = (uber.ScriptBytecode ?? throw new InvalidDataException("empty")).ToList();
        var vanStarts = PartyFiveKit.StatementStarts(asset, vanillaStmts);

        // Locate the dead donor balancing read, the callback entry, and return.
        int deadIdx = -1;
        for (int i = 0; i < vanillaStmts.Count; i++)
            if (MayhemFixKit.WalkHas(vanillaStmts[i], e =>
                e is EX_NameConst nc && nc.Value.ToString() == "DeathBombPhysical_FinalDamageMultiplier"))
            { deadIdx = i; break; }
        if (deadIdx < 0)
            throw new InvalidDataException("ImmolatingDeath donor balancing read not found");
        int oldEntryIdx = -1;
        for (int i = 0; i < vanillaStmts.Count; i++)
        {
            if (vanillaStmts[i] is EX_LocalVirtualFunction vf
                && vf.VirtualFunctionName.ToString() == "IsBuffTarget")
            { oldEntryIdx = i; break; }
        }
        if (oldEntryIdx < 0) throw new InvalidDataException("ImmolatingDeath IsBuffTarget entry not found");
        int retIdx = -1;
        for (int i = vanillaStmts.Count - 1; i >= 0; i--)
            if (vanillaStmts[i] is EX_Return) { retIdx = i; break; }
        if (retIdx < 0) throw new InvalidDataException("ImmolatingDeath Return not found");

        // Record every external thunk entry literal (EX_IntConst referencing a vanilla
        // statement start) so all of them can be rewritten after final layout.
        var stubUpdates = new List<(FunctionExport Fn, EX_IntConst Literal, int OldStmtIdx)>();
        foreach (var ef in asset.Exports.OfType<FunctionExport>())
        {
            if (ReferenceEquals(ef, uber)) continue;
            foreach (var st in ef.ScriptBytecode ?? Array.Empty<KismetExpression>())
                MayhemFixKit.Walk(new[] { st }, e =>
                {
                    if (e is not EX_IntConst ic || ic.Value <= 0) return;
                    int idx = vanStarts.IndexOf((uint)ic.Value);
                    if (idx >= 0) stubUpdates.Add((ef, ic, idx));
                });
        }
        if (stubUpdates.All(u => u.Fn.ObjectName.ToString() != "DeathbombOnDeath"
                || u.OldStmtIdx != oldEntryIdx))
            throw new InvalidDataException("ImmolatingDeath DeathbombOnDeath entry literal not found");

        // TargetCharacterStats self-property read.
        var targetStatsExpr = vanillaStmts.SelectMany(WalkExprs).OfType<EX_InstanceVariable>()
            .First(e => PartyFiveKit.FieldName(e.Variable) == "TargetCharacterStats");
        targetStatsExpr = (EX_InstanceVariable)MayhemFixKit.CloneKismet(targetStatsExpr);

        var acClass = FindClassImport(asset, "AC_jRPG_CharacterBattleStats_C",
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats");
        var burnClass = FindClassImport(asset, "BP_BattleBuff_Burn_C",
            "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Burn");

        var intStacks = EnsureLocal(asset, uber, "E33IdBurnStacks", LocalKind.Int);
        var boolHasBurn = EnsureLocal(asset, uber, "E33IdHasBurn", LocalKind.Bool);
        KismetExpression L(KismetPropertyPointer ptr) => new EX_LocalVariable { Variable = ptr };
        var bcPtr = new KismetPropertyPointer(new FFieldPath(
            new[] { FName.FromString(asset, "BattleBuffComponent") }, acClass));
        var bcRead = new EX_Context
        {
            ObjectExpression = MayhemFixKit.CloneKismet(targetStatsExpr),
            RValuePointer = bcPtr,
            ContextExpression = new EX_InstanceVariable { Variable = bcPtr },
        };
        var getCounts = new EX_Let
        {
            Value = intStacks,
            Variable = L(intStacks),
            Expression = new EX_Context
            {
                ObjectExpression = bcRead,
                RValuePointer = intStacks,
                ContextExpression = new EX_LocalVirtualFunction
                {
                    VirtualFunctionName = FName.FromString(asset, "GetActiveBuffCounts"),
                    Parameters = new KismetExpression[] { new EX_ObjectConst { Value = burnClass } },
                },
            },
        };
        var greater = EnsureMathFn(asset, "Greater_IntInt");
        var hasBurn = new EX_LetBool
        {
            VariableExpression = L(boolHasBurn),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = greater,
                Parameters = new KismetExpression[] { L(intStacks), new EX_IntConst { Value = 0 } },
            },
        };
        var gateSkip = new EX_JumpIfNot { BooleanExpression = L(boolHasBurn) };
        var inserted = new List<KismetExpression> { getCounts, hasBurn, gateSkip };

        // Build final statement list: remove the dead balancing read, insert burn gate
        // before the original IsBuffTarget callback entry, replace the MakeDamageBuilder
        // multiplier BEFORE computing the final layout.
        var stmts = vanillaStmts.ToList();
        stmts.RemoveAt(deadIdx);
        int insertIdx = oldEntryIdx > deadIdx ? oldEntryIdx - 1 : oldEntryIdx;
        // First remap flow offsets for the dead-statement removal against the
        // vanilla layout, then compute the post-removal statement starts. A plain
        // Resize-only remap is wrong after a deletion: every target after deadIdx
        // would shift to the following statement (ActivateBuff skipping
        // BindDelegate, loop PushExecutionFlow skipping the Add_IntInt increment,
        // etc.).
        uber.ScriptBytecode = stmts.ToArray();
        RemapFlowOffsetsAfterDeletion(asset, uber, vanStarts, deadIdx);
        var preInsertStarts = PartyFiveKit.StatementStarts(asset, uber.ScriptBytecode!);
        uint insertedSize = (uint)inserted.Sum(x => x.GetSize(asset));
        stmts.InsertRange(insertIdx, inserted);
        uber.ScriptBytecode = stmts.ToArray();
        PartyFiveKit.RemapOffsetsForInsertion(asset, uber, preInsertStarts, insertIdx,
            insertedSize, inserted.Count);

        int retCurrent = retIdx > deadIdx ? retIdx - 1 : retIdx;
        if (retCurrent >= insertIdx) retCurrent += inserted.Count;
        var afterInsertStarts = PartyFiveKit.StatementStarts(asset, uber.ScriptBytecode!);
        gateSkip.CodeOffset = afterInsertStarts[retCurrent];

        var beforeReplace = PartyFiveKit.StatementStarts(asset, uber.ScriptBytecode!);
        var mulMul = EnsureMathFn(asset, "MultiplyMultiply_FloatFloat");
        var convInt = EnsureMathFn(asset, "Conv_IntToDouble");
        KismetExpression powerExpr = new EX_CallMath
        {
            StackNode = mulMul,
            Parameters = new KismetExpression[]
            {
                new EX_DoubleConst { Value = 1.1 },
                new EX_CallMath { StackNode = convInt, Parameters = new KismetExpression[] { L(intStacks) } },
            },
        };
        int replaced = 0;
        foreach (var st in uber.ScriptBytecode!)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_LocalVirtualFunction vf
                    && vf.VirtualFunctionName.ToString() == "MakeDamageBuilder"
                    && vf.Parameters.Length >= 6)
                {
                    vf.Parameters[2] = MayhemFixKit.CloneKismet(powerExpr);
                    replaced++;
                }
            });
        if (replaced != 1)
            throw new InvalidDataException("ImmolatingDeath MakeDamageBuilder call count " + replaced);
        PartyFiveKit.RemapFlowOffsets(asset, uber, beforeReplace);
        MayhemFixKit.RecalcContextSkips(asset, uber);
        PartyFiveKit.VerifyJumps(asset, uber);
        var finalStarts = PartyFiveKit.StatementStarts(asset, uber.ScriptBytecode!);

        // Rewrite EVERY external thunk entry literal to its final statement start.
        foreach (var (ef, literal, oldIdx) in stubUpdates)
        {
            int newIdx;
            if (ef.ObjectName.ToString() == "DeathbombOnDeath" && oldIdx == oldEntryIdx)
                newIdx = insertIdx; // enter the new burn gate block first
            else
            {
                newIdx = oldIdx > deadIdx ? oldIdx - 1 : oldIdx;
                if (newIdx >= insertIdx) newIdx += inserted.Count;
            }
            if (newIdx < 0 || newIdx >= finalStarts.Count)
                throw new InvalidDataException("ImmolatingDeath thunk target out of range");
            literal.Value = (int)finalStarts[newIdx];
        }
    }

    /// <summary>Remaps every absolute flow offset after one statement was
    /// deleted at <paramref name="removedIdx"/>. Separate from
    /// <see cref="PartyFiveKit.RemapFlowOffsets"/> because that helper assumes
    /// statements were only resized in place; with a deletion, using pre-edit
    /// starts maps targets after the removed statement one statement too far.</summary>
    private static void RemapFlowOffsetsAfterDeletion(UAsset asset, FunctionExport fn,
        List<uint> oldStarts, int removedIdx)
    {
        var curStarts = PartyFiveKit.StatementStarts(asset, fn.ScriptBytecode!);
        uint Map(uint target)
        {
            int idx = 0;
            for (int i = 0; i < oldStarts.Count; i++)
            {
                if (oldStarts[i] <= target) idx = i; else break;
            }
            if (idx == removedIdx)
                throw new InvalidDataException(
                    $"ImmolatingDeath flow target {target} points at removed statement #{removedIdx}");
            int newIdx = idx > removedIdx ? idx - 1 : idx;
            newIdx = Math.Min(newIdx, curStarts.Count - 1);
            return curStarts[newIdx] + (target - oldStarts[idx]);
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
    }

    private static void PatchScheduledNap(UAsset asset)
    {
        MakeCdoNameInline(asset);
        var uber = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal))
            ?? throw new InvalidDataException("ScheduledNap Ubergraph missing");
        NeutralizeOutBoolFunction(asset,
            asset.Exports.OfType<FunctionExport>().First(f => f.ObjectName.ToString() == "ProcessDealtRawDamages"));
        var oldStmts = uber.ScriptBytecode ?? throw new InvalidDataException("ScheduledNap Ubergraph empty");
        var counterPtr = oldStmts.SelectMany(WalkExprs).OfType<EX_InstanceVariable>()
            .First(e => PartyFiveKit.FieldName(e.Variable) == "WarmingBuffStackCount").Variable;

        var acClass = LuneSkillsKit.EnsureObjectImport(asset,
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats",
            "AC_jRPG_CharacterBattleStats_C", "BlueprintGeneratedClass", "/Script/Engine");
        var exhaustClass = FindClassImport(asset, "BP_BattleBuff_Exhaust_C",
            "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Exhaust");
        var regenClass = FindClassImport(asset, "BP_BattleBuff_Regen_C",
            "/Game/Gameplay/Buffs/UniqueBuffs/BP_BattleBuff_Regen");

        var statsLocal = LocalPtr(asset, uber, "K2Node_Event_CharacterStats");
        var entryLocal = LocalPtr(asset, uber, "EntryPoint");
        var boolTarget = LocalPtr(asset, uber, "CallFunc_IsBuffTarget_IsTarget");
        var intNext = EnsureLocal(asset, uber, "E33NapNext", LocalKind.Int);
        var boolDue = EnsureLocal(asset, uber, "E33NapDue", LocalKind.Bool);
        var objBuff = EnsureLocal(asset, uber, "E33NapBuff", LocalKind.Object);
        var boolActivated = EnsureLocal(asset, uber, "E33NapActivated", LocalKind.Bool);

        KismetExpression L(KismetPropertyPointer ptr) => new EX_LocalVariable { Variable = ptr };
        KismetExpression Stats() => L(statsLocal);
        KismetExpression Counter() => new EX_InstanceVariable { Variable = counterPtr };
        var emptyPtr = new KismetPropertyPointer(new FFieldPath());
        KismetExpression BcRead()
        {
            var bcPtr = new KismetPropertyPointer(new FFieldPath(
                new[] { FName.FromString(asset, "BattleBuffComponent") }, acClass));
            return new EX_Context
            {
                ObjectExpression = Stats(),
                RValuePointer = bcPtr,
                ContextExpression = new EX_InstanceVariable { Variable = bcPtr },
            };
        }
        var addInt = EnsureMathFn(asset, "Add_IntInt");
        var geInt = EnsureMathFn(asset, "GreaterEqual_IntInt");
        var spawnObj = EnsureEngineFunction(asset, "GameplayStatics", "SpawnObject");
        var setInt = EnsureEngineFunction(asset, "KismetSystemLibrary", "SetIntPropertyByName");

        var notifyTpl = oldStmts.FirstOrDefault(st => MayhemFixKit.WalkHas(st, e =>
            e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "NotifyLuminaPassiveEffectBuff"));
        KismetExpression? notifyStmt = null;
        if (notifyTpl is EX_Context nctx)
            notifyStmt = new EX_Context
            {
                ObjectExpression = MayhemFixKit.CloneKismet(nctx.ObjectExpression),
                RValuePointer = new KismetPropertyPointer(new FFieldPath()),
                ContextExpression = MayhemFixKit.CloneKismet(nctx.ContextExpression),
            };

        var stmts = new List<KismetExpression>();
        var fixups = new List<(KismetExpression Jump, int Target)>();
        void Add(KismetExpression e) => stmts.Add(e);
        void JumpIf(EX_JumpIfNot j, int target) => fixups.Add((j, target));

        Add(new EX_ComputedJump { CodeOffsetExpression = L(entryLocal) });
        Add(new EX_LocalVirtualFunction
        {
            VirtualFunctionName = FName.FromString(asset, "IsBuffTarget"),
            Parameters = new KismetExpression[] { Stats(), L(boolTarget) },
        });
        var jNotTarget = new EX_JumpIfNot { BooleanExpression = L(boolTarget) };
        Add(jNotTarget);

        // next = counter + 1; counter = next
        Add(new EX_Let
        {
            Value = intNext,
            Variable = L(intNext),
            Expression = new EX_CallMath
            {
                StackNode = addInt,
                Parameters = new KismetExpression[] { Counter(), new EX_IntConst { Value = 1 } },
            },
        });
        Add(new EX_Let
        {
            Value = counterPtr,
            Variable = Counter(),
            Expression = L(intNext),
        });
        // if (next < 3) return;
        Add(new EX_LetBool
        {
            VariableExpression = L(boolDue),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = geInt,
                Parameters = new KismetExpression[] { L(intNext), new EX_IntConst { Value = 3 } },
            },
        });
        var jNotDue = new EX_JumpIfNot { BooleanExpression = L(boolDue) };
        Add(jNotDue);
        // counter = 0
        Add(new EX_Let
        {
            Value = counterPtr,
            Variable = Counter(),
            Expression = new EX_IntConst { Value = 0 },
        });

        void ApplyBuff(FPackageIndex buffClass, int desiredTurns)
        {
            // BattleBuffComponent.ActivateBuff adds +1 to TurnDuration when the
            // buff owner is BattleManager.CurrentCharacter (true here: Scheduled
            // Nap fires on the wearer's own turn start). Pre-decrement so the
            // activated buff ends up with exactly the documented 1/2 turns,
            // instead of lasting an extra turn.
            int preDuration = desiredTurns - 1;
            Add(new EX_LetObj
            {
                VariableExpression = L(objBuff),
                AssignmentExpression = new EX_CallMath
                {
                    StackNode = spawnObj,
                    Parameters = new KismetExpression[]
                    {
                        new EX_ObjectConst { Value = buffClass },
                        BcRead(),
                    },
                },
            });
            Add(new EX_CallMath
            {
                StackNode = setInt,
                Parameters = new KismetExpression[]
                {
                    L(objBuff),
                    new EX_NameConst { Value = FName.FromString(asset, "TurnDuration") },
                    new EX_IntConst { Value = preDuration },
                },
            });
            Add(new EX_Context
            {
                ObjectExpression = Stats(),
                RValuePointer = emptyPtr,
                ContextExpression = new EX_LocalVirtualFunction
                {
                    VirtualFunctionName = FName.FromString(asset, "ActivateBuff"),
                    Parameters = new KismetExpression[]
                    {
                        L(objBuff),
                        new EX_ByteConst { Value = 4 },
                        Stats(),
                        L(boolActivated),
                    },
                },
            });
        }
        ApplyBuff(exhaustClass, 1);
        ApplyBuff(regenClass, 2);
        if (notifyStmt is not null) Add(MayhemFixKit.CloneKismet(notifyStmt));

        var retLabel = stmts.Count;
        JumpIf(jNotTarget, retLabel);
        JumpIf(jNotDue, retLabel);
        Add(new EX_Return { ReturnExpression = new EX_Nothing() });
        Add(new EX_EndOfScript());

        FinishFunction(asset, uber, stmts, fixups);
        PatchTurnStartStubEntry(asset, uber);
    }

    private static void PatchFireEater(UAsset asset)
    {
        MakeCdoNameInline(asset);
        var uber = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal))
            ?? throw new InvalidDataException("FireEater Ubergraph missing");
        NeutralizeOutBoolFunction(asset,
            asset.Exports.OfType<FunctionExport>().First(f => f.ObjectName.ToString() == "ProcessDealtRawDamages"));

        var acClass = LuneSkillsKit.EnsureObjectImport(asset,
            "/Game/jRPGTemplate/Blueprints/Components/AC_jRPG_CharacterBattleStats",
            "AC_jRPG_CharacterBattleStats_C", "BlueprintGeneratedClass", "/Script/Engine");
        var burnClass = FindClassImport(asset, "BP_BattleBuff_Burn_C",
            "/Game/Gameplay/Buffs/GenericBuff/BP_BattleBuff_Burn");

        var statsLocal = LocalPtr(asset, uber, "K2Node_Event_CharacterStats");
        var entryLocal = LocalPtr(asset, uber, "EntryPoint");
        var boolTarget = ExistsLocal(uber, "CallFunc_IsBuffTarget_IsTarget")
            ? LocalPtr(asset, uber, "CallFunc_IsBuffTarget_IsTarget")
            : EnsureLocal(asset, uber, "E33FeTarget", LocalKind.Bool);
        var intStacks = EnsureLocal(asset, uber, "E33FeStacks", LocalKind.Int);
        var intConsumed = EnsureLocal(asset, uber, "E33FeConsumed", LocalKind.Int);
        var boolGe2 = EnsureLocal(asset, uber, "E33FeGe2", LocalKind.Bool);
        var boolConsumed2 = EnsureLocal(asset, uber, "E33FeConsumed2", LocalKind.Bool);

        KismetExpression L(KismetPropertyPointer ptr) => new EX_LocalVariable { Variable = ptr };
        KismetExpression Stats() => L(statsLocal);
        var emptyPtr = new KismetPropertyPointer(new FFieldPath());
        KismetExpression BcRead()
        {
            var bcPtr = new KismetPropertyPointer(new FFieldPath(
                new[] { FName.FromString(asset, "BattleBuffComponent") }, acClass));
            return new EX_Context
            {
                ObjectExpression = Stats(),
                RValuePointer = bcPtr,
                ContextExpression = new EX_InstanceVariable { Variable = bcPtr },
            };
        }
        var ge = EnsureMathFn(asset, "GreaterEqual_IntInt");
        var eqInt = EnsureMathFn(asset, "EqualEqual_IntInt");

        var notifyTpl = (uber.ScriptBytecode ?? Array.Empty<KismetExpression>())
            .FirstOrDefault(st => MayhemFixKit.WalkHas(st, e =>
                e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "NotifyLuminaPassiveEffectBuff"));
        KismetExpression? notifyStmt = null;
        if (notifyTpl is not null && notifyTpl is EX_Context nctx)
            notifyStmt = new EX_Context
            {
                ObjectExpression = MayhemFixKit.CloneKismet(nctx.ObjectExpression),
                RValuePointer = new KismetPropertyPointer(new FFieldPath()),
                ContextExpression = MayhemFixKit.CloneKismet(nctx.ContextExpression),
            };

        var stmts = new List<KismetExpression>();
        var fixups = new List<(KismetExpression Jump, int Target)>();
        void Add(KismetExpression e) => stmts.Add(e);
        void JumpIf(EX_JumpIfNot j, int target) => fixups.Add((j, target));

        // Entry dispatch + wearer-only check.
        Add(new EX_ComputedJump { CodeOffsetExpression = L(entryLocal) });
        Add(new EX_LocalVirtualFunction
        {
            VirtualFunctionName = FName.FromString(asset, "IsBuffTarget"),
            Parameters = new KismetExpression[] { Stats(), L(boolTarget) },
        });
        var jNotTarget = new EX_JumpIfNot { BooleanExpression = L(boolTarget) };
        Add(jNotTarget);

        // stacks = BattleBuffComponent.GetActiveBuffCounts(Burn)
        Add(new EX_Let
        {
            Value = intStacks,
            Variable = L(intStacks),
            Expression = new EX_Context
            {
                ObjectExpression = BcRead(),
                RValuePointer = intStacks,
                ContextExpression = new EX_LocalVirtualFunction
                {
                    VirtualFunctionName = FName.FromString(asset, "GetActiveBuffCounts"),
                    Parameters = new KismetExpression[] { new EX_ObjectConst { Value = burnClass } },
                },
            },
        });
        Add(new EX_LetBool
        {
            VariableExpression = L(boolGe2),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = ge,
                Parameters = new KismetExpression[] { L(intStacks), new EX_IntConst { Value = 2 } },
            },
        });
        var jLt2 = new EX_JumpIfNot { BooleanExpression = L(boolGe2) };
        Add(jLt2);

        // BattleBuffComponent.TryRemoveBuffStacks(Burn, 2, out consumed)
        Add(new EX_Context
        {
            ObjectExpression = BcRead(),
            RValuePointer = emptyPtr,
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "TryRemoveBuffStacks"),
                Parameters = new KismetExpression[]
                {
                    new EX_ObjectConst { Value = burnClass },
                    new EX_IntConst { Value = 2 },
                    L(intConsumed),
                },
            },
        });
        // Only grant AP if exactly 2 Burn stacks were actually consumed.
        Add(new EX_LetBool
        {
            VariableExpression = L(boolConsumed2),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = eqInt,
                Parameters = new KismetExpression[] { L(intConsumed), new EX_IntConst { Value = 2 } },
            },
        });
        var jNotConsumed = new EX_JumpIfNot { BooleanExpression = L(boolConsumed2) };
        Add(jNotConsumed);
        // GainAP(1, Lumina passive reason 9)
        Add(new EX_Context
        {
            ObjectExpression = Stats(),
            RValuePointer = emptyPtr,
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GainAP"),
                Parameters = new KismetExpression[] { new EX_IntConst { Value = 1 }, new EX_ByteConst { Value = 9 } },
            },
        });
        if (notifyStmt is not null) Add(MayhemFixKit.CloneKismet(notifyStmt));

        var retLabel = stmts.Count;
        JumpIf(jNotTarget, retLabel);
        JumpIf(jLt2, retLabel);
        JumpIf(jNotConsumed, retLabel);
        Add(new EX_Return { ReturnExpression = new EX_Nothing() });
        Add(new EX_EndOfScript());

        FinishFunction(asset, uber, stmts, fixups);
        PatchTurnStartStubEntry(asset, uber);
    }

    private static FPackageIndex FindClassImport(UAsset asset, string className, string packagePath)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == className && imp.ClassName.ToString() == "BlueprintGeneratedClass")
                return FPackageIndex.FromImport(i);
        }
        return LuneSkillsKit.EnsureObjectImport(asset, packagePath, className,
            "BlueprintGeneratedClass", "/Script/Engine");
    }

    private static List<uint> FinishFunction(UAsset asset, FunctionExport fn,
        List<KismetExpression> stmts, List<(KismetExpression Jump, int Target)> fixups)
    {
        fn.ScriptBytecode = stmts.ToArray();
        var starts = new List<uint>();
        uint pos = 0;
        foreach (var s in stmts) { starts.Add(pos); pos += (uint)s.GetSize(asset); }
        foreach (var (jump, target) in fixups)
        {
            switch (jump)
            {
                case EX_Jump j: j.CodeOffset = starts[target]; break;
                case EX_JumpIfNot jn: jn.CodeOffset = starts[target]; break;
            }
        }
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
        return starts;
    }

    private static void PatchTurnStartStubEntry(UAsset asset, FunctionExport uber)
    {
        var starts = PartyFiveKit.StatementStarts(asset, uber.ScriptBytecode!);
        if (starts.Count < 2) throw new InvalidDataException("Ubergraph too short for entry");
        int entry = (int)starts[1];
        var stub = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "OnCharacterTurnStart")
            ?? throw new InvalidDataException("OnCharacterTurnStart stub missing");
        int patched = 0;
        foreach (var st in stub.ScriptBytecode ?? Array.Empty<KismetExpression>())
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_IntConst ic && ic.Value == 53) { ic.Value = entry; patched++; }
                else if (e is EX_IntConst ic2 && ic2.Value == 10 && patched == 0) { /* maybe already */ }
            });
        if (patched == 0)
        {
            // fallback: patch the only integer argument of the ubergraph call
            foreach (var st in stub.ScriptBytecode ?? Array.Empty<KismetExpression>())
                MayhemFixKit.Walk(new[] { st }, e =>
                {
                    if (e is EX_IntConst ic) { ic.Value = entry; patched++; }
                });
        }
        if (patched == 0) throw new InvalidDataException("OnCharacterTurnStart entry literal not found");
    }

    // ───────────────────────────── generic helpers ─────────────────────────────

    private static UAsset Open(string path)
    {
        var map = DataTableEditor.Mappings;
        return map != null
            ? new UAsset(path, EngineVersion.VER_UE5_4, map)
            : new UAsset(path, EngineVersion.VER_UE5_4);
    }

    private static string StageVanilla(string modDir, string fileName, string tablesRoot, string relUnderSandfall)
    {
        // FindAsset/FindTablesAsset match the .uasset filename. Without the
        // extension this returned null for an already-staged asset and copied
        // vanilla over it, wiping earlier DamageCapKit/CritDamageKit edits.
        fileName = Path.GetFileName(fileName);
        if (!fileName.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase))
            fileName += ".uasset";
        var existing = PictosCreateKit.FindAsset(modDir, fileName);
        if (existing is not null) return existing;
        var src = Path.Combine(EditorPaths.RepoRoot, "work", "tables", tablesRoot, relUnderSandfall);
        if (!File.Exists(src))
            src = FileCopy.FindTablesAsset(fileName);
        if (src is null)
        {
            PictosCreateKit.EnsureExtracted(fileName);
            src = FileCopy.FindTablesAsset(fileName);
        }
        if (src is null) throw new FileNotFoundException("vanilla asset not found: " + fileName);
        var idx = src.IndexOf("Sandfall", StringComparison.Ordinal);
        if (idx < 0) throw new InvalidDataException(fileName + " is not under Sandfall/");
        var dest = Path.Combine(modDir, src[idx..]);
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        FileCopy.AssetPair(src, dest);
        return dest;
    }

    private static IEnumerable<KismetExpression> WalkExprs(KismetExpression root)
    {
        var list = new List<KismetExpression>();
        MayhemFixKit.Walk(new[] { root }, e => list.Add(e));
        return list;
    }

    private enum LocalKind { Bool, Double, Int, Byte, Object }

    private static bool ExistsLocal(FunctionExport fn, string name) =>
        (fn.LoadedProperties ?? Array.Empty<FProperty>()).Any(p => p.Name.ToString() == name);

    private static KismetPropertyPointer LocalPtr(UAsset asset, FunctionExport fn, string name) =>
        new(new FFieldPath(new[] { FName.FromString(asset, name) },
            FPackageIndex.FromExport(asset.Exports.IndexOf(fn))));

    private static KismetPropertyPointer EnsureLocal(UAsset asset, FunctionExport fn, string name, LocalKind kind)
    {
        var props = (fn.LoadedProperties ?? Array.Empty<FProperty>()).ToList();
        var existing = props.FirstOrDefault(p => p.Name.ToString() == name);
        if (existing is not null)
        {
            NormalizeArrayDim(existing);
            return LocalPtr(asset, fn, name);
        }
        bool Matches(FProperty p) => kind switch
        {
            LocalKind.Bool => p is FBoolProperty,
            LocalKind.Double => p is FGenericProperty gp && gp.SerializedType?.ToString() == "DoubleProperty",
            LocalKind.Int => p is FGenericProperty gi && gi.SerializedType?.ToString() == "IntProperty",
            LocalKind.Byte => p is FByteProperty,
            LocalKind.Object => p is FObjectProperty,
            _ => false,
        };
        var tpl = props.FirstOrDefault(p => Matches(p) && !p.PropertyFlags.HasFlag(EPropertyFlags.CPF_Parm))
            ?? asset.Exports.OfType<FunctionExport>()
                .SelectMany(f => f.LoadedProperties ?? Array.Empty<FProperty>())
                .FirstOrDefault(p => Matches(p) && !p.PropertyFlags.HasFlag(EPropertyFlags.CPF_Parm));
        FProperty prop;
        if (tpl is not null)
        {
            prop = (FProperty)ShallowClone(tpl);
        }
        else
        {
            prop = kind switch
            {
                LocalKind.Bool => new FBoolProperty { SerializedType = FName.FromString(asset, "BoolProperty"), ElementSize = 1 },
                LocalKind.Double => new FGenericProperty { SerializedType = FName.FromString(asset, "DoubleProperty"), ElementSize = 8 },
                LocalKind.Int => new FGenericProperty { SerializedType = FName.FromString(asset, "IntProperty"), ElementSize = 4 },
                LocalKind.Byte => new FByteProperty { SerializedType = FName.FromString(asset, "ByteProperty"), ElementSize = 1, Enum = FPackageIndex.FromRawIndex(0) },
                LocalKind.Object => new FObjectProperty { SerializedType = FName.FromString(asset, "ObjectProperty"), ElementSize = 8 },
                _ => throw new ArgumentOutOfRangeException(nameof(kind)),
            };
        }
        prop.Name = FName.FromString(asset, name);
        prop.SerializedType = FName.FromString(asset, prop.SerializedType?.ToString() ?? "IntProperty");
        prop.Flags = (EObjectFlags)0;
        prop.MetaDataMap = null;
        // Vanilla locals use ArrayDim = TArray (1). UAssetAPI defaults new
        // FProperty instances to NotAnArray (0), which makes the VM reserve a
        // zero-byte frame slot for the local; writes/reads then fail and any
        // gate using it (e.g. Burning Heart's Fire check) never passes.
        NormalizeArrayDim(prop);
        prop.PropertyFlags = EPropertyFlags.CPF_None;
        prop.RepIndex = 0;
        prop.RepNotifyFunc = null;
        prop.BlueprintReplicationCondition = default;
        props.Add(prop);
        fn.LoadedProperties = props.ToArray();
        return LocalPtr(asset, fn, name);
    }

    private static void NormalizeArrayDim(FProperty prop)
    {
        prop.ArrayDim = EArrayDim.TArray;
        if (prop is FArrayProperty array && array.Inner is not null)
            NormalizeArrayDim(array.Inner);
    }

    private static object ShallowClone(object o) =>
        o.GetType().GetMethod("MemberwiseClone",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(o, null)!;

    private static void SetInlineText(TextPropertyData t, string value)
    {
        t.HistoryType = TextHistoryType.None;
        t.Flags = ETextFlag.CultureInvariant;
        t.Namespace = null;
        t.TableId = null;
        t.Value = new FString(value);
        t.CultureInvariantString = new FString(value);
    }

    private static void MakeCdoNameInline(UAsset asset)
    {
        var cdo = asset.Exports.OfType<NormalExport>()
            .FirstOrDefault(e => e.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal));
        if (cdo is null) return;
        foreach (var p in cdo.Data.OfType<TextPropertyData>())
        {
            var nm = DataTableEditor.CleanName(p.Name);
            if (nm is not ("Name" or "Description")) continue;
            // Pictos15Support.Create retargets None fields to inline text after patch.
            SetInlineText(p, "");
        }
    }

    private static void NeutralizeOutBoolFunction(UAsset asset, FunctionExport fn)
    {
        EX_LocalOutVariable? outVar = null;
        foreach (var e in fn.ScriptBytecode ?? Array.Empty<KismetExpression>())
        {
            if (e is EX_LetBool lb
                && lb.VariableExpression is EX_LocalOutVariable lo
                && PartyFiveKit.FieldName(lo.Variable) == "Out")
                outVar = lo;
        }
        if (outVar is null && ExistsLocal(fn, "Out"))
            outVar = new EX_LocalOutVariable { Variable = LocalPtr(asset, fn, "Out") };
        if (outVar is null) throw new InvalidDataException(fn.ObjectName + ": Out local not found");
        fn.ScriptBytecode = new KismetExpression[]
        {
            new EX_LetBool
            {
                VariableExpression = (KismetExpression)MayhemFixKit.CloneKismet(outVar),
                AssignmentExpression = new EX_False(),
            },
            new EX_Return { ReturnExpression = new EX_Nothing() },
            new EX_EndOfScript(),
        };
    }

    private static void PatchBurningHeart(UAsset asset, string id, float pct)
    {
        MakeCdoNameInline(asset);
        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString() == "ProcessDealtRawDamages")
            ?? throw new InvalidDataException(id + ": ProcessDealtRawDamages missing");
        var stmts = (fn.ScriptBytecode ?? throw new InvalidDataException(id + ": no bytecode")).ToList();

        // Wearer status check: GetTargetCharacter -> GetSourceCharacter (self Burn).
        int switched = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is EX_LocalVirtualFunction vf
                    && vf.VirtualFunctionName.ToString() == "GetTargetCharacter")
                {
                    vf.VirtualFunctionName = FName.FromString(asset, "GetSourceCharacter");
                    switched++;
                }
            });
        if (switched != 1)
            throw new InvalidDataException(id + ": expected 1 GetTargetCharacter call, got " + switched);

        // Add the Fire element gate after the HasBuffOfClass jump, before the modifier block.
        int hasJump = -1;
        for (int i = 0; i < stmts.Count; i++)
        {
            bool has = false;
            MayhemFixKit.Walk(new[] { stmts[i] }, e =>
            {
                if (e is EX_LocalVirtualFunction vf && vf.VirtualFunctionName.ToString() == "HasBuffOfClass") has = true;
            });
            if (has) { hasJump = i + 1; break; }
        }
        if (hasJump < 0) throw new InvalidDataException(id + ": HasBuffOfClass jump not found");
        // Find the statement that computes the bool (index just after HasBuffOfClass statement)
        // and the JumpIfNot consuming it.
        int existingBoolStmt = -1;
        for (int i = 0; i < stmts.Count; i++)
        {
            if (stmts[i] is EX_LetBool lb
                && lb.AssignmentExpression is EX_Context ctx
                && ctx.ContextExpression is EX_LocalVirtualFunction vf
                && vf.VirtualFunctionName.ToString() == "HasBuffOfClass")
            { existingBoolStmt = i; break; }
        }
        if (existingBoolStmt >= 0 && existingBoolStmt + 1 < stmts.Count
            && stmts[existingBoolStmt + 1] is EX_JumpIfNot)
            hasJump = existingBoolStmt + 2;
        else if (existingBoolStmt >= 0)
            hasJump = existingBoolStmt + 1;

        // Reuse the dead IsBuffTarget bool local for the element gate.
        var boolLocalPtr = LocalPtr(asset, fn, "CallFunc_IsBuffTarget_IsTarget");
        var byteElemPtr = EnsureLocal(asset, fn, "E33BHFinalElement", LocalKind.Byte);
        KismetExpression L(KismetPropertyPointer ptr) => new EX_LocalVariable { Variable = ptr };
        // Clone the BattleDamages parameter read from the function's first Context.
        KismetExpression? bdObj = null;
        foreach (var st in stmts)
        {
            if (st is EX_Context c && c.ObjectExpression is EX_LocalOutVariable lo
                && PartyFiveKit.FieldName(lo.Variable) == "BattleDamages")
            { bdObj = MayhemFixKit.CloneKismet(c.ObjectExpression); break; }
        }
        if (bdObj is null) throw new InvalidDataException(id + ": BattleDamages parameter not found");
        // Use BattleDamages.GetFinalBaseElement(out byte element), matching vanilla.
        // Note: no DamageReason filter is applied (mirrors the donor damage-modifier
        // path), so Burn DoT ticks (DamageReason 2) whose final base element is Fire
        // also receive the bonus; non-Fire damage does not.
        var getFinalElem = new EX_Context
        {
            ObjectExpression = bdObj,
            RValuePointer = new KismetPropertyPointer(new FFieldPath()),
            ContextExpression = new EX_LocalVirtualFunction
            {
                VirtualFunctionName = FName.FromString(asset, "GetFinalBaseElement"),
                Parameters = new KismetExpression[] { L(byteElemPtr) },
            },
        };
        var eqByte = EnsureMathFn(asset, "EqualEqual_ByteByte");
        var setBool = new EX_LetBool
        {
            VariableExpression = L(boolLocalPtr),
            AssignmentExpression = new EX_CallMath
            {
                StackNode = eqByte,
                Parameters = new KismetExpression[] { L(byteElemPtr), new EX_ByteConst { Value = 2 } },
            },
        };
        var gate = new EX_JumpIfNot { BooleanExpression = L(boolLocalPtr) };
        // Target is the function's Out=false block (the last EX_LetBool before Return).
        int falseIdx = -1;
        for (int i = stmts.Count - 1; i >= 0; i--)
            if (stmts[i] is EX_LetBool lb2 && lb2.VariableExpression is EX_LocalOutVariable lo2
                && PartyFiveKit.FieldName(lo2.Variable) == "Out")
            { falseIdx = i; break; }
        if (falseIdx < 0) throw new InvalidDataException(id + ": Out=false block not found");

        var inserted = new List<KismetExpression> { getFinalElem, setBool, gate };
        var oldStarts = PartyFiveKit.StatementStarts(asset, stmts);
        uint insertedSize = (uint)inserted.Sum(x => x.GetSize(asset));
        int newFalseIdx = falseIdx >= hasJump ? falseIdx + inserted.Count : falseIdx;
        stmts.InsertRange(hasJump, inserted);
        fn.ScriptBytecode = stmts.ToArray();
        PartyFiveKit.RemapOffsetsForInsertion(asset, fn, oldStarts, hasJump, insertedSize, inserted.Count);
        var newStarts = PartyFiveKit.StatementStarts(asset, fn.ScriptBytecode!);
        gate.CodeOffset = newStarts[newFalseIdx];
        MayhemFixKit.RecalcContextSkips(asset, fn);
        PartyFiveKit.VerifyJumps(asset, fn);
    }

    /// <summary>Ensures a canonical vanilla engine-library call import:
    /// Package /Script/Engine -> library Class -> function Object.</summary>
    private static FPackageIndex EnsureEngineFunction(UAsset asset, string library, string functionName)
    {
        // Reuse an existing canonical import if present.
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() != functionName) continue;
            if (!imp.OuterIndex.IsImport()) continue;
            var outer = asset.Imports[Math.Abs(imp.OuterIndex.Index) - 1];
            if (outer.ObjectName.ToString() == library && IsCanonicalCallImport(asset, imp, outer, library))
                return FPackageIndex.FromImport(i);
        }

        // Package /Script/Engine.
        FPackageIndex? enginePkg = null;
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == "/Script/Engine" && imp.ClassName.ToString() == "Package")
            { enginePkg = FPackageIndex.FromImport(i); break; }
        }
        enginePkg ??= asset.AddImport(new Import("/Script/CoreUObject", "Package",
            FPackageIndex.FromRawIndex(0), "/Script/Engine", false, asset));

        // Library class import: ClassName=Class, outer=/Script/Engine package.
        FPackageIndex? lib = null;
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() != library) continue;
            if (imp.ClassName.ToString() != "Class") continue;
            if (!imp.OuterIndex.IsImport()) continue;
            var outer = asset.Imports[Math.Abs(imp.OuterIndex.Index) - 1];
            if (outer.ObjectName.ToString() != "/Script/Engine") continue;
            lib = FPackageIndex.FromImport(i); break;
        }
        lib ??= asset.AddImport(new Import("/Script/CoreUObject", "Class",
            enginePkg, library, false, asset));

        // Function import: ClassName=Object under the library Class import.
        return asset.AddImport(new Import("/Script/CoreUObject", "Object",
            lib, functionName, false, asset));
    }

    /// <summary>Math helper: prefer LuneSkillsKit's sibling-cloning helper; fall back
    /// to the canonical /Script/Engine -> KismetMathLibrary -> Object shape.</summary>
    private static FPackageIndex EnsureMathFn(UAsset asset, string functionName)
    {
        try { return LuneSkillsKit.EnsureKismetMathFn(asset, functionName); }
        catch (InvalidDataException)
        {
            return EnsureEngineFunction(asset, "KismetMathLibrary", functionName);
        }
    }

    private static bool IsCanonicalCallImport(UAsset asset, Import callImp, Import outerClass, string library)
    {
        if (callImp.ClassName.ToString() != "Object") return false;
        if (callImp.ClassPackage.ToString() != "/Script/CoreUObject") return false;
        if (outerClass.ObjectName.ToString() != library) return false;
        if (outerClass.ClassName.ToString() != "Class") return false;
        if (outerClass.ClassPackage.ToString() != "/Script/CoreUObject") return false;
        if (!outerClass.OuterIndex.IsImport()) return false;
        var pkg = asset.Imports[Math.Abs(outerClass.OuterIndex.Index) - 1];
        return pkg.ObjectName.ToString() == "/Script/Engine"
            && pkg.ClassName.ToString() == "Package";
    }

    private static FPackageIndex FindOrEnsureClassImport(UAsset asset, string className, string packagePath)
    {
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == className && imp.ClassName.ToString() == "BlueprintGeneratedClass")
                return FPackageIndex.FromImport(i);
        }
        return LuneSkillsKit.EnsureObjectImport(asset, packagePath, className,
            "BlueprintGeneratedClass", "/Script/Engine");
    }

    private static void EnsureBalancingFloat(string modDir, string donorKey, string key, float value)
    {
        var path = PictosCreateKit.FindAsset(modDir, "DT_Balancing_Luminas.uasset")
            ?? throw new FileNotFoundException("DT_Balancing_Luminas");
        var ed = new DataTableEditor(path);
        if (!ed.HasRow(key)) ed.CloneRow(donorKey, key);
        ed.Apply(new JObject { [key] = new JObject { ["FloatValue"] = value } }.ToString());
        ed.Save(path);
    }
}
