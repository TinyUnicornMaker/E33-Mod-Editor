using E33ModEditor.Core.Localization;
using Newtonsoft.Json.Linq;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.PropertyTypes.Objects;
using UAssetAPI.PropertyTypes.Structs;
using UAssetAPI.UnrealTypes;

namespace E33ModEditor.Core;

/// <summary>
/// Shared plumbing for the 1.5 Update picto batches. Keeps every batch kit out
/// of the shared pack pipeline/registries while it is being authored.
///
/// Each batch kit lives in its own file (Picto15BatchNNKit.cs) and calls
/// <see cref="Create"/> for each picto after optionally patching a cloned
/// source Blueprint.
/// </summary>
public static class Pictos15Support
{
    public const string PassiveDir = "Sandfall/Content/Gameplay/Lumina/Passives/Picto15";
    public const string PassiveGameDir = "/Game/Gameplay/Lumina/Passives/Picto15";
    public const string GearDir = "Sandfall/Content/Gameplay/Pictos/Gear/NewLumina";
    public const string GearGameDir = "Gameplay/Pictos/Gear/NewLumina";
    public const string DefaultDonorRow = "DoubleBurn";
    public const string DefaultDonorDa = "DA_GearPictos_DoubleBurn";

    private static readonly string[] ItemTables = { "DT_jRPG_Items", "DT_jRPG_Items_Composite" };

    private const string StatHp = "E_jRPG_StatType::NewEnumerator1";
    private const string StatDef = "E_jRPG_StatType::NewEnumerator4";
    private const string StatCrit = "E_jRPG_StatType::NewEnumerator6";
    private const string StatSpd = "E_jRPG_StatType::NewEnumerator7";

    public readonly record struct Spread(
        float Hp, float Def, float Spd, float Crit, float Chroma,
        int ItemHp, int ItemDef, int ItemSpd, int ItemCrit);

    public sealed record PictoSpec(
        string Id,
        string DisplayName,
        string Description,
        int LuminaCost,
        int Tier,
        string[] Tags,
        string SourceBp,
        string DonorRow = DefaultDonorRow,
        string DonorDa = DefaultDonorDa,
        string? SourceBpPath = null,
        Spread? Spread = null,
        string? DonorIconRow = null);

    /// <summary>
    /// Standard two-stat spread (HP/Def for defensive/support tags, Speed/Crit
    /// otherwise), with chroma rising by tier. Override via Spec.Spread when a
    /// picto needs a specific vanilla-style spread.
    /// </summary>
    public static Spread DefaultSpread(int tier, string[] tags)
    {
        bool defensive = tags.Any(t => t is "Defense" or "Shield" or "Heal")
                         && !tags.Any(t => t is "Damage" or "Critical" or "FreeAim" or "BaseAttack" or "Break");
        float chroma = tier switch { 1 => 1.10f, 2 => 1.20f, 3 => 1.35f, 4 => 1.50f, _ => 1.75f };
        return defensive
            ? new Spread(1.00f, 0.95f, 0f, 0f, chroma, 120, 40, 0, 0)
            : new Spread(0f, 0f, 0.95f, 0.95f, chroma, 0, 0, 48, 16);
    }

