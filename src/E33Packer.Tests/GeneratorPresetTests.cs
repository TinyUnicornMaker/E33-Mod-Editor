using System.Text.Json;
using E33ModEditor.Core;
using E33ModEditor.Core.Loot;
using E33ModEditor.Core.Packer;
using E33Packer.App;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace E33Packer.Tests;

[TestClass]
public sealed class GeneratorPresetTests
{
    [TestMethod]
    public void DefaultProfile_UsesStrictLightStains()
    {
        var fresh = new GeneratorProfile();
        var preset = GeneratorPresets.Create(GeneratorPresets.Expedition, 123456);

        Assert.IsFalse(fresh.QoL.LightStainWildcard);
        Assert.IsFalse(preset.QoL.LightStainWildcard);
    }

    [TestMethod]
    public void ExpeditionPreset_MatchesCanonicalCoreValues()
    {
        var profile = GeneratorPresets.Create(GeneratorPresets.Expedition, 123456);
        var tweaks = profile.Balance.ToTweaks(profile.QoL);

        Assert.AreEqual(333, profile.Balance.LevelCap);
        Assert.AreEqual(333, profile.Balance.AttributeCap);
        Assert.AreEqual(333, tweaks.LevelCap);
        Assert.AreEqual(333, tweaks.AttributeCap);
        Assert.AreEqual(21, tweaks.MaxAP);
        Assert.AreEqual(3, tweaks.MaxConsecutiveTurns);
        Assert.AreEqual(30f, tweaks.MaxForetell);
        Assert.AreEqual(5, tweaks.MaxShields);
        Assert.AreEqual(10, tweaks.MaxGradientCharges);
        Assert.AreEqual(0.25f, tweaks.CritDamageIncrease);
        Assert.IsTrue(tweaks.CritRateDamageScaling);
        // Burn: 0.0975 is the k=3.0 calibration for "100 stacks ≈ 3 basic
        // attacks per tick" at the burn graph's Atk 400 / Def 300 reference.
        Assert.AreEqual(0.0975, tweaks.BurnMultiplier, 1e-9);
        Assert.AreEqual(0.01, tweaks.BurnPlayerScale, 1e-9);
        Assert.AreEqual(3, tweaks.BurnDuration);
        Assert.AreEqual(3.0, tweaks.BurnTailOff, 1e-9);
        Assert.IsFalse(tweaks.Permadeath);
        Assert.IsTrue(tweaks.InstantPictoMastery);
        Assert.IsTrue(tweaks.LimitPictoPopups);
        Assert.AreEqual(0, tweaks.PictoPopupCap);
        Assert.AreEqual("instant", profile.QoL.PictoMastery);
        Assert.IsTrue(profile.Balance.BuffRegularEnemies);
        Assert.IsFalse(profile.Randomizer.BattleGroups);
        Assert.IsTrue(profile.Randomizer.RandomBattles);
        Assert.AreEqual(7, profile.Randomizer.MaxEnemiesPerBattle);
        Assert.AreEqual(BattleGroupKit.ExtraVariantCount, profile.Randomizer.BattleVariants);
    }

    [TestMethod]
    public void AllPresets_Enable15DefaultEncountersAndBossCurves()
    {
        Assert.AreEqual(4, GeneratorProfile.CurrentFormat);
        foreach (var name in GeneratorPresets.Names)
        {
            var profile = GeneratorPresets.Create(name, 123);
            Assert.AreEqual(GeneratorProfile.CurrentFormat, profile.Format, name);
            Assert.IsFalse(profile.Randomizer.BattleGroups, name);
            Assert.IsTrue(profile.Randomizer.RandomBattles, name);
            Assert.AreEqual(7, profile.Randomizer.MaxEnemiesPerBattle, name);
            Assert.AreEqual(BattleGroupKit.ExtraVariantCount, profile.Randomizer.BattleVariants, name);
            Assert.AreEqual(1.0, profile.Randomizer.BossAttackCurveRate, 1e-9, name);
            Assert.AreEqual(1.0, profile.Randomizer.BossSpeedCurveRate, 1e-9, name);
            Assert.AreEqual(1.0, profile.Randomizer.BossDefenseCurveRate, 1e-9, name);
        }
    }

    [TestMethod]
    public void LegacyNamedProfile_RebuildsTo15Defaults()
    {
        var old = GeneratorPresets.Create(GeneratorPresets.Expedition, 123456);
        old.Format = 3;
        old.Randomizer.RandomBattles = false;
        old.Randomizer.MaxEnemiesPerBattle = 5;
        old.Randomizer.BattleVariants = 3;
        old.QoL.PictoPopupCap = 0;
        old.QoL.LimitBattleProcCards = true;

        var normalized = MainWindow.NormalizeProfile(old);
        Assert.AreEqual(GeneratorProfile.CurrentFormat, normalized.Format);
        Assert.IsTrue(normalized.Randomizer.RandomBattles);
        Assert.AreEqual(7, normalized.Randomizer.MaxEnemiesPerBattle);
        Assert.AreEqual(BattleGroupKit.ExtraVariantCount, normalized.Randomizer.BattleVariants);
        Assert.AreEqual(0, normalized.QoL.PictoPopupCap);
        Assert.IsTrue(normalized.QoL.LimitBattleProcCards);
    }

    [TestMethod]
    public void LegacyCustomProfile_MigratesEncounterDefaultsAndKeepsChoices()
    {
        var old = GeneratorPresets.Create(GeneratorPresets.Custom, 99);
        old.Format = 3;
        old.Randomizer.RandomBattles = false;
        old.Randomizer.MaxEnemiesPerBattle = 5;
        old.Randomizer.BattleVariants = 3;
        old.Balance.LevelCap = 250;
        old.Balance.LimitEquippedLuminas = false;

        var normalized = MainWindow.NormalizeProfile(old);
        Assert.AreEqual(GeneratorProfile.CurrentFormat, normalized.Format);
        Assert.AreEqual(GeneratorPresets.Custom, normalized.Name);
        Assert.IsTrue(normalized.Randomizer.RandomBattles);
        Assert.AreEqual(7, normalized.Randomizer.MaxEnemiesPerBattle);
        Assert.AreEqual(BattleGroupKit.ExtraVariantCount, normalized.Randomizer.BattleVariants);
        Assert.AreEqual(250, normalized.Balance.LevelCap);
        Assert.IsFalse(normalized.Balance.LimitEquippedLuminas);
    }

    [TestMethod]
    public void FamilyWeaponFieldLootIds_UseAliasRows()
    {
        Assert.AreEqual("Reacherim_1_Shop", WeaponFamilyIdentityKit.FieldLootId("Reacherim_1"));
        Assert.AreEqual("Sirenaro_2_Shop", WeaponFamilyIdentityKit.FieldLootId("Sirenaro_2"));
        Assert.AreEqual("VD_Maelle_1_Shop", WeaponFamilyIdentityKit.FieldLootId("VD_Maelle_1"));
        Assert.AreEqual("Sakaram", WeaponFamilyIdentityKit.FieldLootId("Sakaram"));
        Assert.AreEqual("Reacherim_1", WeaponFamilyIdentityKit.CanonicalId("Reacherim_1_Shop"));
        Assert.AreEqual("Sakaram", WeaponFamilyIdentityKit.CanonicalId("Sakaram"));
    }

