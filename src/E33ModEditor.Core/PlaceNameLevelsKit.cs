namespace E33ModEditor.Core;

/// <summary>
/// Appends Expedition Infinity's current area level to place names in
/// <c>ST_LevelData</c>, so loading screens and the map show e.g.
/// <c>Spring Meadows (LVL 3)</c> or <c>Lumière (LVL 99)</c>.
/// One level per place, matching the current edited area levels (including
/// the T4/T5 remaps such as Lumiere 99, Frozen Hearts 79 and Crimson Forest
/// 60). Endless Tower is the single range exception (55-99); places without a
/// combat level keep their vanilla names. No gameplay assets are changed.
/// </summary>
public static class PlaceNameLevelsKit
{
    public const string Table = "ST_LevelData";

    /// <summary>ST_LevelData key -> displayed place name with its single area level.</summary>
    public static readonly IReadOnlyDictionary<string, string> Labels =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["LEVEL_Lumiere"] = "Lumière (LVL 99)",
            ["LEVEL_SpringMeadows"] = "Spring Meadows (LVL 3)",
            ["LEVEL_GoblusLair"] = "Flying Waters (LVL 8)",
            ["LEVEL_AncientSanctuary"] = "Ancient Sanctuary (LVL 12)",
            ["LEVEL_GestralVillage"] = "Gestral Village (LVL 15)",
            ["LEVEL_EsquiesNest"] = "Esquie's Nest (LVL 16)",
            ["LEVEL_SeaCliff"] = "Stone Wave Cliffs (LVL 24)",
            ["LEVEL_ForgottenBattlefield"] = "Forgotten Battlefield (LVL 23)",
            ["LEVEL_MonocoStation"] = "Monoco's Station (LVL 25)",
            ["LEVEL_OldLumiere"] = "Old Lumière (LVL 28)",
            ["LEVEL_Visages"] = "Visages (LVL 32)",
            ["LEVEL_Sirene"] = "Sirène (LVL 41)",
            ["LEVEL_TheBarrier"] = "The Barrier (LVL 41)",
            ["LEVEL_MonolithExterior"] = "The Monolith (LVL 40)",
            ["LEVEL_MonolithInterior"] = "Inside The Monolith (LVL 43)",
            ["LEVEL_MonolithPeak"] = "Monolith Peak (LVL 43)",
            ["LEVEL_Reacher"] = "The Reacher (LVL 60)",
            ["LEVEL_YellowForest"] = "Yellow Harvest (LVL 21)",
            ["LEVEL_OrangeForest"] = "Falling Leaves (LVL 41)",
            ["LEVEL_RedForest"] = "Crimson Forest (LVL 60)",
            ["LEVEL_FrozenHearts"] = "Frozen Hearts (LVL 79)",
            ["LEVEL_AxonPath"] = "Renoir's Drafts (LVL 93)",
            ["LEVEL_DarkShores"] = "Dark Shores (LVL 68)",
            ["LEVEL_TwilightSanctuary"] = "Endless Night Sanctuary (LVL 73)",
            ["LEVEL_CleasFlyingHouse"] = "Flying Manor (LVL 83)",
            ["LEVEL_SideLevel_CleasTower_Entrance"] = "Endless Tower (LVL 55-99)",
            ["LEVEL_SideLevel_CleasTower"] = "Endless Tower (LVL 55-99)",
            ["LEVEL_SideLevel_CleasWorkshop"] = "Painting Workshop (LVL 90)",
            ["LEVEL_SmalLevel_SpringMeadows"] = "The Fountain (LVL 80)",
            ["LEVEL_SmallLevel_WhiteSands"] = "White Sands (LVL 55)",
            ["LEVEL_SmallLevel_CaveAbbest"] = "Abbest Cave (LVL 30)",
            ["LEVEL_SmallLevel_RedWoods"] = "Red Woods (LVL 60)",
            ["LEVEL_SmallLevel_GoblusLair_02"] = "The Small Bourgeon (LVL 13)",
            ["LEVEL_SmallLevel_StoneWaveCliffsCave"] = "Stone Wave Cliffs Cave (LVL 22)",
            ["LEVEL_SmallLevel_ChosenPath"] = "The Chosen Path (LVL 60)",
            ["LEVEL_SmallLevel_FloatingIsland"] = "Sky Island (LVL 60)",
            ["LEVEL_SmallLevel_StoneQuarry"] = "Stone Quarry (LVL 30)",
            ["LEVEL_SmallLevel_Sirene"] = "Sirène's Dress (LVL 60)",
            ["LEVEL_SmallLevel_Visages"] = "Isle of the Eyes (LVL 65)",
            ["LEVEL_SmallLevel_Reacher"] = "The Crows (LVL 65)",
            ["LEVEL_SmallLevel_GestralHiddenArena"] = "Hidden Gestral Arena (LVL 16)",
            ["LEVEL_SmallLevel_FlyingCasinoEntrance"] = "Flying Casino (LVL 10)",
            ["LEVEL_SmallLevel_SimonArea"] = "The Abyss (LVL 99)",
            ["LEVEL_SmallLevel_Cemetery"] = "Floating Cemetery (LVL 79)",
            ["LEVEL_SmallLevel_CoastalCave"] = "Coastal Cave (LVL 36)",
            ["LEVEL_SmallLevel_ChromaZoneEntry"] = "Sunless Cliffs (LVL 92)",
            ["LEVEL_SmallLevel_CavernCrusher"] = "Crushing Cavern (LVL 27)",
            ["LEVEL_SmallLevel_DoorMaze"] = "Esoteric Ruins (LVL 28)",
            ["LEVEL_SmallLevel_DarkGestralArena"] = "Dark Gestral Arena (LVL 75)",
            ["LEVEL_SmallLevel_SacredRiver"] = "Sacred River (LVL 60)",
            ["LEVEL_SmallLevel_SinisterCave"] = "Sinister Cave (LVL 41)",
            ["LEVEL_SmallLevel_TheCanvas"] = "The Canvas (LVL 55)",
            ["LEVEL_SmallLevel_TheCarrousel"] = "The Carousel (LVL 30)",
            ["LEVEL_SideLevel_VersosDraft"] = "Verso's Drafts (LVL 86)",
            ["LEVEL_SmallLevel_EsquieRealCousin"] = "Root of All Evil (LVL 99)",
        };

    /// <summary>Stages <c>ST_LevelData</c> into the mod tree with the area-level labels.</summary>
    public static int Apply(string modDir)
    {
        var src = FileCopy.FindTablesAsset(Table + ".uasset")
            ?? throw new FileNotFoundException(Table + ".uasset not found (donor extract missing?)");

        var idx = src.IndexOf("Sandfall", StringComparison.Ordinal);
        var dest = idx >= 0
            ? Path.Combine(modDir, src[idx..])
            : Path.Combine(modDir, Path.GetFileName(src));
        FileCopy.AssetPair(src, dest);

        var existing = DataTableEditor.OpenStringTable(dest);
        var updates = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in Labels)
        {
            if (!existing.ContainsKey(key))
                throw new InvalidDataException($"{Table} is missing place-name key '{key}'");
            if (existing[key] != value) updates[key] = value;
        }
        if (updates.Count == 0) return 0;

        DataTableEditor.AddStringTableEntries(dest, updates);
        Console.WriteLine($"[place-names] wrote {updates.Count} area level label(s)");
        return updates.Count;
    }
}