    /// <summary>
    /// Full standard pipeline for one picto: clone source Blueprint into the
    /// Picto15 passive folder, clone a gear DA, add item/passive/definition/
    /// icon/string-table rows, and write categories. Callers may pass name-map
    /// replacements and/or a Blueprint patch callback before the BP is written.
    /// </summary>
    public static string Create(
        string modDir,
        PictoSpec spec,
        Action<UAsset>? patchBp = null,
        IEnumerable<(string From, string To)>? replacements = null)
    {
        var id = spec.Id;
        var bpStem = "BP_LU_" + id;
        var srcPath = spec.SourceBpPath ?? FileCopy.FindTablesAsset(spec.SourceBp + ".uasset");
        if (srcPath is null)
        {
            PictosCreateKit.EnsureExtracted(spec.SourceBp);
            srcPath = FileCopy.FindTablesAsset(spec.SourceBp + ".uasset");
        }
        if (srcPath is null) throw new FileNotFoundException("donor BP not found: " + spec.SourceBp);

        var bpDest = Path.Combine(modDir, PassiveDir, bpStem + ".uasset");
        Directory.CreateDirectory(Path.GetDirectoryName(bpDest)!);
        PictosCreateKit.CopyPair(srcPath, bpDest);
        var asset = PictosCreateKit.OpenAsset(bpDest);
        PictosCreateKit.RetargetPackage(asset, bpDest, Path.GetFileNameWithoutExtension(srcPath), bpStem);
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
        patchBp?.Invoke(asset);
        RetargetCdoDisplay(asset, id, spec.DisplayName, spec.Description);
        asset.Write(bpDest);

        RegisterRows(modDir, spec);
        return bpDest;
    }

    /// <summary>
    /// Registers the data rows for a picto whose BP was created separately
    /// (custom CDO/patch workflows). BP must live at
    /// /Game/Gameplay/Lumina/Passives/Picto15/BP_LU_&lt;Id&gt;.uasset.
    /// </summary>
    public static void RegisterRows(string modDir, PictoSpec spec)
    {
        var id = spec.Id;
        var nameKey = $"PASSIVE_{id}_Name";
        var descKey = $"PASSIVE_{id}_Description";
        var spread = spec.Spread ?? DefaultSpread(spec.Tier, spec.Tags);
        var daStem = "DA_GearPictos_" + id;

        // Gear Data Asset.
        PictosCreateKit.EnsureExtracted(spec.DonorDa);
        var srcDa = FileCopy.FindTablesAsset(spec.DonorDa + ".uasset")
            ?? throw new FileNotFoundException("donor DA not found: " + spec.DonorDa);
        var daDest = Path.Combine(modDir, GearDir, daStem + ".uasset");
        PictosCreateKit.CloneGearData(srcDa, daDest, daStem, id);

        // Item rows.
        foreach (var table in ItemTables)
        {
            var path = PictosCreateKit.FindAsset(modDir, table + ".uasset")
                ?? throw new FileNotFoundException(table);
            var ed = new DataTableEditor(path);
            ed.CloneRow(spec.DonorRow, id);
            if (ed.TryGetRow(id, out var row))
            {
                RewriteItem(ed, row, id, nameKey, descKey, spec.DisplayName, spec.Description, daStem);
                ed.Apply(new JObject { [id] = ItemStatEdit(spread) }.ToString());
            }
            ed.Save(path);
        }

        // Passive row + categories.
        var pePath = PictosCreateKit.FindAsset(modDir, "DT_PassiveEffects.uasset")
            ?? throw new FileNotFoundException("DT_PassiveEffects");
        var pe = new DataTableEditor(pePath);
        pe.CloneRow(spec.DonorRow, id);
        if (pe.TryGetRow(id, out var peRow))
        {
            PictosCreateKit.SetRowText(pe, peRow, "Name", nameKey, spec.DisplayName);
            PictosCreateKit.SetRowText(pe, peRow, "Description", descKey, spec.Description);
            foreach (var f in peRow.Value)
                if (DataTableEditor.CleanName(f.Name) == "LuminaCost" && f is IntPropertyData c)
                    c.Value = spec.LuminaCost;
            SetBattleBuffs(pe, peRow, new[]
            {
                ($"{PassiveGameDir}/BP_LU_{id}", $"BP_LU_{id}_C"),
            });
        }
        pe.Save(pePath);

        // Reopen for category apply (DataTableEditor.Apply works on saved asset).
        pe = new DataTableEditor(pePath);
        var catEdit = new JObject
        {
            [id] = new JObject
            {
                ["LuminaUnlockStepsCount"] = 4,
                ["Categories"] = new JArray(spec.Tags.Select(t =>
                    "E_PassiveEffectCategory::" + TagEnum(t))),
            }
        };
        pe.Apply(catEdit.ToString());
        pe.Save(pePath);

        // Definition row.
        var defPath = PictosCreateKit.FindAsset(modDir, "DT_PictosDefinitions.uasset")
            ?? throw new FileNotFoundException("DT_PictosDefinitions");
        var def = new DataTableEditor(defPath);
        def.CloneRow(spec.DonorRow, id);
        if (def.TryGetRow(id, out var defRow))
            foreach (var f in defRow.Value)
                if (DataTableEditor.CleanName(f.Name) == "ItemID" && f is NamePropertyData nm)
                    nm.Value = new FName(def.Asset, id);
        def.Apply(new JObject { [id] = DefStatEdit(spread) }.ToString());
        def.Save(defPath);

        // Icon row.
        PreventIconDonorMissing(modDir, spec.DonorIconRow ?? spec.DonorRow);
        PictosCreateKit.ClonePictoIconRows(modDir, new[]
        {
            (spec.DonorIconRow ?? spec.DonorRow, id),
        });

        // String table entries (English source; locale catalogs are generated separately).
        var st = PictosCreateKit.FindAsset(modDir, "ST_PassiveEffects.uasset");
        if (st != null)
            DataTableEditor.AddStringTableEntries(st, new Dictionary<string, string>
            {
                [nameKey] = spec.DisplayName,
                [descKey] = spec.Description,
            });
    }