    [TestMethod]
    public void CoverageFixedGear_IsPreSeededAndRosterGatedAtJoinTier()
    {
        var placement = new RandomizerKit.LootPlacement();
        foreach (var id in new[]
                 {
                     "Noahram", "Lunerim", "Maellum", "Scieleson", "Verleso", "Monocaro",
                     "Deminerim", "AutoShell", "Recovery", "HealingParry", "ProtectingHeal", "LongerShell",
                 })
            Assert.IsTrue(placement.IsPreSeeded(id), $"{id} is a fixed starter/quest reward");

        var catalog = new LootCatalog();
        foreach (var id in new[] { "Grandaro", "Chromaro", "Boucharo", "Baguettaro", "Moissoso" })
        {
            Assert.IsFalse(RandomizerKit.WeaponAllowedAtTier(catalog, "Weapon", id, 2),
                $"{id} is a Monoco/Verso T2 weapon and cannot appear before T3");
            Assert.IsTrue(RandomizerKit.WeaponAllowedAtTier(catalog, "Weapon", id, 3),
                $"{id} becomes eligible at T3 so coverage can place it there");
        }
    }

    [TestMethod]
    public void XpCurve_MatchesApprovedPost99Ramp()
    {
        Assert.AreEqual(33_333_333, GameplayTweaksKit.XpNeededForLevel(99));
        Assert.AreEqual(33_521_708, GameplayTweaksKit.XpNeededForLevel(100));
        Assert.AreEqual(44_432_020, GameplayTweaksKit.XpNeededForLevel(150));
        Assert.AreEqual(66_666_666, GameplayTweaksKit.XpNeededForLevel(222));
        Assert.AreEqual(100_051_936, GameplayTweaksKit.XpNeededForLevel(250));
        Assert.AreEqual(206_574_567, GameplayTweaksKit.XpNeededForLevel(300));
        Assert.AreEqual(333_333_333, GameplayTweaksKit.XpNeededForLevel(333));
        Assert.AreEqual(333_333_333, GameplayTweaksKit.XpNeededForLevel(1000));
        Assert.AreEqual(3, GameplayTweaksKit.XpNeededForLevel(333) % 10,
            "Level 333 XP requirement must end in 3.");
    }

    [TestMethod]
    public void DefaultGameplayTweaks_MatchExpeditionBurnPreset()
    {
        var defaults = new GameplayTweaksKit.Settings();
        var preset = GeneratorPresets.Create(GeneratorPresets.Expedition, 123456)
            .Balance.ToTweaks(new QoLOptions());

        Assert.AreEqual(preset.BurnMultiplier, defaults.BurnMultiplier, 1e-9);
        Assert.AreEqual(preset.BurnPlayerScale, defaults.BurnPlayerScale, 1e-9);
        Assert.AreEqual(preset.BurnDuration, defaults.BurnDuration);
        Assert.AreEqual(preset.BurnTailOff, defaults.BurnTailOff, 1e-9);
        Assert.AreEqual(preset.CritDamageIncrease, defaults.CritDamageIncrease);
        Assert.IsTrue(defaults.CritRateDamageScaling);
        Assert.AreEqual(0.005, CritDamageKit.CritRateScalingStep);
    }

    [TestMethod]
    public void DamageCaps_AreCoreAndAlwaysOn()
    {
        foreach (var name in GeneratorPresets.Names)
        {
            var profile = GeneratorPresets.Create(name, 123);
            Assert.IsTrue(profile.Balance.ToTweaks(profile.QoL).DamageCaps,
                $"{name} must enable the core source damage caps.");
        }
    }

    [TestMethod]
    public void DamageCaps_AreEditableAndFreeAimDefaultsOn()
    {
        var profile = GeneratorPresets.Create(GeneratorPresets.Expedition, 123);
        Assert.IsTrue(profile.Balance.FreeAimPenalty);
        Assert.IsFalse(profile.QoL.TargetGlow);

        profile.Balance.DamageCaps.Normal[DamageCapKit.FreeAim] = 0;
        profile.Balance.DamageCaps.Ultima[DamageCapKit.SkillCast] = 12345;
        var tweaks = profile.Balance.ToTweaks(profile.QoL);
        Assert.AreEqual(0, tweaks.DamageCapsConfig.Normal[DamageCapKit.FreeAim]);
        Assert.AreEqual(12345, tweaks.DamageCapsConfig.Ultima[DamageCapKit.SkillCast]);
        Assert.AreEqual(0, DamageCapKit.LockedCap(DamageCapKit.FreeAim, tweaks.DamageCapsConfig));
        Assert.AreEqual(12345, DamageCapKit.UnlockedCap(DamageCapKit.SkillCast, tweaks.DamageCapsConfig));
    }

    [TestMethod]
    public void StandaloneProfile_ExcludesIncompleteFeatures()
    {
        var profile = GeneratorPresets.Create(GeneratorPresets.Expedition, 123456);
        var tweaks = profile.Balance.ToTweaks(profile.QoL);

        Assert.IsFalse(tweaks.Permadeath,
            "Permadeath is incomplete and must never ship from the standalone app.");

        // The standalone pack options must not expose the incomplete features
        // at all, so no profile or build can accidentally enable them.
        var optionNames = typeof(FullPackKit.Options)
            .GetProperties()
            .Select(p => p.Name)
            .ToList();
        CollectionAssert.DoesNotContain(optionNames, "EnableChallenges");
    }

    [TestMethod]
    public void WeaponStats_OnlyCountsWhenPassivesAreOn()
    {
        var settings = new RandomizerKit.Settings
        {
            Chests = false,
            PaintCages = false,
            EnemyDrops = false,
            Merchants = false,
            WeaponPassives = false,
            MonsterStats = false,
            WeaponStats = true,
            BattleGroups = false,
            RandomBattles = false,
        };

        Assert.IsTrue(settings.IsOff,
            "Weapon stats alone must not activate the randomizer: passives off keeps the whole weapon vanilla.");

        settings.WeaponPassives = true;
        Assert.IsFalse(settings.IsOff,
            "Randomized weapon passives are an active source even when stats stay vanilla.");
    }

    [TestMethod]
    public void WeaponTiers_IncludeBaguettesAndExcludeCutTools()
    {
        var tiers = ItemTiers.Load();
        var t1 = tiers.Column(ItemTiers.Weapon, "Tier1").ToHashSet(StringComparer.Ordinal);
        var t3 = tiers.Column(ItemTiers.Weapon, "Tier3").ToHashSet(StringComparer.Ordinal);
        var t4 = tiers.Column(ItemTiers.Weapon, "Tier4").ToHashSet(StringComparer.Ordinal);
        var t5 = tiers.Column(ItemTiers.Weapon, "Tier5").ToHashSet(StringComparer.Ordinal);
        var doNotUse = tiers.Column(ItemTiers.Weapon, "DoNotUse").ToHashSet(StringComparer.Ordinal);

        var catalog = new LootCatalog();
        foreach (var id in new[] { "DebugSciel", "DebugLune", "DebugVerso", "DebugMaelle", "DebugMonoco" })
        {
            Assert.IsTrue(t1.Contains(id), $"{id} Baguette must be in T1.");
            Assert.IsTrue(RandomizerKit.WeaponAllowedAtTier(catalog, "Weapon", id, 1),
                $"{id} Baguette must pass the T1 roster gate.");
        }
        foreach (var id in new[] { "Sirenaro_1", "Sirenaro_2", "Sirenim_1", "Sirenim_2", "Sirenon_1", "Sirenon_2", "Sirenum_1", "Sirenum_2", "Sireso_1", "Sireso_2" })
            Assert.IsTrue(t3.Contains(id), $"{id} Siren variant must be in T3.");
        foreach (var id in new[] { "Reacharo_1", "Reacharo_2", "Reacherim_1", "Reacherim_2", "Reacheron_1", "Reacheron_2", "Reacheso_1", "Reacheso_2", "Reachum_1", "Reachum_2" })
            Assert.IsTrue(t4.Contains(id), $"{id} Reacher variant must be in T4.");
        foreach (var id in new[] { "VD_Maelle_1", "VD_Maelle_2", "VD_Lune_1", "VD_Lune_2", "VD_Monoco_1", "VD_Monoco_2", "VD_Sciel_1", "VD_Sciel_2", "VD_Verso_1", "VD_Verso_2", "VD_Verso_3" })
            Assert.IsTrue(t5.Contains(id), $"{id} VD variant must be in T5.");

        Assert.IsTrue(doNotUse.Contains("Milerim"));
        Assert.IsTrue(doNotUse.Contains("03_Weapon_Placeholder"));
        Assert.IsTrue(doNotUse.Contains("MitigatedPerfection"));
        Assert.IsFalse(t1.Concat(t3).Concat(t4).Concat(t5).Any(doNotUse.Contains),
            "A weapon cannot be both tiered and DoNotUse.");
    }

