using E33ModEditor.Core.Localization;
using Newtonsoft.Json.Linq;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.Kismet.Bytecode;
using UAssetAPI.Kismet.Bytecode.Expressions;
using UAssetAPI.PropertyTypes.Objects;
using UAssetAPI.PropertyTypes.Structs;
using UAssetAPI.UnrealTypes;

namespace E33ModEditor.Core;

/// <summary>
/// <b>Unlucky Mark</b>: using a Skill that costs exactly 13 AP applies Mark to
/// all enemies. Nothing happens at 12 or 14 AP.
///
/// Built from the vanilla weapon passive <c>BP_LU_InflictMarkIfLess4Ap</c>:
/// it already binds <c>OnSkillPreExecution</c>, gates on a normal Skill
/// (<c>SkillType == 1</c>) and applies <c>BP_BattleBuff_Marked</c> to all alive
/// enemies. The clone changes only the cost comparison:
/// <c>GetSkillCost() &lt;= 3</c> becomes <c>GetSkillCost() == 13</c>.
/// </summary>
public static class UnluckyMarkKit
{
    public const string Id = "UnluckyMark";
    public const string DisplayName = "Unlucky Mark";
    public const string Description =
        "Using a Skill that costs exactly 13 AP applies Mark to all enemies.";
    public const int ApCost = 13;
    public const int LuminaCost = 13;

    private const string DonorBp = "BP_LU_InflictMarkIfLess4Ap";
    private const string DonorDa = "DA_GearPictos_DoubleBurn";
    private const string DonorRow = "MarkOnBreak";
    private const string NewBpStem = "BP_LU_" + Id;
    private const string NewDaStem = "DA_GearPictos_" + Id;

    private const string GearDir = "Sandfall/Content/Gameplay/Pictos/Gear/NewLumina";
    private const string GearGameDir = "Gameplay/Pictos/Gear/NewLumina";
    private const string PassiveDir = "Sandfall/Content/Gameplay/Lumina/Passives";

    private static readonly string[] ItemTables = { "DT_jRPG_Items", "DT_jRPG_Items_Composite" };

    private const string StatHp = "E_jRPG_StatType::NewEnumerator1";
    private const string StatDef = "E_jRPG_StatType::NewEnumerator4";
    private const string StatCrit = "E_jRPG_StatType::NewEnumerator6";
    private const string StatSpd = "E_jRPG_StatType::NewEnumerator7";

    public static IEnumerable<(string Id, string DisplayName)> CreatedPictos
    {
        get { yield return (Id, DisplayName); }
    }

    public static bool IsStaged(string modDir) =>
        PictosCreateKit.FindAsset(modDir, NewBpStem + ".uasset") is not null
        && PictosCreateKit.FindAsset(modDir, NewDaStem + ".uasset") is not null;

