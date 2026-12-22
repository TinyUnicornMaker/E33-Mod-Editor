using UAssetAPI.PropertyTypes.Objects;
using UAssetAPI.UnrealTypes;

namespace E33ModEditor.Core.Loot;

/// <summary>
/// Ranked/VD family rows use family-level item identities that the game's
/// lookup chain cannot resolve (row id, Item_HardcodedName and DefinitionID
/// disagree, and the bare family name has no row). The reliable path is a
/// normal, row-id item/definition alias that keeps the display/DA but has none
/// of the family identity. The same alias rows are used by merchant stock and
/// by randomized field loot (chests, enemy/boss drops), and are created after
/// the weapon-stat pass so they inherit randomized definitions.
/// </summary>
public static class WeaponFamilyIdentityKit
{
    private const string AliasSuffix = "_Shop";

    public static bool IsFamilyWeaponId(string id)
    {
        if (!(id.StartsWith("Reach", StringComparison.Ordinal)
              || id.StartsWith("Siren", StringComparison.Ordinal)
              || id.StartsWith("Sireso", StringComparison.Ordinal)
              || id.StartsWith("VD_", StringComparison.Ordinal)))
            return false;
        var underscore = id.LastIndexOf('_');
        return underscore > 2 && id[(underscore + 1)..] is "1" or "2" or "3";
    }

    public static string AliasFor(string id) =>
        IsFamilyWeaponId(id) ? id + AliasSuffix : id;

    /// <summary>True for the alias row ids created by <see cref="EnsureFamilyAliases"/>.
    /// Those rows are the resolvable identities used by both shops and field
    /// loot; spoiler/save/display code maps them back to the canonical tier id.</summary>
    public static bool IsShopAlias(string id) =>
        id.EndsWith(AliasSuffix, StringComparison.Ordinal);

    /// <summary>Strips the internal alias suffix back to the tier-list id.</summary>
    public static string CanonicalId(string id) =>
        IsShopAlias(id) ? id[..^AliasSuffix.Length] : id;

    /// <summary>
    /// Item row id written into chest/enemy/boss loot. Family weapons must use
    /// their complete alias row: the original rank/VD rows carry family-level
    /// identities and bare family names have no row, so the field lookup chain
    /// otherwise fails. Non-family ids keep the legacy ranked-weapon mapping.
    /// </summary>
    public static string FieldLootId(string id)
    {
        if (IsFamilyWeaponId(id)) return AliasFor(id);
        if (IsShopAlias(id)) return id;
        return PictosMagnitudeKit.LootReferenceFor(id);
    }

    public static int EnsureFamilyAliases(string modDir)
    {
        int changed = 0;
        changed += CloneAliases(modDir, "DT_jRPG_Items.uasset", "Item_HardcodedName");
        changed += CloneAliases(modDir, "DT_jRPG_Items_Composite.uasset", "Item_HardcodedName");
        changed += CloneAliases(modDir, "DT_WeaponDefinitions.uasset", "DefinitionID");

        // The merchant/weapon panel expects an icon-table row for weapon
        // aliases. Stage the table if necessary, then clone the family icon rows.
        try
        {
            PictosCreateKit.EnsureExtracted("DT_WeaponIcons");
            var src = FileCopy.FindTablesAsset("DT_WeaponIcons.uasset");
            if (src is not null)
            {
                var rel = src[src.IndexOf("Sandfall", StringComparison.Ordinal)..];
                var dest = Path.Combine(modDir, rel);
                if (!File.Exists(dest)) FileCopy.AssetPair(src, dest);
                changed += CloneAliases(modDir, "DT_WeaponIcons.uasset", null);
            }
        }
        catch
        {
            // Icon rows are optional for the shop item row; never fail the pack
            // over a donor extraction issue.
        }
        return changed;
    }

    private static int CloneAliases(string modDir, string fileName, string? identityField)
    {
        var path = FileCopy.FindUnder(modDir, fileName);
        if (path is null) return 0;
        var ed = new DataTableEditor(path);
        int changed = 0;
        var originals = ed.Table.Table.Data
            .Select(r => DataTableEditor.CleanName(r.Name))
            .Where(IsFamilyWeaponId)
            .ToList();
        foreach (var original in originals)
        {
            var alias = AliasFor(original);
            if (!ed.HasRow(alias))
            {
                ed.CloneRow(original, alias);
                changed++;
            }
            if (!ed.TryGetRow(alias, out var row)) continue;
            if (identityField is not null
                && row.Value.FirstOrDefault(p => DataTableEditor.CleanName(p.Name) == identityField)
                    is NamePropertyData field)
            {
                field.Value = new FName(ed.Asset, alias);
            }
        }
        if (changed > 0) ed.Save(path);
        return changed;
    }
}