    [TestMethod]
    public void Presets_ChangeOnlyTheirDocumentedKnobs()
    {
        var easy = GeneratorPresets.Create(GeneratorPresets.Easy);
        Assert.IsTrue(easy.Balance.BuffRegularEnemies);
        Assert.IsFalse(easy.Balance.TightenDefenseWindows);
        Assert.AreEqual(1.0, easy.Balance.HpMult);
        Assert.IsFalse(easy.Balance.Permadeath);
        Assert.IsTrue(easy.Balance.ReduceLuminaDrops);
        Assert.AreEqual(2.0, easy.Balance.LuminaDropMultiplier);
        Assert.IsFalse(easy.Balance.LimitEquippedLuminas);
        Assert.AreEqual(1, easy.Balance.EquippedLuminasPerLevel);
        Assert.AreEqual(1, easy.Balance.EquippedLuminasLevelStep);
        Assert.AreEqual("instant", easy.QoL.PictoMastery);
        Assert.IsFalse(easy.QoL.LightStainWildcard);
        Assert.IsTrue(easy.Balance.ToTweaks(easy.QoL).DisableTutorials);
        for (int i = 0; i < 5; i++)
        {
            Assert.AreEqual(RegularEnemyBuffKit.DefaultHpBonus[i] * 0.75,
                easy.Balance.RegularEnemyHpBonus[i]);
            Assert.AreEqual(RegularEnemyBuffKit.DefaultSpeedBonus[i] * 0.75,
                easy.Balance.RegularEnemySpeedBonus[i]);
            Assert.AreEqual(RegularEnemyBuffKit.DefaultAttackBonus[i] * 0.75,
                easy.Balance.RegularEnemyAttackBonus[i]);
        }

        var brutal = GeneratorPresets.Create(GeneratorPresets.Brutal);
        Assert.IsTrue(brutal.Balance.BuffRegularEnemies);
        Assert.IsTrue(brutal.Balance.ReduceLuminaDrops);
        Assert.AreEqual(0.5, brutal.Balance.LuminaDropMultiplier);
        Assert.IsFalse(brutal.Balance.LimitEquippedLuminas);
        Assert.AreEqual(1, brutal.Balance.EquippedLuminasPerLevel);
        Assert.AreEqual(3, brutal.Balance.EquippedLuminasLevelStep);
        Assert.IsFalse(brutal.Balance.Permadeath);
        for (int i = 0; i < 5; i++)
        {
            Assert.AreEqual(RegularEnemyBuffKit.DefaultHpBonus[i] * 2.0,
                brutal.Balance.RegularEnemyHpBonus[i]);
            // Hard no longer scales the regular speed bonus: T4/T5 bosses use
            // the same speed curve in both presets and must stay ahead of
            // regular Nevrons in Hard too.
            Assert.AreEqual(RegularEnemyBuffKit.DefaultSpeedBonus[i],
                brutal.Balance.RegularEnemySpeedBonus[i]);
            Assert.AreEqual(RegularEnemyBuffKit.DefaultAttackBonus[i] * 1.5,
                brutal.Balance.RegularEnemyAttackBonus[i]);
        }
        var normal = GeneratorPresets.Create(GeneratorPresets.Expedition, 123);
        Assert.AreEqual(RandomizerKit.DefaultBossAttackCurveRate,
            normal.Randomizer.BossAttackCurveRate);
        Assert.AreEqual(RandomizerKit.DefaultBossSpeedCurveRate,
            normal.Randomizer.BossSpeedCurveRate);
        Assert.AreEqual(RandomizerKit.DefaultBossDefenseCurveRate,
            normal.Randomizer.BossDefenseCurveRate);
        Assert.AreEqual(RandomizerKit.DefaultBossAttackCurveRate,
            brutal.Randomizer.BossAttackCurveRate);
        Assert.AreEqual(RandomizerKit.DefaultBossSpeedCurveRate,
            brutal.Randomizer.BossSpeedCurveRate);
        Assert.AreEqual(RandomizerKit.DefaultBossDefenseCurveRate,
            brutal.Randomizer.BossDefenseCurveRate);

        Assert.AreEqual("Easy", GeneratorPresets.Normalize("Gentler"));
        CollectionAssert.DoesNotContain(GeneratorPresets.Names, "Loot only");
        CollectionAssert.DoesNotContain(GeneratorPresets.Names, "Stats only");
    }

    [TestMethod]
    public void CustomPreset_KeepsCustomNameAndFormat()
    {
        var profile = GeneratorPresets.Create(GeneratorPresets.Custom, 42);
        Assert.AreEqual(GeneratorPresets.Custom, profile.Name);
        Assert.AreEqual(GeneratorProfile.CurrentFormat, profile.Format);
        Assert.AreEqual(42, profile.Randomizer.Seed);
    }

    [TestMethod]
    public void LuminaMultiplier_AllowsIncreasesAndDefaultsToOne()
    {
        var profile = GeneratorPresets.Create(GeneratorPresets.Custom, 7);
        Assert.AreEqual(1.0, profile.Balance.LuminaDropMultiplier);

        profile.Balance.ReduceLuminaDrops = true;
        profile.Balance.LuminaDropMultiplier = 2.0;
        var tweaks = profile.Balance.ToTweaks(profile.QoL);
        Assert.IsTrue(tweaks.ReduceLuminaDrops);
        Assert.AreEqual(2.0, tweaks.LuminaDropMultiplier);

        profile.Balance.LuminaDropMultiplier = 50;
        Assert.AreEqual(5.0, profile.Balance.ToTweaks(profile.QoL).LuminaDropMultiplier);
    }

