using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace E33ModEditor.Core.Loot;

/// <summary>
/// Resolves the combat level the runtime actually uses for an enemy row
/// (<c>CurrentBattleEncounterLevel</c>): a venue-pinned clone keeps its table
/// Level, a row with a runtime-specific pin wins, then a curated encounter
/// override wins, then the area's <c>DT_LevelData.ScalingMinLevel</c>, and
/// finally the row's own template Level.
///
/// Enemy rows often carry a template <c>DT_jRPG_Enemies.Level</c> (for example
/// <c>MM_Danseuse</c> is 35) that is not the level the fight runs at (Frozen
/// Hearts is 63). Effective-stat and codex calculations must use this resolver
/// rather than the raw table Level.
/// </summary>
public static class EnemyRuntimeLevels
{
    /// <summary>
    /// Runtime combat level per area (<c>DT_LevelData.ScalingMinLevel</c>).
    /// Kept separate from the loot/area-ordering band.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, int> AreaLevels =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["Spring Meadows"] = 3, ["Flying Waters"] = 8, ["Ancient Sanctuary"] = 12,
            ["Gestral Village"] = 15, ["Esquie's Nest"] = 16, ["Stone Wave Cliffs"] = 19,
            ["Forgotten Battlefield"] = 23, ["Monoco's Station"] = 25, ["Old Lumiere"] = 28,
            ["Visages"] = 32, ["Sirene"] = 37, ["Sirene's Dress"] = 60, ["The Monolith"] = 43,
            ["The Reacher"] = 58, ["The Heart of the Canvas"] = 55,
            ["Lumiere - Act 3"] = 48, ["Frozen Hearts"] = 63,
            ["Flying Manor"] = 83, ["Flying Cemetery"] = 55, ["The Fountain"] = 80,
            ["Painting Workshop"] = 90, ["Renoir's Drafts"] = 91, ["Verso's Drafts"] = 86,
            ["Sunless Cliffs"] = 92, ["The Abyss"] = 99, ["Endless Tower"] = 55,
            ["Dark Shores"] = 68, ["Endless Night Sanctuary"] = 73, ["Dark Gestral Arena"] = 75,
            ["The Crows"] = 65, ["Isle of the Eyes"] = 65, ["Crimson Forest"] = 60,
            ["Red Woods"] = 60, ["Sacred River"] = 60, ["Sky Island"] = 60,
            ["The Chosen Path"] = 60, ["Yellow Harvest"] = 21, ["Abbest Cave"] = 30,
            ["The Small Bourgeon"] = 13, ["Stone Quarry"] = 30, ["Esoteric Ruins"] = 28,
            ["Crushing Cavern"] = 27, ["The Carousel"] = 30, ["Coastal Cave"] = 36,
            ["Falling Leaves"] = 41, ["Sinister Cave"] = 38, ["Many Faces"] = 32,
            ["DLC"] = 86, ["World Map"] = 1, ["Camp"] = 1,
        };

    /// <summary>
    /// Rows whose display parenthetical is a sub-area that the shared area map
    /// cannot distinguish (Sirene's Dress vs Sirene; the Paintress intro at the
    /// foot of the Monolith vs the interior climb).
    /// </summary>
    public static readonly IReadOnlyDictionary<string, int> RowLevels =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["SI_Glissando_Alpha"] = 60,
            ["ML_PaintressIntro"] = 40,
        };

    /// <summary>Resolve the runtime combat level for one enemy row.</summary>
    public static int Resolve(string id, JObject row, LootCatalog.EnemyInfo? info = null,
        IReadOnlyDictionary<string, List<int>>? encounterOverridesByEnemy = null)
    {
        var rowLevel = row.Value<int?>("Level") ?? info?.Level ?? 1;
        if (rowLevel <= 0) rowLevel = 1;

        // Venue clones deliberately carry the venue/endgame level in their own
        // Level; their fight level is the row value, not the donor area.
        var isWmv = id.StartsWith(WorldMapVariantKit.VariantPrefix, StringComparison.OrdinalIgnoreCase);
        if (!isWmv && (id.StartsWith(BossVenueKit.VariantPrefix, StringComparison.OrdinalIgnoreCase)
            || id.StartsWith(EndgameVariantKit.VariantPrefix, StringComparison.OrdinalIgnoreCase)))
            return rowLevel;

        if (RowLevels.TryGetValue(id, out var rowPin) && rowPin > 0)
            return rowPin;
        if (LootCatalog.EncounterLevelOverrides.TryGetValue(id, out var forced) && forced > 0)
            return forced;
        if (encounterOverridesByEnemy is not null
            && encounterOverridesByEnemy.TryGetValue(id, out var overs) && overs.Count > 0)
        {
            var max = overs.Max();
            if (max > 0) return max;
        }
        var area = AreaOf(id, row, info?.DisplayName);
        if (AreaLevels.TryGetValue(area, out var areaLevel) && areaLevel > 0)
            return areaLevel;
        return rowLevel;
    }

    /// <summary>Area bucket used by the runtime level map.</summary>
    public static string AreaOf(string id, JObject? row, string? displayName)
    {
        var name = (displayName ?? "").Trim();
        var area = "";
        var match = Regex.Match(name, @"\(([^()]*)\)\s*$");
        if (match.Success)
            area = match.Groups[1].Value.Trim();

        if (area.Length == 0)
        {
            if (id.StartsWith("WM_", StringComparison.Ordinal)
                || id.StartsWith("WMV_", StringComparison.Ordinal))
                area = "World Map";
            else if (id.StartsWith("PETANK_", StringComparison.Ordinal))
                area = "Summons";
            else
            {
                var actor = row?.Value<string>("EnemyActorClassSoft") ?? "";
                var folder = Regex.Match(actor, @"/Enemies/([A-Za-z0-9_]+)/");
                area = folder.Success ? Humanize(folder.Groups[1].Value) : "Unknown";
            }
        }

        return area switch
        {
            "Blue" or "Green" or "Yellow" or "Orange" or "Red" or "Violet" => "World Map",
            "DLC Enemy" or "DLC Merchant" => "DLC",
            "Summon" => "Summons",
            "Sirene's Dress" => "Sirene",
            _ => area,
        };
    }

    /// <summary>Build enemy row -> encounter override list from dumped encounter rows.</summary>
    public static Dictionary<string, List<int>> LoadEncounterOverrides(IEnumerable<JObject> encounterTables)
    {
        var map = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        foreach (var rows in encounterTables)
        {
            foreach (var encounter in rows.Properties())
            {
                if (encounter.Value is not JObject enc) continue;
                if (enc["Enemies"] is not JObject roster) continue;
                var over = enc.Value<int?>("EncounterLevelOverride") ?? 0;
                foreach (var slot in roster.Properties())
                {
                    var enemyId = (slot.Value as JObject)?.Value<string>("RowName") ?? "";
                    if (enemyId.Length == 0) continue;
                    if (!map.TryGetValue(enemyId, out var overs))
                        map[enemyId] = overs = new List<int>();
                    if (!overs.Contains(over)) overs.Add(over);
                }
            }
        }
        return map;
    }

    private static string Humanize(string raw)
    {
        var s = raw.Replace('_', ' ').Trim();
        s = Regex.Replace(s, @"(?<=[a-z])(?=[A-Z])", " ");
        s = Regex.Replace(s, @"\s+", " ");
        return s;
    }
}
