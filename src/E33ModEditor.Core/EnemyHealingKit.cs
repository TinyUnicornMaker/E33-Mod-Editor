using System.Buffers.Binary;
using UAssetAPI.PropertyTypes.Objects;

namespace E33ModEditor.Core;

/// <summary>
/// The pack's boss HP curve raises boss pools by tens of times, but several
/// enemy heals restore a percentage of the caster's <em>max</em> HP. A 5–20%
/// heal therefore becomes a huge absolute restore and can outpace damage.
///
/// This kit divides the heal rates in the named boss fights by five:
///
///   MF_MaskKeeper_JoyMaskSkill         10% → 2%   (Mask Keeper, Joy mask)
///   MF_Axon_Visages_HealMaskHeal        5% → 1%   (Visages heart, heal mask)
///   BP_EnemyBattle_Moissonneuse_MaskJoy 20% → 4%  (Jovial Moissonneuse)
///
/// The first two are <c>DT_Balancing_EnemySkills</c> rows. The Jovial
/// Moissonneuse heal is a literal double (GetMaxHP × 0.2) serialized in the
/// enemy BP's .uexp; it is replaced byte-for-byte, so no expression size or
/// flow offset changes. Called only while the randomizer is rolling monster
/// stats (the boss HP curve).
/// </summary>
public static class EnemyHealingKit
{
    public const string SkillTable = "DT_Balancing_EnemySkills";
    public const string MoissonneuseMaskJoyBp = "BP_EnemyBattle_Moissonneuse_MaskJoy";

    public const double HealDivisor = 5.0;

    /// <summary>Vanilla heal rates in DT_Balancing_EnemySkills.</summary>
    private static readonly Dictionary<string, double> TableHeals = new(StringComparer.Ordinal)
    {
        ["MF_MaskKeeper_JoyMaskSkill"] = 0.10,
        ["MF_Axon_Visages_HealMaskHeal"] = 0.05,
    };

    private const double MoissonneuseMaskJoyHeal = 0.20;

    public static int Apply(string modDir, Action<string>? log = null)
    {
        int n = PatchSkillTable(modDir, log);
        n += PatchMoissonneuseMaskJoy(modDir, log);
        return n;
    }

    private static int PatchSkillTable(string modDir, Action<string>? log)
    {
        var path = CopyIntoMod(modDir, SkillTable);
        var ed = new DataTableEditor(path);
        int changed = 0;

        foreach (var row in ed.Table.Table.Data)
        {
            var id = DataTableEditor.CleanName(row.Name);
            if (!TableHeals.TryGetValue(id, out var original)) continue;
            if (Named(row.Value, "FloatValue") is not DoublePropertyData value) continue;

            var target = original / HealDivisor;
            if (Math.Abs(value.Value - target) < 1e-6) continue;
            if (Math.Abs(value.Value - original) > 1e-6)
            {
                log?.Invoke($"[enemy-heal] {id} = {value.Value:0.###}, expected {original:0.###}; left unchanged");
                continue;
            }

            value.Value = target;
            changed++;
            log?.Invoke($"[enemy-heal] {id}: {original:0.###} → {target:0.###}");
        }

        if (changed > 0) Save(ed, path);
        return changed;
    }

    private static int PatchMoissonneuseMaskJoy(string modDir, Action<string>? log)
    {
        var path = CopyIntoMod(modDir, MoissonneuseMaskJoyBp);
        var uexp = Path.ChangeExtension(path, ".uexp");
        if (!File.Exists(uexp))
            throw new FileNotFoundException(MoissonneuseMaskJoyBp + ".uexp missing");

        var bytes = File.ReadAllBytes(uexp);
        var original = DoubleBytes(MoissonneuseMaskJoyHeal);
        var target = DoubleBytes(MoissonneuseMaskJoyHeal / HealDivisor);
        var hits = FindAll(bytes, original);

        if (hits.Count == 0)
        {
            if (FindAll(bytes, target).Count > 0) return 0; // already patched
            throw new InvalidDataException(
                $"{MoissonneuseMaskJoyBp}: GetMaxHP × {MoissonneuseMaskJoyHeal:0.###} heal not found");
        }
        if (hits.Count > 1)
            throw new InvalidDataException(
                $"{MoissonneuseMaskJoyBp}: {hits.Count} × {MoissonneuseMaskJoyHeal:0.###} literals, refusing to guess");

        target.CopyTo(bytes, hits[0]);
        File.WriteAllBytes(uexp, bytes);
        log?.Invoke($"[enemy-heal] {MoissonneuseMaskJoyBp}: " +
                    $"{MoissonneuseMaskJoyHeal:0.###} → {MoissonneuseMaskJoyHeal / HealDivisor:0.###} of max HP");
        return 1;
    }