    [TestMethod]
    public void EquippedLuminaCap_NormalIsOnePerTwoLevelsAndHardIsOnePerThreeLevels()
    {
        var easy = GeneratorPresets.Create(GeneratorPresets.Easy, 123);
        Assert.IsFalse(easy.Balance.LimitEquippedLuminas);
        Assert.AreEqual(1, easy.Balance.EquippedLuminasPerLevel);
        Assert.AreEqual(1, easy.Balance.EquippedLuminasLevelStep);

        var normal = GeneratorPresets.Create(GeneratorPresets.Expedition, 123);
        Assert.IsFalse(normal.Balance.LimitEquippedLuminas);
        Assert.AreEqual(LuminaEquipCapKit.DefaultPerLevel, normal.Balance.EquippedLuminasPerLevel);
        Assert.AreEqual(LuminaEquipCapKit.DefaultLevelStep, normal.Balance.EquippedLuminasLevelStep);
        Assert.AreEqual(2, normal.Balance.EquippedLuminasLevelStep);
        var normalTweaks = normal.Balance.ToTweaks(normal.QoL);
        Assert.IsFalse(normalTweaks.LimitEquippedLuminas);
        Assert.IsFalse(normalTweaks.NeedsEquippedLuminaCap);
        Assert.AreEqual(1, normalTweaks.EquippedLuminasPerLevel);
        Assert.AreEqual(2, normalTweaks.EquippedLuminasLevelStep);

        var hard = GeneratorPresets.Create(GeneratorPresets.Brutal, 123);
        Assert.IsFalse(hard.Balance.LimitEquippedLuminas);
        Assert.AreEqual(1, hard.Balance.EquippedLuminasPerLevel);
        Assert.AreEqual(3, hard.Balance.EquippedLuminasLevelStep);
        var hardTweaks = hard.Balance.ToTweaks(hard.QoL);
        Assert.IsFalse(hardTweaks.NeedsEquippedLuminaCap);
        Assert.AreEqual(1, hardTweaks.EquippedLuminasPerLevel);
        Assert.AreEqual(3, hardTweaks.EquippedLuminasLevelStep);

        // Opt-out is still possible for a custom/vanilla pack.
        normal.Balance.LimitEquippedLuminas = false;
        var off = normal.Balance.ToTweaks(normal.QoL);
        Assert.IsFalse(off.LimitEquippedLuminas);
        Assert.IsFalse(off.NeedsEquippedLuminaCap);

        normal.Balance.LimitEquippedLuminas = true;
        normal.Balance.EquippedLuminasPerLevel = 2;
        normal.Balance.EquippedLuminasLevelStep = 4;
        var on = normal.Balance.ToTweaks(normal.QoL);
        Assert.AreEqual(2, on.EquippedLuminasPerLevel);
        Assert.AreEqual(4, on.EquippedLuminasLevelStep);

        normal.Balance.EquippedLuminasPerLevel = 999;
        normal.Balance.EquippedLuminasLevelStep = 999;
        var clamped = normal.Balance.ToTweaks(normal.QoL);
        Assert.AreEqual(LuminaEquipCapKit.MaxPerLevel, clamped.EquippedLuminasPerLevel);
        Assert.AreEqual(LuminaEquipCapKit.MaxLevelStep, clamped.EquippedLuminasLevelStep);
    }

    [TestMethod]
    public void NewProfile_UsesExpeditionCombatDefaults()
    {
        var profile = new GeneratorProfile();
        Assert.AreEqual(GeneratorPresets.Expedition, profile.Name);
        Assert.AreEqual(GeneratorProfile.CurrentFormat, profile.Format);
        Assert.IsTrue(profile.Balance.BuffRegularEnemies);
        Assert.AreEqual("none", profile.QoL.PictoMastery);
        Assert.AreEqual("TwoRow", profile.PartyFormation);
        Assert.IsFalse(profile.Balance.LimitEquippedLuminas);
        Assert.AreEqual(1, profile.Balance.EquippedLuminasPerLevel);
        Assert.AreEqual(2, profile.Balance.EquippedLuminasLevelStep);
    }

    [TestMethod]
    public void PartyFormation_SupportsTwoRowAndCShape()
    {
        var profile = GeneratorPresets.Create(GeneratorPresets.Expedition, 123);
        Assert.AreEqual("TwoRow", profile.PartyFormation);
        Assert.AreEqual(PartyFiveKit.FormationKind.TwoRow, profile.GetPartyFormationKind());
        Assert.AreEqual(PartyFiveKit.FormationKind.TwoRow,
            profile.CreatePartyFiveSettings().Shape);

        profile.PartyFormation = "CShape";
        var settings = profile.CreatePartyFiveSettings();
        Assert.IsTrue(settings.Enabled);
        Assert.AreEqual(PartyFiveKit.FormationKind.CShape, settings.Shape);
    }

    [TestMethod]
    public void Profile_RoundTripsThroughJson()
    {
        var original = GeneratorPresets.Create(GeneratorPresets.Brutal, 987654);
        original.PartyFormation = "CShape";
        original.QoL.LightStainWildcard = true;
        original.QoL.PictoPopupCap = 7;
        original.Balance.LimitEquippedLuminas = true;
        original.Balance.EquippedLuminasPerLevel = 2;
        original.Balance.EquippedLuminasLevelStep = 3;
        original.Randomizer.MaxEnemiesPerBattle = 8;
        original.Randomizer.RandomBattles = false;
        original.Randomizer.ExtremeBossDefense = true;
        original.Randomizer.BossAttackCurveRate = 1.25;
        original.Randomizer.BossSpeedCurveRate = 1.5;
        original.Randomizer.BossDefenseCurveRate = 0.75;

        var json = JsonSerializer.Serialize(original);
        var loaded = JsonSerializer.Deserialize<GeneratorProfile>(json);

        Assert.IsNotNull(loaded);
        Assert.AreEqual(original.Name, loaded.Name);
        Assert.AreEqual(987654, loaded.Seed);
        Assert.AreEqual("CShape", loaded.PartyFormation);
        Assert.AreEqual(PartyFiveKit.FormationKind.CShape, loaded.GetPartyFormationKind());
        Assert.AreEqual(original.Balance.LevelCap, loaded.Balance.LevelCap);
        Assert.AreEqual(original.Balance.AttributeCap, loaded.Balance.AttributeCap);
        Assert.AreEqual(original.QoL.PictoPopupCap, loaded.QoL.PictoPopupCap);
        Assert.IsTrue(loaded.Balance.LimitEquippedLuminas);
        Assert.AreEqual(2, loaded.Balance.EquippedLuminasPerLevel);
        Assert.AreEqual(3, loaded.Balance.EquippedLuminasLevelStep);
        Assert.IsTrue(loaded.QoL.LightStainWildcard);
        Assert.AreEqual(8, loaded.Randomizer.MaxEnemiesPerBattle);
        Assert.IsFalse(loaded.Randomizer.RandomBattles);
        Assert.IsTrue(loaded.Randomizer.ExtremeBossDefense);
        Assert.AreEqual(1.25, loaded.Randomizer.BossAttackCurveRate, 1e-9);
        Assert.AreEqual(1.5, loaded.Randomizer.BossSpeedCurveRate, 1e-9);
        Assert.AreEqual(0.75, loaded.Randomizer.BossDefenseCurveRate, 1e-9);
    }