    public static int Apply(string modDir)
    {
        PictosCreateKit.EnsureExtracted(DonorBp);
        PictosCreateKit.EnsureExtracted(DonorDa);
        PictosCreateKit.EnsureExtracted("ST_PassiveEffects");
        var srcBp = FileCopy.FindTablesAsset(DonorBp + ".uasset")
            ?? throw new FileNotFoundException(DonorBp + ".uasset");
        var srcDa = FileCopy.FindTablesAsset(DonorDa + ".uasset")
            ?? throw new FileNotFoundException(DonorDa + ".uasset");

        var bpDest = Path.Combine(modDir, PassiveDir, NewBpStem + ".uasset");
        CloneBlueprint(srcBp, bpDest);
        var daDest = Path.Combine(modDir, GearDir, NewDaStem + ".uasset");
        PictosCreateKit.CloneGearData(srcDa, daDest, NewDaStem, Id);

        // Standard picto two-stat spread: Speed + Crit, chroma 1.2.
        var spread = new StatSpread(0f, 0f, 1.00f, 1.00f, 1.20f, 0, 0, 51, 16);

        foreach (var table in ItemTables)
        {
            var path = PictosCreateKit.FindAsset(modDir, table + ".uasset")
                ?? throw new FileNotFoundException(table);
            var ed = new DataTableEditor(path);
            ed.CloneRow(DonorRow, Id);
            RewriteItem(ed, Id);
            ed.Apply(new JObject { [Id] = ItemStatEdit(spread) }.ToString());
            ed.Save(path);
        }

        var pePath = PictosCreateKit.FindAsset(modDir, "DT_PassiveEffects.uasset")
            ?? throw new FileNotFoundException("DT_PassiveEffects");
        var pe = new DataTableEditor(pePath);
        pe.CloneRow(DonorRow, Id);
        if (pe.TryGetRow(Id, out var peRow))
        {
            PictosCreateKit.SetRowText(pe, peRow, "Name",
                $"PASSIVE_{Id}_Name", DisplayName);
            PictosCreateKit.SetRowText(pe, peRow, "Description",
                $"PASSIVE_{Id}_Description", Description);
            foreach (var f in peRow.Value)
                if (DataTableEditor.CleanName(f.Name) == "LuminaCost" && f is IntPropertyData c)
                    c.Value = LuminaCost;
            SetBattleBuffs(pe, peRow, new[]
            {
                ($"/Game/Gameplay/Lumina/Passives/{NewBpStem}", $"{NewBpStem}_C"),
            });
        }
        pe.Save(pePath);

        var defPath = PictosCreateKit.FindAsset(modDir, "DT_PictosDefinitions.uasset")
            ?? throw new FileNotFoundException("DT_PictosDefinitions");
        var def = new DataTableEditor(defPath);
        def.CloneRow(DonorRow, Id);
        if (def.TryGetRow(Id, out var defRow))
            foreach (var f in defRow.Value)
                if (DataTableEditor.CleanName(f.Name) == "ItemID" && f is NamePropertyData nm)
                    nm.Value = new FName(def.Asset, Id);
        def.Apply(new JObject { [Id] = DefStatEdit(spread) }.ToString());
        def.Save(defPath);

        PictosCreateKit.ClonePictoIconRows(modDir, new[] { (DonorRow, Id) });

        var st = PictosCreateKit.FindAsset(modDir, "ST_PassiveEffects.uasset");
        if (st != null)
            DataTableEditor.AddStringTableEntries(st, new Dictionary<string, string>
            {
                [$"PASSIVE_{Id}_Name"] = DisplayName,
                [$"PASSIVE_{Id}_Description"] = Description,
            });

        Console.WriteLine($"[unlucky-mark] {DisplayName}: Skill cost == {ApCost} AP");
        return 1;
    }

    public static void Remove(string modDir) =>
        PictosCreateKit.DeleteGenerated(modDir, new[] { Id });

    private static void CloneBlueprint(string srcUasset, string destUasset)
    {
        PictosCreateKit.CopyPair(srcUasset, destUasset);
        var asset = PictosCreateKit.OpenAsset(destUasset);
        PictosCreateKit.RetargetPackage(asset, destUasset, DonorBp, NewBpStem);

        // Retarget the bare donor token too (the CDO Name and any references
        // that use the short id rather than the BP_LU_ stem).
        var names = asset.GetNameMapIndexList();
        for (int i = 0; i < names.Count; i++)
        {
            var s = names[i]?.Value;
            if (string.IsNullOrEmpty(s)) continue;
            var next = s;
            if (next == "CallFunc_LessEqual_IntInt_ReturnValue")
                next = "CallFunc_EqualEqual_IntInt_ReturnValue";
            else if (next.Contains("InflictMarkIfLess4Ap", StringComparison.Ordinal))
                next = next.Replace("InflictMarkIfLess4Ap", Id, StringComparison.Ordinal);
            if (next != s) asset.SetNameReference(i, FString.FromString(next));
        }

        foreach (var export in asset.Exports.OfType<NormalExport>())
        {
            if (!export.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal)) continue;
            foreach (var p in export.Data)
            {
                var n = DataTableEditor.CleanName(p.Name);
                if (n == "Name" && p is TextPropertyData name)
                    SetInlineText(name, $"BUFF_{Id}_Name", DisplayName);
                else if (n == "Description" && p is TextPropertyData desc)
                    SetInlineText(desc, $"BUFF_{Id}_Description", Description);
            }
        }

