using System.Reflection;
using System.Runtime.ExceptionServices;

namespace E33ModEditor.Core;

/// <summary>
/// Central discovery/aggregation for the 1.5 Update picto batch kits.
/// Each batch is authored in its own <c>Picto15BatchNNKit</c> file and keeps
/// all of its donor/bytecode work local to that file. This registry discovers
/// the batch kits by name so the shared build/smoke/catalog wiring stays tiny
/// and does not need a hand-maintained list.
/// </summary>
public static class Pictos15Registry
{
    public sealed record BatchSummary(string TypeName, int Created, string[] Parked);

    private static IReadOnlyList<Type> BatchTypes()
    {
        return typeof(Pictos15Registry).Assembly.GetTypes()
            .Where(t => t.IsClass && t.IsAbstract && t.IsSealed
                        && t.Namespace == "E33ModEditor.Core"
                        && System.Text.RegularExpressions.Regex.IsMatch(
                            t.Name, @"^Picto15Batch\d{2}Kit$"))
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ToList();
    }

    public static IEnumerable<Pictos15Support.PictoSpec> AllSpecs
    {
        get
        {
            foreach (var type in BatchTypes())
            {
                var value = ReadMember(type, "Specs");
                if (value is IEnumerable<Pictos15Support.PictoSpec> specs)
                {
                    foreach (var spec in specs) yield return spec;
                    continue;
                }
                // Fallback for a batch that only exposes CreatedPictos (no tags).
                if (ReadMember(type, "CreatedPictos") is IEnumerable<(string Id, string DisplayName)> created)
                    foreach (var (id, display) in created)
                        yield return new Pictos15Support.PictoSpec(
                            id, display, "", 1, 1, new[] { "Damage" }, "DoubleBurn");
            }
        }
    }

    public static IEnumerable<(string Id, string DisplayName)> CreatedPictos =>
        AllSpecs.Select(s => (s.Id, s.DisplayName));

    public static IEnumerable<PictoTagCatalog.Rule> TagRules =>
        AllSpecs.Select(s => new PictoTagCatalog.Rule(s.Id,
            s.Tags.Select(CanonicalTag).ToArray()));

    /// <summary>
    /// Batch specs use human tag names ("Mark", "Damage"); the tag catalog
    /// stores the enum identifiers ("NewEnumerator18"). Accept either form.
    /// </summary>
    private static string CanonicalTag(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return tag;
        if (tag.StartsWith("NewEnumerator", StringComparison.Ordinal)) return tag;
        return Pictos15Support.TagEnum(tag);
    }

    public static IReadOnlyList<string> Parked
    {
        get
        {
            var list = new List<string>();
            foreach (var type in BatchTypes())
            {
                if (ReadMember(type, "Parked") is IEnumerable<string> parked)
                    list.AddRange(parked.Where(p => !string.IsNullOrWhiteSpace(p))
                        .Select(p => $"{type.Name}: {p}"));
            }
            return list;
        }
    }

    public static IReadOnlyList<BatchSummary> Summaries()
    {
        var list = new List<BatchSummary>();
        foreach (var type in BatchTypes())
        {
            var specs = (ReadMember(type, "Specs") as IEnumerable<Pictos15Support.PictoSpec>)?.ToList()
                        ?? new List<Pictos15Support.PictoSpec>();
            var parked = (ReadMember(type, "Parked") as IEnumerable<string>)?.ToArray()
                         ?? Array.Empty<string>();
            list.Add(new BatchSummary(type.Name, specs.Count, parked));
        }
        return list;
    }

    /// <summary>
    /// Runs every discovered batch kit in ordinal order. Exceptions propagate
    /// with the real inner stack trace so build failures name the batch.
    /// </summary>
    public static int ApplyAll(string modDir, Action<string>? log = null)
    {
        int total = 0;
        foreach (var type in BatchTypes())
        {
            var apply = type.GetMethod("Apply",
                BindingFlags.Public | BindingFlags.Static, null,
                new[] { typeof(string) }, null);
            if (apply is null)
            {
                log?.Invoke($"[1.5] {type.Name}: no public static int Apply(string) — skipped");
                continue;
            }
            int n;
            try
            {
                n = (int)(apply.Invoke(null, new object[] { modDir }) ?? 0);
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw;
            }
            log?.Invoke($"[1.5 {type.Name}] {n} picto row(s)");
            total += n;
        }
        WriteManifest();
        return total;
    }

    private static void WriteManifest()
    {
        try
        {
            var path = Path.Combine(EditorPaths.RepoRoot, "work", "picto15_specs.json");
            var arr = new Newtonsoft.Json.Linq.JArray();
            foreach (var s in AllSpecs)
            {
                arr.Add(new Newtonsoft.Json.Linq.JObject
                {
                    ["id"] = s.Id,
                    ["name"] = s.DisplayName,
                    ["description"] = s.Description,
                    ["luminaCost"] = s.LuminaCost,
                    ["tier"] = s.Tier,
                    ["tags"] = new Newtonsoft.Json.Linq.JArray(s.Tags),
                });
            }
            File.WriteAllText(path, arr.ToString(Newtonsoft.Json.Formatting.Indented));
            var parked = new Newtonsoft.Json.Linq.JArray();
            foreach (var p in Parked) parked.Add(p);
            File.WriteAllText(Path.Combine(EditorPaths.RepoRoot, "work", "picto15_parked.json"),
                parked.ToString(Newtonsoft.Json.Formatting.Indented));
        }
        catch { /* manifest is diagnostic only */ }
    }

    /// <summary>
    /// Calls each batch's optional Verify(string, Action&lt;bool,string&gt;).
    /// A batch without Verify is fine; a throwing Verify is reported as a
    /// failure rather than aborting the rest of the smoke run.
    /// </summary>
    public static void VerifyAll(string modDir, Action<bool, string> check)
    {
        foreach (var type in BatchTypes())
        {
            var verify = type.GetMethod("Verify",
                BindingFlags.Public | BindingFlags.Static, null,
                new[] { typeof(string), typeof(Action<bool, string>) }, null);
            if (verify is null) continue;
            try
            {
                verify.Invoke(null, new object[] { modDir, check });
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                check(false, $"{type.Name}.Verify threw {ex.InnerException.GetType().Name}: {ex.InnerException.Message}");
            }
            catch (Exception ex)
            {
                check(false, $"{type.Name}.Verify threw {ex.GetType().Name}: {ex.Message}");
            }
        }
    }

    /// <summary>True when at least one batch-created asset is staged in modDir.</summary>
    public static bool IsStaged(string modDir) =>
        AllSpecs.Any(s =>
            PictosCreateKit.FindAsset(modDir, "BP_LU_" + s.Id + ".uasset") is not null);

    private static object? ReadMember(Type type, string name)
    {
        var p = type.GetProperty(name, BindingFlags.Public | BindingFlags.Static);
        if (p is not null) return p.GetValue(null);
        var f = type.GetField(name, BindingFlags.Public | BindingFlags.Static);
        return f?.GetValue(null);
    }
}