    [TestMethod]
    public void T4T5SpeedCurve_ClearsRegularMaxAtFloorAndHits20PercentAtDefault()
    {
        Assert.AreEqual(RandomizerKit.BossSpeedCurveFloorMultiple,
            RandomizerKit.SpeedRoleMultiplier(RandomizerKit.ShareFloor), 1e-9);
        Assert.AreEqual(RandomizerKit.BossSpeedCurveDefaultMultiple,
            RandomizerKit.SpeedRoleMultiplier(RandomizerKit.BossSpeedDefaultShare), 1e-9);
        Assert.IsTrue(RandomizerKit.SpeedRoleMultiplier(0.82)
            > RandomizerKit.BossSpeedCurveDefaultMultiple);

        foreach (var tier in new[] { 4, 5 })
        {
            var i = tier - 1;
            var midBand = (RandomizerKit.DefaultStatLo[i] + RandomizerKit.DefaultStatHi[i]) / 2.0;
            var maxOverMid = RandomizerKit.DefaultStatHi[i] / midBand;
            Assert.IsTrue(RandomizerKit.BossSpeedCurveFloorMultiple >= maxOverMid,
                $"T{tier} floor multiple must clear the max regular band roll");

            for (var level = 60; level <= 99; level++)
            {
                var anchor = RandomizerKit.RegularSpeedAnchor(level, tier);
                var regularMax = anchor * maxOverMid;
                var floor = RandomizerKit.BossSpeedCurveTarget(level, tier, RandomizerKit.ShareFloor);
                var normal = RandomizerKit.BossSpeedCurveTarget(level, tier,
                    RandomizerKit.BossSpeedDefaultShare);
                Assert.IsTrue(floor >= regularMax,
                    $"T{tier} L{level}: floor boss {floor:0.#} must beat regular max {regularMax:0.#}");
                Assert.AreEqual(1.20, normal / anchor, 1e-9,
                    $"T{tier} L{level}: default boss should be 20% over the regular midpoint");
            }
        }
    }

    [TestMethod]
    public void T4T5CurveRates_AreGranularClampedAndAppliedLinearly()
    {
        var level = 91;
        var share = 0.4123105625617661;
        var speed1 = RandomizerKit.BossSpeedCurveTarget(level, 5, share, 1.0);
        Assert.AreEqual(1.5 * speed1,
            RandomizerKit.BossSpeedCurveTarget(level, 5, share, 1.5), 1e-6);
        var atk1 = RandomizerKit.BossAttackCurveTarget(level, 0.7, 1.0);
        Assert.AreEqual(0.5 * atk1,
            RandomizerKit.BossAttackCurveTarget(level, 0.7, 0.5), 1e-6);
        var def1 = RandomizerKit.BossDefenseCurveTarget(level, 0.4, false, 1.0);
        Assert.AreEqual(2.0 * def1,
            RandomizerKit.BossDefenseCurveTarget(level, 0.4, false, 2.0), 1e-6);
        Assert.AreEqual(RandomizerKit.MinBossCurveRate,
            RandomizerKit.ClampBossCurveRate(0));
        Assert.AreEqual(RandomizerKit.DefaultBossSpeedCurveRate,
            RandomizerKit.ClampBossCurveRate(double.NaN));
        Assert.AreEqual(RandomizerKit.MaxBossCurveRate,
            RandomizerKit.ClampBossCurveRate(99));
    }

    [TestMethod]
    public void RegularEnemyBuff_ExcludesCurveBossesAndNormalizesEliteSpeed()
    {
        var regular = new LootCatalog.EnemyInfo
        {
            CodeName = "MM_Danseuse", Archetype = "Regular", Level = 58,
        };
        Assert.IsTrue(RegularEnemyBuffKit.IsRegularRow("MM_Danseuse", regular, false));
        // WhiteNevronBoss rows with IsBoss=false must still be excluded.
        Assert.IsFalse(RegularEnemyBuffKit.IsRegularRow(
            "QUEST_Danseuse_DanceClass", regular, false));
        Assert.IsFalse(RegularEnemyBuffKit.IsRegularRow(
            "FC_ChalierSword", new LootCatalog.EnemyInfo
            {
                CodeName = "FC_ChalierSword", Archetype = "Strong", Level = 79,
            }, false));
        // Regular-archetype rows with IsBoss=true (Ono / DLC balloon) are curve
        // bosses and must not receive the regular buff.
        Assert.IsFalse(RegularEnemyBuffKit.IsRegularRow(
            "Quest_GestralSumo9999", regular, true));
        Assert.IsFalse(RegularEnemyBuffKit.IsRegularRow(
            "VD_GestralBalloon", regular, true));
        // Petank lumina enemies and tutorials keep their regular-buff treatment.
        Assert.IsTrue(RegularEnemyBuffKit.IsRegularRow(
            "Petank_Blue", new LootCatalog.EnemyInfo { Archetype = "Petank" }, true));
        Assert.IsTrue(RegularEnemyBuffKit.IsRegularRow(
            "MM_Stalact_GradientAttackTutorial",
            new LootCatalog.EnemyInfo { Archetype = "Elite", Level = 60 }, true));

        Assert.AreEqual((1 + 1.0) / 1.5,
            RegularEnemyBuffKit.SpeedFactor("Elite", 1.0), 1e-9);
        Assert.AreEqual(1 + 1.0,
            RegularEnemyBuffKit.SpeedFactor("Regular", 1.0), 1e-9);
    }

    [TestMethod]
    public void EnemyEffectiveStats_UsesRuntimeAreaLevelAndOverrides()
    {
        var row = JObject.Parse("""
            {"Level":35,"EnemyActorClassSoft":"","EnemyArchetype":"BP_DataAsset_Archetype_Regular"}
            """);
        var frozen = new LootCatalog.EnemyInfo
        {
            CodeName = "MM_Danseuse", DisplayName = "Danseuse (Frozen Hearts)",
            Archetype = "Regular", Level = 58,
        };
        Assert.AreEqual(63, EnemyRuntimeLevels.Resolve("MM_Danseuse", row, frozen));

        var cfh = new LootCatalog.EnemyInfo
        {
            CodeName = "CFH_Mime", DisplayName = "Mime (Flying Manor)",
            Archetype = "Strong", Level = 83,
        };
        Assert.AreEqual(83, EnemyRuntimeLevels.Resolve("CFH_Mime", row, cfh));

        var rd = new LootCatalog.EnemyInfo
        {
            CodeName = "RD_Aberration", DisplayName = "Aberration (Renoir's Drafts)",
            Archetype = "Strong", Level = 991,
        };
        Assert.AreEqual(91, EnemyRuntimeLevels.Resolve("RD_Aberration", row, rd));

        var alicia = new LootCatalog.EnemyInfo
        {
            CodeName = "RC_Alicia", DisplayName = "Alicia (The Reacher)",
            Archetype = "Boss", Level = 69,
        };
        Assert.AreEqual(58, EnemyRuntimeLevels.Resolve("RC_Alicia", row, alicia));
        Assert.AreEqual(69, EnemyRuntimeLevels.Resolve("RC_Alicia", row, alicia,
            new Dictionary<string, List<int>> { ["RC_Alicia"] = new() { 69 } }));

        var t5 = new LootCatalog.EnemyInfo
        {
            CodeName = "T5_MM_Danseuse", DisplayName = "T5_MM_Danseuse",
            Archetype = "Regular", Level = 99,
        };
        var t5Row = JObject.Parse("""{"Level":99,"EnemyScaling":{"HP":1,"Speed":1,"PhysicalAttack":1}}""");
        Assert.AreEqual(99, EnemyRuntimeLevels.Resolve("T5_MM_Danseuse", t5Row, t5));

        var catalog = new LootCatalog();
        catalog.RegisterEnemy("Probe", new LootCatalog.EnemyInfo
        {
            CodeName = "Probe", DisplayName = "Mime (Flying Manor)",
            Archetype = "Regular", Level = 13,
        });
        var baseline = JObject.Parse("""
            {"Level":13,"EnemyScaling":{"HP":1,"Speed":1,"PhysicalAttack":1,"MagicalAttack":0},
             "EnemyArchetype":"BP_DataAsset_Archetype_Regular"}
            """);
        Assert.IsTrue(EnemyEffectiveStats.TryCompute("Probe", baseline, _ => "Regular",
            out var hp, out _, out _, catalog));
        Assert.AreEqual(Math.Round(EnemyEffectiveStats.ArchetypeStat("Regular", 83, "HP")), hp, 1);

        var overrides = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Probe"] = new() { 50, 77 },
        };
        Assert.IsTrue(EnemyEffectiveStats.TryCompute("Probe", baseline, _ => "Regular",
            out var hpOverride, out _, out _, catalog, overrides));
        Assert.AreEqual(Math.Round(EnemyEffectiveStats.ArchetypeStat("Regular", 77, "HP")),
            hpOverride, 1);
    }
}

