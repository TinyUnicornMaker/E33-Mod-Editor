using E33ModEditor.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace E33Packer.Tests;

[TestClass]
public sealed class PlaceNameLevelsTests
{
    [TestMethod]
    public void Lumiere_IsSingleLevel99()
    {
        Assert.AreEqual("Lumière (LVL 99)", PlaceNameLevelsKit.Labels["LEVEL_Lumiere"]);
    }

    [TestMethod]
    public void Labels_UseSingleLevels_WithEndlessTowerRangeException()
    {
        var valid = new System.Text.RegularExpressions.Regex(@"^(.+) \(LVL \d+(?:-\d+)?\)$");
        var range = new System.Text.RegularExpressions.Regex(@"LVL \d+\s*[-–]\s*\d+");
        var allowedRangeKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "LEVEL_SideLevel_CleasTower_Entrance",
            "LEVEL_SideLevel_CleasTower",
        };
        foreach (var (key, label) in PlaceNameLevelsKit.Labels)
        {
            var match = valid.Match(label);
            Assert.IsTrue(match.Success, $"{key}: '{label}' is not a level label");
            Assert.IsFalse(label.Contains("LOOT", StringComparison.Ordinal)
                || label.Contains("GAME", StringComparison.Ordinal),
                $"{key}: '{label}' should keep vanilla name instead of a marker");
            if (!allowedRangeKeys.Contains(key))
                Assert.IsFalse(range.IsMatch(label), $"{key}: '{label}' still contains a level range");
        }
        Assert.AreEqual("Endless Tower (LVL 55-99)", PlaceNameLevelsKit.Labels["LEVEL_SideLevel_CleasTower"]);
        Assert.AreEqual("Endless Tower (LVL 55-99)", PlaceNameLevelsKit.Labels["LEVEL_SideLevel_CleasTower_Entrance"]);
    }

    [TestMethod]
    [DoNotParallelize]
    public void Apply_WithMissingDonorTable_WarnsAndDoesNotThrow()
    {
        var previousRoot = EditorPaths.RepoRoot;
        var previousPaks = EditorPaths.PaksDir;
        var previousTools = EditorPaths.ToolsDir;
        var previousMods = EditorPaths.ModsDirOverride;
        var root = Path.Combine(AppContext.BaseDirectory,
            "e33-place-names-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "work", "tables"));
            var modDir = Path.Combine(root, "work", "mod");
            Directory.CreateDirectory(modDir);
            EditorPaths.Configure(root, Path.Combine(root, "paks"),
                Path.Combine(root, "tools"), Path.Combine(root, "mods"));

            var messages = new List<string>();
            var applied = PlaceNameLevelsKit.Apply(modDir, messages.Add);

            Assert.AreEqual(0, applied);
            Assert.IsTrue(messages.Any(m =>
                m.Contains("ST_LevelData.uasset not found", StringComparison.Ordinal)));
            Assert.IsFalse(Directory.EnumerateFiles(modDir, "*", SearchOption.AllDirectories).Any());
        }
        finally
        {
            EditorPaths.Configure(previousRoot, previousPaks, previousTools, previousMods);
            try { Directory.Delete(root, true); } catch { /* best effort */ }
        }
    }

    [TestMethod]
    public void EveryModifiedKey_ExistsInVanillaLevelTable()
    {
        var root = Environment.GetEnvironmentVariable("E33_REPO") ?? FindRepoRoot();
        var path = Path.Combine(root, "work", "tables", "ST_LevelData",
            "Sandfall", "Content", "StringTables", "Gameplay", "ST_LevelData.uasset");
        if (!File.Exists(path))
        {
            path = Path.Combine(root, "work", "st_all", "Sandfall", "Content",
                "StringTables", "Gameplay", "ST_LevelData.uasset");
        }
        if (!File.Exists(path))
        {
            Assert.Inconclusive("ST_LevelData donor table is not present in this checkout.");
            return;
        }
        var table = DataTableEditor.OpenStringTable(path);
        foreach (var key in PlaceNameLevelsKit.Labels.Keys)
            Assert.IsTrue(table.ContainsKey(key), $"vanilla ST_LevelData is missing '{key}'");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "E33ModEditor.slnx"))) return dir.FullName;
            dir = dir.Parent;
        }
        return Directory.GetCurrentDirectory();
    }
}