    // ─────────────────────────── verification ───────────────────────────

    public static void Verify(string modDir)
    {
        var tablePath = FileCopy.FindUnder(modDir, SkillTable + ".uasset")
            ?? throw new FileNotFoundException("staged " + SkillTable + " missing");
        var ed = new DataTableEditor(tablePath);
        foreach (var row in ed.Table.Table.Data)
        {
            var id = DataTableEditor.CleanName(row.Name);
            if (!TableHeals.TryGetValue(id, out var original)) continue;
            if (Named(row.Value, "FloatValue") is not DoublePropertyData value)
                throw new InvalidDataException($"{SkillTable}.{id}: FloatValue missing");
            var target = original / HealDivisor;
            if (Math.Abs(value.Value - target) > 1e-6)
                throw new InvalidDataException(
                    $"{SkillTable}.{id} = {value.Value:0.####}, want {target:0.####}");
        }

        var bpPath = FileCopy.FindUnder(modDir, MoissonneuseMaskJoyBp + ".uasset")
            ?? throw new FileNotFoundException("staged " + MoissonneuseMaskJoyBp + " missing");
        var uexp = Path.ChangeExtension(bpPath, ".uexp");
        if (!File.Exists(uexp))
            throw new FileNotFoundException(MoissonneuseMaskJoyBp + ".uexp missing");
        var bytes = File.ReadAllBytes(uexp);
        if (FindAll(bytes, DoubleBytes(MoissonneuseMaskJoyHeal)).Count > 0)
            throw new InvalidDataException(
                $"{MoissonneuseMaskJoyBp}: heal is still {MoissonneuseMaskJoyHeal:0.###}");
        if (FindAll(bytes, DoubleBytes(MoissonneuseMaskJoyHeal / HealDivisor)).Count == 0)
            throw new InvalidDataException(
                $"{MoissonneuseMaskJoyBp}: reduced heal {MoissonneuseMaskJoyHeal / HealDivisor:0.###} not found");
    }

    // ─────────────────────────── helpers ───────────────────────────

    private static PropertyData? Named(List<PropertyData> list, string name) =>
        list.FirstOrDefault(p => DataTableEditor.CleanName(p.Name) == name);

    private static byte[] DoubleBytes(double value)
    {
        var bytes = new byte[8];
        BinaryPrimitives.WriteDoubleLittleEndian(bytes, value);
        return bytes;
    }

    private static List<int> FindAll(byte[] haystack, byte[] needle)
    {
        var hits = new List<int>();
        for (int i = 0; i + needle.Length <= haystack.Length; i++)
            if (haystack.AsSpan(i, needle.Length).SequenceEqual(needle))
                hits.Add(i);
        return hits;
    }

    private static void Save(DataTableEditor ed, string path)
    {
        try { ed.Save(path); }
        catch (FormatException ex) { throw new FormatException(Path.GetFileName(path) + ": " + ex.Message, ex); }
    }

    /// <summary>Reuses an already-staged copy, then the donor cache, then extracts
    /// fresh with the game's ~mods suspended.</summary>
    private static string CopyIntoMod(string modDir, string asset)
    {
        var existing = FileCopy.FindUnder(modDir, asset + ".uasset");
        if (existing is not null) return existing;

        var src = FileCopy.FindTablesAsset(asset + ".uasset");
        if (src is null)
        {
            var dir = Path.Combine(EditorPaths.RepoRoot, "work", "tables", asset);
            Directory.CreateDirectory(dir);
            using (Packer.DonorExtract.SuspendMods())
                new Retoc().ToLegacy(dir, asset);
            src = FileCopy.FindUnder(dir, asset + ".uasset")
                ?? throw new FileNotFoundException(asset + ".uasset not found after extraction");
        }

        var idx = src.IndexOf("Sandfall" + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        if (idx < 0) idx = src.IndexOf("Sandfall/", StringComparison.Ordinal);
        if (idx < 0) throw new InvalidDataException(asset + " is not under Sandfall/");

        var dest = Path.Combine(modDir, src[idx..]);
        FileCopy.AssetPair(src, dest);
        return dest;
    }
}