    /// <summary>Replace an item-row / passive-row text with an ST key reference.</summary>
    public static void RewriteItem(DataTableEditor ed, StructPropertyData row, string id,
        string nameKey, string descKey, string name, string desc, string daStem)
    {
        foreach (var f in row.Value)
        {
            var n = DataTableEditor.CleanName(f.Name);
            if (n == "Item_HardcodedName" && f is NamePropertyData nm)
                nm.Value = new FName(ed.Asset, id);
            else if (n == "Pictos_Data" && f is ObjectPropertyData o)
                o.Value = EnsureObjectImport(ed.Asset, GearGameDir, daStem);
        }
        PictosCreateKit.SetRowText(ed, row, "Item_DisplayName", nameKey, name);
        PictosCreateKit.SetRowText(ed, row, "ItemDescription", descKey, desc);
    }

    public static JObject ItemStatEdit(Spread s)
    {
        var o = new JObject();
        if (s.ItemHp > 0) o[StatHp] = s.ItemHp;
        if (s.ItemDef > 0) o[StatDef] = s.ItemDef;
        if (s.ItemSpd > 0) o[StatSpd] = s.ItemSpd;
        if (s.ItemCrit > 0) o[StatCrit] = s.ItemCrit;
        return new JObject { ["Pictos_ItemStats"] = o };
    }

    public static JObject DefStatEdit(Spread s)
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

    public static void SetBattleBuffs(DataTableEditor ed, StructPropertyData row,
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


    /// <summary>
    /// Repoints the cloned CDO's display name/description at this picto's own
    /// ST keys so proc banners and tooltips no longer show the donor's text.
    /// </summary>
    public static void RetargetCdoDisplay(UAsset asset, string id, string displayName, string description)
    {
        var nameKey = $"PASSIVE_{id}_Name";
        var descKey = $"PASSIVE_{id}_Description";
        foreach (var export in asset.Exports.OfType<NormalExport>())
        {
            if (!export.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal)) continue;
            foreach (var p in export.Data)
            {
                if (p is not TextPropertyData t) continue;
                var field = DataTableEditor.CleanName(t.Name);
                if (field == "Name" && t.HistoryType == TextHistoryType.StringTableEntry)
                    t.Value = new FString(nameKey);
                else if (field == "Description" && t.HistoryType == TextHistoryType.StringTableEntry)
                    t.Value = new FString(descKey);
                else if (field == "Name")
                    SetInline(t, ModLocalization.Inline(nameKey, displayName));
                else if (field == "Description")
                    SetInline(t, ModLocalization.Inline(descKey, description));
            }
        }
    }