[TestClass]
public sealed class GeneratorOptionMappingTests
{
    [TestMethod]
    public void PackName_MatchesShippedV13Containers()
    {
        Assert.AreEqual("_v1.5.1", GeneratorInfo.PackRevision);
        Assert.AreEqual("ExpeditionInfinity_123456_v1.5.1_P", GeneratorInfo.PackName(123456));
        Assert.AreEqual("ExpeditionInfinity_7539815_v1.5.1_P", GeneratorInfo.PackName(7539815));
    }

    [TestMethod]
    public void SeedLibraryFolder_IsPerSeedAndKeepsLegacyFlatLayout()
    {
        var root = Path.Combine(Path.GetTempPath(), "e33-seed-library-test");
        Assert.AreEqual(Path.Combine(Path.GetFullPath(root), "ExpeditionInfinity_1_v1.3.5_P"),
            FullPackKit.SeedLibraryPackDir(root, "ExpeditionInfinity_1_v1.3.5_P"));
        Assert.AreEqual(EditorPaths.ExportDir,
            FullPackKit.SeedLibraryPackDir(null, "ExpeditionInfinity_1_v1.3.5_P"));
    }

    [TestMethod]
    public void Mayhem_DoesNotAcceptLightStainSubstitution()
    {
        var mayhem = LuneSkillsKit.Skills.Single(s => s.DonorStem == "Mayhem");
        Assert.IsNotNull(mayhem.Kismet);
        Assert.IsTrue(mayhem.Kismet!.NoLightSubstitution);
    }

    [TestMethod]
    public void InstantPictoMastery_IsToggleable()
    {
        // Expedition ships instant mastery; the toggle still works for custom
        // profiles and for switching it back off.
        var profile = GeneratorPresets.Create(GeneratorPresets.Expedition);
        Assert.AreEqual("instant", profile.QoL.PictoMastery);

        profile.QoL.PictoMastery = "none";
        var off = profile.Balance.ToTweaks(profile.QoL);
        Assert.IsFalse(off.InstantPictoMastery);
        Assert.IsFalse(off.AutoPictoMastery);

        profile.QoL.PictoMastery = "instant";
        var on = profile.Balance.ToTweaks(profile.QoL);
        Assert.IsTrue(on.InstantPictoMastery);
        Assert.IsFalse(on.AutoPictoMastery);
    }

    [TestMethod]
    [DoNotParallelize]
    public void ExtractionFolder_LinkMovesCacheBothWays()
    {
        var root = Path.Combine(AppContext.BaseDirectory,
            "e33-extraction-" + Guid.NewGuid().ToString("N"));
        var previous = Environment.GetEnvironmentVariable("E33_DATA_ROOT");
        try
        {
            Directory.CreateDirectory(root);
            Environment.SetEnvironmentVariable("E33_DATA_ROOT", root);
            var app = new AppSettings();
            app.PrepareExtractionFolder();

            var defaultTables = Path.Combine(root, "work", "tables");
            File.WriteAllText(Path.Combine(defaultTables, "marker.txt"), "x");

            var custom = Path.Combine(root, "custom-tables");
            app.ExtractionFolder = custom;
            app.PrepareExtractionFolder();
            Assert.IsTrue(File.Exists(Path.Combine(custom, "marker.txt")));
            Assert.IsTrue(File.Exists(Path.Combine(defaultTables, "marker.txt")));

            app.ClearExtractionFolder();
            Assert.IsTrue(File.Exists(Path.Combine(defaultTables, "marker.txt")));
            Assert.IsTrue(app.UsesDefaultExtractionFolder);
        }
        finally
        {
            Environment.SetEnvironmentVariable("E33_DATA_ROOT", previous);
            try { Directory.Delete(root, true); } catch { /* best effort */ }
        }
    }

    [TestMethod]
    public void BattleProcCards_ZeroMeansHideAll_AndToggleRestoresVanilla()
    {
        var profile = GeneratorPresets.Create(GeneratorPresets.Expedition);
        profile.QoL.LimitBattleProcCards = true;
        profile.QoL.PictoPopupCap = 0;
        var hidden = profile.Balance.ToTweaks(profile.QoL);
        Assert.IsTrue(hidden.LimitPictoPopups);
        Assert.AreEqual(0, hidden.PictoPopupCap);

        profile.QoL.LimitBattleProcCards = false;
        var vanilla = profile.Balance.ToTweaks(profile.QoL);
        Assert.IsFalse(vanilla.LimitPictoPopups);
    }

    [TestMethod]
    public void QoL_MapsToSkillOverhaulAndBulkUpgrade()
    {
        var qol = new QoLOptions
        {
            LightStainWildcard = true,
            BulkUpgradeEnabled = false,
            BulkUpgradeLevels = 99,
            BulkTapPlusOne = true,
            PictoPopupCap = 999,
        };

        Assert.IsTrue(qol.ToSkillOverhaul().LightStainWildcard);
        var bulk = qol.ToWeaponBulkUpgrade();
        Assert.IsFalse(bulk.Enabled);
        Assert.AreEqual(WeaponBulkUpgradeKit.BulkLevels, bulk.Levels);
        Assert.IsFalse(bulk.TapPlusOne);
    }

    [TestMethod]
    public void LightStainWildcard_IsUserSelectableForCustomButPresetsDefaultStrict()
    {
        var custom = GeneratorPresets.Create(GeneratorPresets.Custom, 123);
        custom.QoL.LightStainWildcard = true;
        var normalized = MainWindow.NormalizeProfile(custom);
        Assert.IsTrue(normalized.QoL.LightStainWildcard);
        Assert.IsTrue(normalized.QoL.ToSkillOverhaul().LightStainWildcard);

        foreach (var name in GeneratorPresets.Names)
        {
            if (name == GeneratorPresets.Custom) continue;
            Assert.IsFalse(GeneratorPresets.Create(name, 123).QoL.LightStainWildcard, name);
        }
    }

    [TestMethod]
    public void WeaponDropLevel_ClampsToSupportedRange()
    {
        var balance = new BalanceOptions { MaxDropLevel = 999 };
        Assert.AreEqual(333, balance.ToWeaponDropLevel().MaxDropLevel);

        balance.MaxDropLevel = 1;
        Assert.AreEqual(33, balance.ToWeaponDropLevel().MaxDropLevel);
    }

    [TestMethod]
    public void RandomizerDefaults_AreStableFor15()
    {
        var settings = new RandomizerKit.Settings();
        Assert.IsFalse(settings.BattleGroups);
        Assert.IsTrue(settings.RandomBattles);
        Assert.AreEqual(7, settings.MaxEnemiesPerBattle);
        Assert.AreEqual(BattleGroupKit.ExtraVariantCount, settings.BattleVariants);
        Assert.AreEqual(1.0, settings.BossAttackCurveRate, 1e-9);
        Assert.AreEqual(1.0, settings.BossSpeedCurveRate, 1e-9);
        Assert.AreEqual(1.0, settings.BossDefenseCurveRate, 1e-9);
        Assert.AreEqual("", settings.BattleGroupsAreaPrefix);
    }