        var fn = asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal))
            ?? throw new InvalidDataException(DonorBp + " has no ExecuteUbergraph function");
        var stmts = fn.ScriptBytecode ?? throw new InvalidDataException(DonorBp + " has no bytecode");

        var eqInt = LuneSkillsKit.EnsureKismetMathFn(asset, "EqualEqual_IntInt");
        int patched = 0;
        foreach (var st in stmts)
            MayhemFixKit.Walk(new[] { st }, e =>
            {
                if (e is not EX_CallMath cm || cm.Parameters.Length != 2) return;
                if (!cm.StackNode.IsImport()) return;
                var imp = cm.StackNode.ToImport(asset).ObjectName.ToString();
                if (imp is not ("LessEqual_IntInt" or "EqualEqual_IntInt")) return;
                if (cm.Parameters[1] is not EX_IntConst cost) return;

                cm.StackNode = eqInt;
                cost.Value = ApCost;
                patched++;
            });
        if (patched != 1)
            throw new InvalidDataException(
                $"{DonorBp}: expected exactly 1 skill-cost comparison, patched {patched}");

        asset.Write(destUasset);
    }

    private static void RewriteItem(DataTableEditor ed, string id)
    {
        if (!ed.TryGetRow(id, out var row)) return;
        foreach (var f in row.Value)
        {
            var n = DataTableEditor.CleanName(f.Name);
            if (n == "Item_HardcodedName" && f is NamePropertyData nm)
                nm.Value = new FName(ed.Asset, id);
            else if (n == "Item_DisplayName")
                PictosCreateKit.SetRowText(ed, row, "Item_DisplayName",
                    $"PASSIVE_{id}_Name", DisplayName);
            else if (n == "ItemDescription")
                PictosCreateKit.SetRowText(ed, row, "ItemDescription",
                    $"PASSIVE_{id}_Description", Description);
            else if (n == "Pictos_Data" && f is ObjectPropertyData o)
                o.Value = EnsureObjectImport(ed.Asset, GearGameDir, NewDaStem);
        }
    }

    private static void SetBattleBuffs(DataTableEditor ed, StructPropertyData row,
        IReadOnlyList<(string Pkg, string Cls)> buffs)
    {
        var field = row.Value.FirstOrDefault(f => DataTableEditor.CleanName(f.Name) == "BattleBuffs")
            as ArrayPropertyData;
        if (field?.Value is null || field.Value.Length == 0
            || field.Value[0] is not SoftObjectPropertyData template) return;
        var list = new List<PropertyData>();
        foreach (var (pkg, cls) in buffs)
        {
            var pathRef = new FSoftObjectPath(new FName(ed.Asset, pkg), new FName(ed.Asset, cls), null);
            var elem = (SoftObjectPropertyData)template.Clone();
            elem.Value = pathRef;
            list.Add(elem);
            if (ed.Asset.SoftObjectPathList is { Count: > 0 } soft) soft.Add(pathRef);
        }
        var neu = (ArrayPropertyData)field.Clone();
        neu.Value = list.ToArray();
        var idx = row.Value.IndexOf(field);
        if (idx >= 0) row.Value[idx] = neu;
    }

    private static void SetInlineText(TextPropertyData t, string key, string value)
    {
        value = ModLocalization.Inline(key, value);
        t.HistoryType = TextHistoryType.None;
        t.Flags = ETextFlag.CultureInvariant;
        t.Namespace = null;
        t.Value = new FString(value);
        t.CultureInvariantString = new FString(value);
        t.TableId = null;
    }

    private readonly record struct StatSpread(
        float Hp, float Def, float Spd, float Crit, float Chroma,
        int ItemHp, int ItemDef, int ItemSpd, int ItemCrit);

    private static JObject ItemStatEdit(StatSpread s)
    {
        var o = new JObject();
        if (s.ItemHp > 0) o[StatHp] = s.ItemHp;
        if (s.ItemDef > 0) o[StatDef] = s.ItemDef;
        if (s.ItemSpd > 0) o[StatSpd] = s.ItemSpd;
        if (s.ItemCrit > 0) o[StatCrit] = s.ItemCrit;
        return new JObject { ["Pictos_ItemStats"] = o };
    }

    private static JObject DefStatEdit(StatSpread s)
    {
        var o = new JObject();
        if (s.Hp > 0) o[StatHp] = s.Hp;
        if (s.Def > 0) o[StatDef] = s.Def;
        if (s.Spd > 0) o[StatSpd] = s.Spd;
        if (s.Crit > 0) o[StatCrit] = s.Crit;
        return new JObject
        {
            ["BaseStatMultipliers"] = o,
            ["ChromaValueMultiplier"] = s.Chroma,
        };
    }

    private static FPackageIndex EnsureObjectImport(UAsset asset, string folder, string objectName)
    {
        var packagePath = "/Game/" + folder + "/" + objectName;
        FPackageIndex? pkgIndex = null;
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            if (imp.ObjectName.ToString() == packagePath && imp.ClassName.ToString() == "Package")
                pkgIndex = FPackageIndex.FromImport(i);
            if (imp.ObjectName.ToString() == objectName && imp.ClassName.ToString() == "BP_DataAsset_Item_Pictos_C")
                return FPackageIndex.FromImport(i);
        }
        pkgIndex ??= asset.AddImport(new Import("/Script/CoreUObject", "Package",
            FPackageIndex.FromRawIndex(0), packagePath, false, asset));
        return asset.AddImport(new Import("/Game/Gameplay/Inventory/BP_DataAsset_Item_Pictos",
            "BP_DataAsset_Item_Pictos_C", pkgIndex, objectName, false, asset));
    }
}