    public static void SetCdoText(UAsset asset, string name, string description)
    {
        foreach (var export in asset.Exports.OfType<NormalExport>())
        {
            if (!export.ObjectName.ToString().StartsWith("Default__", StringComparison.Ordinal)) continue;
            foreach (var p in export.Data)
            {
                var n = DataTableEditor.CleanName(p.Name);
                if (n == "Name" && p is TextPropertyData nt) SetInline(nt, name);
                else if (n == "Description" && p is TextPropertyData dt) SetInline(dt, description);
            }
        }
    }

    private static void SetInline(TextPropertyData t, string value)
    {
        t.HistoryType = TextHistoryType.None;
        t.Flags = ETextFlag.CultureInvariant;
        t.Namespace = null;
        t.TableId = null;
        t.Value = new FString(value);
        t.CultureInvariantString = new FString(value);
    }

    private static void PreventIconDonorMissing(string modDir, string donorIconRow)
    {
        // StagePictoIcons is called by CopyCreateTables; if the donor row is
        // missing, ClonePictoIconRows silently skips and the widget shows stale
        // learn pips, so fail loudly here.
        var iconPath = PictosCreateKit.StagePictoIcons(modDir);
        var ed = new DataTableEditor(iconPath);
        if (!ed.HasRow(donorIconRow))
            throw new InvalidDataException("icon donor row missing in DT_PictoIcons: " + donorIconRow);
    }

    public static string TagEnum(string tag) => tag switch
    {
        "FreeAim" => "NewEnumerator2",
        "BaseAttack" => "NewEnumerator3",
        "AP" => "NewEnumerator4",
        "Heal" => "NewEnumerator5",
        "Shield" => "NewEnumerator6",
        "Critical" => "NewEnumerator7",
        "Damage" => "NewEnumerator8",
        "Burn" => "NewEnumerator9",
        "Buff" => "NewEnumerator10",
        "StatusEffects" => "NewEnumerator11",
        "Parry" => "NewEnumerator12",
        "Counter" => "NewEnumerator13",
        "Death" => "NewEnumerator14",
        "Solo" => "NewEnumerator15",
        "Defense" => "NewEnumerator16",
        "Speed" => "NewEnumerator17",
        "Mark" => "NewEnumerator18",
        "Debuff" => "NewEnumerator19",
        "Break" => "NewEnumerator20",
        "Items" => "NewEnumerator21",
        "Gradient" => "NewEnumerator22",
        "Element" => "NewEnumerator23",
        "Revive" => "NewEnumerator24",
        "Lifesteal" => "NewEnumerator25",
        "Luck" => "NewEnumerator26",
        _ => throw new ArgumentException("unknown picto tag: " + tag),
    };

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

    // ── common BP bytecode helpers ───────────────────────────────────────

    public static FunctionExport? FindFunction(UAsset asset, string name) =>
        asset.Exports.OfType<FunctionExport>().FirstOrDefault(f => f.ObjectName.ToString() == name);

    public static FunctionExport? FindUbergraph(UAsset asset) =>
        asset.Exports.OfType<FunctionExport>()
            .FirstOrDefault(f => f.ObjectName.ToString().StartsWith("ExecuteUbergraph_", StringComparison.Ordinal));

    public static void ReplaceNameMap(UAsset asset, string from, string to)
    {
        var names = asset.GetNameMapIndexList();
        for (int i = 0; i < names.Count; i++)
        {
            var s = names[i]?.Value;
            if (string.IsNullOrEmpty(s) || !s.Contains(from, StringComparison.Ordinal)) continue;
            asset.SetNameReference(i, FString.FromString(s.Replace(from, to, StringComparison.Ordinal)));
        }
    }

    public static string ImportName(UAsset asset, FPackageIndex node) =>
        node.IsImport() ? asset.Imports[Math.Abs(node.Index) - 1].ObjectName.ToString() : "";
}
