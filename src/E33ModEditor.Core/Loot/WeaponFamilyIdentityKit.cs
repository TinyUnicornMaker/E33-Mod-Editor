using UAssetAPI.PropertyTypes.Objects;
using UAssetAPI.UnrealTypes;

namespace E33ModEditor.Core.Loot;

/// <summary>
/// Ranked/VD family rows use family-level item identities that the merchant UI
/// cannot resolve. The reliable shop path is a normal, row-id item/definition
/// alias that keeps the display/DA but has none of the family identity.
/// Aliases are shop-only: they are created after the weapon-stat pass and are
/// not added to the randomizer tier lists.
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

    /// <summary>True for the shop-only row ids created by <see cref="EnsureFamilyAliases"/>.
    /// They are not real weapons: loot, spoilers and tier pools must ignore them.</summary>
    public static bool IsShopAlias(string id) =>
        id.EndsWith(AliasSuffix, StringComparison.Ordinal);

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
