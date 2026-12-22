using E33ModEditor.Core;
using E33ModEditor.Core.Localization;
using E33ModEditor.Core.Packer;
using E33Packer.App;

var repo = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
var paks = Environment.GetEnvironmentVariable("E33_PAKS")
    ?? Path.Combine(repo, "work", "paks-placeholder");
var output = Path.GetFullPath(args.Length > 1 ? args[1] : Path.Combine(repo, "dist", $"Expedition Infinity {GeneratorInfo.AppVersion}"));
var language = args.Length > 2 ? args[2] : "en";
var onlyMode = args.Length > 3 ? args[3] : "";
var forcedSeed = args.Length > 4 && int.TryParse(args[4], out var fs) ? fs : (int?)null;
// Optional sixth argument: "tworow" (default) or "cshape".
var formation = args.Length > 5 ? args[5] : "tworow";
var seedRoot = output;
var langRoot = Path.Combine(output, "Languages");
Directory.CreateDirectory(seedRoot);
EditorPaths.Configure(repo, paks, Path.Combine(repo, "tools"), Path.Combine(repo, "work", "mods-release-install"));
DataTableEditor.ResetMappings();
ModLocalization.SetLanguage("en");

int NewSeed(HashSet<int> used)
{
    while (true)
    {
        var s = Random.Shared.Next(0, 99_999_999 + 1);
        if (used.Add(s)) return s;
    }
}

var used = new HashSet<int>();
var modes = new (string Name, string Label, string Preset)[]
{
    ("easy", "Easy", GeneratorPresets.Easy),
    ("normal", "Normal", GeneratorPresets.Expedition),
    ("hard", "Hard", GeneratorPresets.Brutal),
};
// Keep the curated seed numbers; the pack revision changes, the loot/stat
// rolls do not.
var curatedSeeds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
{
    ["easy"] = 61281975,
    ["normal"] = 87694963,
    ["hard"] = 23035873,
};

var lines = new List<string>();
lines.Add($"Expedition Infinity {GeneratorInfo.AppVersion} — release build");
lines.Add($"Built: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC");
lines.Add($"Pack revision: {GeneratorInfo.PackRevision}");
lines.Add("Proc cards: LimitBattleProcCards=on, PictoPopupCap=0 (all seeds)");
lines.Add("Close camera: off (all seeds)");
lines.Add("Damage caps: editable; Free Aim repeat penalty on; target glow off");
lines.Add($"Party formation: {(string.Equals(formation, "cshape", StringComparison.OrdinalIgnoreCase) ? "C-shape" : "Two-row")}");
lines.Add("Language packs: shared under Languages/<culture>/, installed alongside any seed");
lines.Add("");

foreach (var (name, label, preset) in modes)
{
    var seed = forcedSeed
        ?? (curatedSeeds.TryGetValue(name, out var curated) ? curated : NewSeed(used));
    var profile = GeneratorPresets.Create(preset, seed);
    profile.PartyFormation = string.Equals(formation, "cshape", StringComparison.OrdinalIgnoreCase)
        ? "CShape" : "TwoRow";
    profile.QoL.PictoPopupCap = 0;
    profile.QoL.LimitBattleProcCards = true;
    if (!string.IsNullOrEmpty(onlyMode) && !string.Equals(onlyMode, name, StringComparison.OrdinalIgnoreCase))
        continue;
    // Keep the repo's tuned offsets, but select the formation this profile
    // asks for (the presets default to two-row).
    var partyFive = profile.CreatePartyFiveSettings(PartyFiveKit.Settings.Load());
    var options = new FullPackKit.Options
    {
        Seed = seed,
        Tweaks = profile.Balance.ToTweaks(profile.QoL),
        Randomizer = profile.Randomizer,
        SkillOverhaul = profile.QoL.ToSkillOverhaul(),
        WeaponBulkUpgrade = profile.QoL.ToWeaponBulkUpgrade(),
        WeaponDropLevel = profile.Balance.ToWeaponDropLevel(),
        PartyFive = partyFive,
        FirstPerson = new FirstPersonCameraKit.Settings { Enabled = false },
        Language = language,
        LanguagePackRoot = langRoot,
        PackRevisionOverride = GeneratorInfo.PackRevision,
        SeedLibraryRoot = seedRoot,
        SeedFolderName = $"[{label}] {seed}",
        InstallToMods = false,
        VerifyPack = true,
        IncludeSpoiler = true,
        ForceRandomizerOn = false,
        TargetGlow = profile.QoL.TargetGlow,
        Log = m => Console.WriteLine($"[{name}] {m}"),
    };
    Console.WriteLine($"=== {name}: preset={preset} seed={seed} ===");
    var result = FullPackKit.RebuildAndPack(options);
    lines.Add($"[{label}] {seed}: preset={preset} pack={result.PackName}");
    lines.Add($"  dir: {result.PackDirectory}");
    lines.Add($"  formation: {profile.PartyFormation}");
    lines.Add($"  languagePack: {(string.IsNullOrEmpty(result.LanguagePack) ? "(English)" : result.LanguagePack)}");
    lines.Add($"  edits: {result.Edits}");
    lines.Add("");
}

lines.Add("Shared language packs:");
foreach (var f in Directory.EnumerateFiles(langRoot, "*.pak", SearchOption.AllDirectories).OrderBy(x => x))
    lines.Add("  " + Path.GetRelativePath(output, f));

File.WriteAllText(Path.Combine(output, "BUILD.txt"), string.Join("\n", lines) + "\n");
Console.WriteLine("Wrote " + Path.Combine(output, "BUILD.txt"));
