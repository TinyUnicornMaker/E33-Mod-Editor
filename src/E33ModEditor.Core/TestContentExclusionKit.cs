namespace E33ModEditor.Core;

/// <summary>
/// Test-only content that must never enter a mainline seed. The custom rows
/// remain in the working tables so the weapon pipeline can be tested locally,
/// but they are stripped from the staged mod before the randomizer/pack runs.
/// </summary>
public static class TestContentExclusionKit
{
    // Add test weapon ids here only when they must stay out of mainline seeds.
    private static readonly string[] ExcludedIds = { "Francium" };

    public static int Apply(string modDir)
    {
        if (ExcludedIds.Length == 0 || !Directory.Exists(modDir)) return 0;
        int changed = 0;
        foreach (var table in new[]
                 {
                     "DT_jRPG_Items", "DT_jRPG_Items_Composite",
                     "DT_WeaponDefinitions", "DT_WeaponIcons",
                 })
        {
            var path = FileCopy.FindUnder(modDir, table + ".uasset");
            if (path is null) continue;
            var ed = new DataTableEditor(path);
            var removed = ed.Table.Table.Data.RemoveAll(r =>
                ExcludedIds.Contains(DataTableEditor.CleanName(r.Name), StringComparer.Ordinal));
            if (removed == 0) continue;
            ed.Save(path);
            changed += removed;
        }

        // Test weapon assets are sometimes staged beside the tables. Never
        // delete them from work/tables or the custom-weapon workspace.
        foreach (var file in Directory.EnumerateFiles(modDir, "*Francium*", SearchOption.AllDirectories)
                     .Where(f => f.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase)
                                 || f.EndsWith(".uexp", StringComparison.OrdinalIgnoreCase)
                                 || f.EndsWith(".ubulk", StringComparison.OrdinalIgnoreCase))
                     .ToList())
        {
            File.Delete(file);
            changed++;
        }
        return changed;
    }
}