    [TestMethod]
    public void EncounterTierCaps_MatchRequestedRanges()
    {
        var s = new RandomizerKit.Settings();
        Assert.AreEqual(3, BattleGroupKit.MaxEnemiesForTier(1, s));
        Assert.AreEqual(4, BattleGroupKit.MaxEnemiesForTier(2, s));
        Assert.AreEqual(5, BattleGroupKit.MaxEnemiesForTier(3, s));
        Assert.AreEqual(6, BattleGroupKit.MaxEnemiesForTier(4, s));
        Assert.AreEqual(7, BattleGroupKit.MaxEnemiesForTier(5, s));
        Assert.AreEqual(16, BattleGroupKit.VariantFamilySize);
        Assert.AreEqual(15, BattleGroupKit.ExtraVariantCount);

        s.MaxEnemiesPerBattle = 5;
        Assert.AreEqual(3, BattleGroupKit.MaxEnemiesForTier(1, s));
        Assert.AreEqual(5, BattleGroupKit.MaxEnemiesForTier(5, s));
    }

    [TestMethod]
    public void FormationOrder_PutsLargeEnemiesInBackSlots()
    {
        var roster = new[]
        {
            "ML_Portier_Gold", "ML_Lancelier_Gold", "ML_Volester_Gold", "ML_Ramasseur_Gold",
        };
        var ordered = BattleGroupKit.OrderForFormation(roster);
        CollectionAssert.AreEqual(new[]
        {
            "ML_Lancelier_Gold", "ML_Ramasseur_Gold", "ML_Volester_Gold", "ML_Portier_Gold",
        }, ordered.ToArray());
        Assert.IsTrue(BattleGroupKit.EnemySizeRank("ML_Portier_Gold")
            > BattleGroupKit.EnemySizeRank("ML_Lancelier_Gold"));
        var same = BattleGroupKit.OrderForFormation(new[] { "SM_A", "SM_B", "SM_C" });
        CollectionAssert.AreEqual(new[] { "SM_A", "SM_B", "SM_C" }, same.ToArray());
    }

    [TestMethod]
    public void EnemyFormation_OnlyExtraSlotsGetFallbackOffsets()
    {
        var offsets = BattleGroupKit.EnemyOffsets(7);
        for (int i = 0; i < 4; i++)
        {
            Assert.AreEqual(0.0, offsets[i].Fwd, 1e-9, $"vanilla slot {i} keeps its authored anchor");
            Assert.AreEqual(0.0, offsets[i].Right, 1e-9, $"vanilla slot {i} keeps its authored anchor");
        }
        for (int i = 4; i < offsets.Length; i++)
        {
            Assert.IsTrue(offsets[i].Fwd < 0, $"extra slot {i} fallback should sit behind anchor 0");
            for (int j = 4; j < i; j++)
            {
                double df = offsets[i].Fwd - offsets[j].Fwd;
                double dr = offsets[i].Right - offsets[j].Right;
                Assert.IsTrue(df * df + dr * dr > 100 * 100,
                    $"extra fallback slots {j} and {i} are too close");
            }
        }
    }

    [TestMethod]
    public void ExtremeBossDefense_RefitsTheT4T5Curve()
    {
        var regularFloor = EnemyDefenseKit.MaxDefense(EnemyDefenseKit.CurveStartLevel);
        var regularTop = EnemyDefenseKit.MaxDefense(EnemyDefenseKit.CurveTopLevel);

        Assert.AreEqual(1.0, EnemyDefenseKit.ExtremeDefenseScale(60), 1e-9);
        Assert.AreEqual(30.0, EnemyDefenseKit.ExtremeDefenseScale(99), 1e-9);
        Assert.AreEqual(regularFloor,
            EnemyDefenseKit.MaxDefense(EnemyDefenseKit.CurveStartLevel, extreme: true), 0.001);
        Assert.AreEqual(regularTop * 30.0,
            EnemyDefenseKit.MaxDefense(EnemyDefenseKit.CurveTopLevel, extreme: true), 0.1);

        var mid = EnemyDefenseKit.ExtremeDefenseScale(75);
        Assert.IsTrue(mid > 1.0 && mid < 30.0);
        Assert.IsTrue(mid < EnemyDefenseKit.ExtremeDefenseScale(90));
        Assert.IsFalse(new RandomizerKit.Settings().ExtremeBossDefense);
    }

    [TestMethod]
    public void GameLocator_AcceptsRootAndPaksPaths()
    {
        var root = Path.Combine(AppContext.BaseDirectory,
            "e33-locator-" + Guid.NewGuid().ToString("N"));
        var paks = Path.Combine(root, "Sandfall", "Content", "Paks");
        Directory.CreateDirectory(paks);
        File.WriteAllText(Path.Combine(paks, "pakchunk0-Windows.utoc"), "stub");
        try
        {
            Assert.AreEqual(root, GameLocator.NormalizeGameRoot(root));
            Assert.AreEqual(root, GameLocator.NormalizeGameRoot(paks));
            Assert.AreEqual(paks, GameLocator.PaksDirOf(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void MakeExecutable_RepairsBundledToolPermission()
    {
        if (OperatingSystem.IsWindows()) return;

        var path = Path.Combine(Path.GetTempPath(),
            "e33-tool-permission-" + Guid.NewGuid().ToString("N"));
        try
        {
            File.WriteAllText(path, "#!/bin/sh\nexit 0\n");
            File.SetUnixFileMode(path,
                UnixFileMode.UserRead | UnixFileMode.UserWrite);

            EditorPaths.MakeExecutable(path);

            var mode = File.GetUnixFileMode(path);
            Assert.IsTrue(mode.HasFlag(UnixFileMode.UserExecute));
            Assert.IsTrue(mode.HasFlag(UnixFileMode.GroupExecute));
            Assert.IsTrue(mode.HasFlag(UnixFileMode.OtherExecute));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void DonorExtraction_UsesFriendlyDescriptions()
    {
        Assert.AreEqual("enemy data",
            DonorExtract.DescribeFilter("DT_jRPG_Enemies_"));
        Assert.AreEqual("weapon and gear data",
            DonorExtract.DescribeFilter("DT_WeaponDefinitions"));
        Assert.AreEqual("skill data",
            DonorExtract.DescribeFilter("BP_Battle_SkillScript_"));
        Assert.AreEqual("loot and merchant data",
            DonorExtract.DescribeFilter("DT_ChestsContent"));
        Assert.AreEqual("text and localization",
            DonorExtract.DescribeFilter("ST_Enemies_Name"));
        Assert.AreEqual("checking the game data", DonorExtract.DescribeFilter(""));
    }

    [TestMethod]
    public void Build_ReportsStagesAndStopsAtCancellationBoundary()
    {
        var seen = new List<BuildStage>();
        using var cts = new CancellationTokenSource();
        var options = new FullPackKit.Options
        {
            CancellationToken = cts.Token,
            OnStage = (stage, progress, _) =>
            {
                seen.Add(stage);
                Assert.IsTrue(progress >= 0 && progress <= 1);
                cts.Cancel();
            },
        };

        var cancelled = false;
        try
        {
            FullPackKit.RebuildAndPack(options);
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }

        Assert.IsTrue(cancelled);
        Assert.AreEqual(1, seen.Count);
        Assert.AreEqual(BuildStage.Validating, seen[0]);
    }

    [TestMethod]
    public void InstallCleanup_LeavesSeedLibraryUntouched()
    {
        var root = Path.Combine(Path.GetTempPath(), "e33-generator-test-" + Guid.NewGuid().ToString("N"));
        var install = Path.Combine(root, "mods");
        var library = Path.Combine(root, "library");
        Directory.CreateDirectory(install);
        Directory.CreateDirectory(library);
        try
        {
            var keep = "ExpeditionInfinity_123_v1.3.5_P";
            var stale = "ExpeditionInfinity_456_v1.3.5_P";
            foreach (var name in new[] { keep, stale })
            {
                foreach (var ext in new[] { ".pak", ".utoc", ".ucas" })
                {
                    File.WriteAllText(Path.Combine(install, name + ext), "installed");
                    File.WriteAllText(Path.Combine(library, name + ext), "library");
                }
                File.WriteAllText(Path.Combine(install, "zz_" + name + ".pak"), "installed");
                File.WriteAllText(Path.Combine(library, "zz_" + name + ".pak"), "library");
            }

            FullPackKit.CleanInstalledSeedPacks(keep, _ => { }, install);

            foreach (var ext in new[] { ".pak", ".utoc", ".ucas" })
            {
                Assert.IsTrue(File.Exists(Path.Combine(install, keep + ext)));
                Assert.IsFalse(File.Exists(Path.Combine(install, stale + ext)));
                Assert.IsTrue(File.Exists(Path.Combine(library, keep + ext)));
                Assert.IsTrue(File.Exists(Path.Combine(library, stale + ext)));
            }
            Assert.IsTrue(File.Exists(Path.Combine(install, "zz_" + keep + ".pak")));
            Assert.IsFalse(File.Exists(Path.Combine(install, "zz_" + stale + ".pak")));
            Assert.IsTrue(File.Exists(Path.Combine(library, "zz_" + keep + ".pak")));
            Assert.IsTrue(File.Exists(Path.Combine(library, "zz_" + stale + ".pak")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void RecoverSuspendedMods_RestoresAsideFolder()
    {
        var root = Path.Combine(AppContext.BaseDirectory,
            "e33-aside-" + Guid.NewGuid().ToString("N"));
        var mods = Path.Combine(root, "mods");
        var aside = mods + ".packer-aside";
        Directory.CreateDirectory(aside);
        File.WriteAllText(Path.Combine(aside, "old.pak"), "old");
        try
        {
            DonorExtract.RecoverSuspendedMods(mods);
            Assert.IsTrue(File.Exists(Path.Combine(mods, "old.pak")));
            Assert.IsFalse(Directory.Exists(aside));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void Tutorials_AreAlwaysSkipped()
    {
        var tweaks = new BalanceOptions().ToTweaks(new QoLOptions { SkipTutorials = false });
        Assert.IsTrue(tweaks.DisableTutorials);
    }

    [TestMethod]
    public void ToTweaks_ClampsDangerousCustomValues()
    {
        var balance = new BalanceOptions
        {
            LevelCap = 1,
            HpMult = 0,
            RegularEnemyHpBonus = new[] { -5.0, -5.0, -5.0, -5.0, -5.0 },
        };
        var tweaks = balance.ToTweaks(new QoLOptions());
        Assert.AreEqual(99, tweaks.LevelCap);
        Assert.AreEqual(0.1, tweaks.HpMult);
        foreach (var v in tweaks.RegularEnemyHpBonus)
            Assert.AreEqual(-0.95, v);
    }

    [TestMethod]
    public void InstallPackAtomic_ReplacesOldTrioAndRemovesStaleExtensions()
    {
        var root = Path.Combine(AppContext.BaseDirectory,
            "e33-atomic-install-" + Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "source");
        var target = Path.Combine(root, "mods");
        Directory.CreateDirectory(source);
        Directory.CreateDirectory(target);
        try
        {
            foreach (var ext in new[] { ".pak", ".utoc", ".ucas" })
                File.WriteAllText(Path.Combine(target, "ExpeditionInfinity_111_v1.3.5_P" + ext), "old");

            var files = new List<string>();
            foreach (var ext in new[] { ".utoc", ".ucas" })
            {
                var path = Path.Combine(source, "ExpeditionInfinity_222_v1.3.5_P" + ext);
                File.WriteAllText(path, "new");
                files.Add(path);
            }

            var installed = new Retoc().InstallPackAtomic(files, target, _ => { });

            Assert.AreEqual(2, installed.Count);
            Assert.IsFalse(File.Exists(Path.Combine(target, "ExpeditionInfinity_111_v1.3.5_P.pak")));
            Assert.IsTrue(File.Exists(Path.Combine(target, "ExpeditionInfinity_222_v1.3.5_P.utoc")));
            Assert.IsTrue(File.Exists(Path.Combine(target, "ExpeditionInfinity_222_v1.3.5_P.ucas")));
            Assert.AreEqual(0, Directory.EnumerateDirectories(target, ".install-backup-*").Count());
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void InstallPackAtomic_RestoresOldTrioWhenCommitFails()
    {
        var root = Path.Combine(AppContext.BaseDirectory,
            "e33-atomic-rollback-" + Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "source");
        var target = Path.Combine(root, "mods");
        Directory.CreateDirectory(source);
        Directory.CreateDirectory(target);
        try
        {
            foreach (var ext in new[] { ".pak", ".utoc", ".ucas" })
                File.WriteAllText(Path.Combine(target, "ExpeditionInfinity_111_v1.3.5_P" + ext), "old");

            var files = new List<string>();
            foreach (var ext in new[] { ".pak", ".utoc", ".ucas" })
            {
                var path = Path.Combine(source, "ExpeditionInfinity_222_v1.3.5_P" + ext);
                File.WriteAllText(path, "new");
                files.Add(path);
            }

            // Force the commit to fail after the old trio is moved aside.
            Directory.CreateDirectory(Path.Combine(target,
                "ExpeditionInfinity_222_v1.3.5_P.utoc"));

            var failed = false;
            try { new Retoc().InstallPackAtomic(files, target, _ => { }); }
            catch (Exception) { failed = true; }

            Assert.IsTrue(failed);
            foreach (var ext in new[] { ".pak", ".utoc", ".ucas" })
            {
                var old = Path.Combine(target, "ExpeditionInfinity_111_v1.3.5_P" + ext);
                Assert.IsTrue(File.Exists(old));
                Assert.AreEqual("old", File.ReadAllText(old));
            }
            Assert.AreEqual(0, Directory.EnumerateDirectories(target, ".install-backup-*").Count());
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void InstallPack_StagesFilesInInstallFolder()
    {
        var root = Path.Combine(Path.GetTempPath(), "e33-install-test-" + Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "source");
        var target = Path.Combine(root, "mods");
        Directory.CreateDirectory(source);
        try
        {
            var files = new List<string>();
            foreach (var ext in new[] { ".pak", ".utoc", ".ucas" })
            {
                var path = Path.Combine(source, "ExpeditionInfinity_1_v1.3.5_P" + ext);
                File.WriteAllText(path, ext);
                files.Add(path);
            }

            var committed = false;
            var installed = new Retoc().InstallPack(files, target, () =>
            {
                // Staging happens before the live names are touched.
                Assert.AreEqual(0, Directory.EnumerateFiles(target, "*.utoc").Count());
                committed = true;
            });

            Assert.IsTrue(committed);
            Assert.AreEqual(3, installed.Count);
            foreach (var file in files)
            {
                var dest = Path.Combine(target, Path.GetFileName(file));
                Assert.IsTrue(File.Exists(dest));
                Assert.AreEqual(Path.GetExtension(file), File.ReadAllText(dest));
            }
            Assert.AreEqual(0,
                Directory.EnumerateFiles(target, "*.installing").Count());
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
