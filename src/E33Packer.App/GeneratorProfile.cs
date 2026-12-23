using E33ModEditor.Core;
using E33ModEditor.Core.Loot;

namespace E33Packer.App;

/// <summary>
/// The complete set of user choices that, together with the seed, determine a
/// generated pack. The profile is saved next to every build so a seed can be
/// reproduced exactly.
/// </summary>
public sealed class GeneratorProfile
{
    // Format 4 (1.5.0): canonical presets rebuild with runtime random
    // encounters on, 16-roster encounter families, and the 1.5 defaults.
    public const int CurrentFormat = 4;
    public int Format { get; set; } = CurrentFormat;
    public string Name { get; set; } = "Expedition Infinity";
    public int Seed { get; set; } = 123456;
    public string Language { get; set; } = "en";

    /// <summary>"TwoRow" (default) or "CShape". Stored as a string so old
    /// profiles load without a format bump and the JSON stays readable.</summary>
    public string PartyFormation { get; set; } = "TwoRow";

    public PartyFiveKit.FormationKind GetPartyFormationKind() =>
        string.Equals(PartyFormation, "CShape", StringComparison.OrdinalIgnoreCase)
            ? PartyFiveKit.FormationKind.CShape
            : PartyFiveKit.FormationKind.TwoRow;

    /// <summary>Applies this profile's formation to a party-kit settings
    /// object. Pass a loaded settings object to keep tuned offsets.</summary>
    public PartyFiveKit.Settings CreatePartyFiveSettings(PartyFiveKit.Settings? from = null)
    {
        var settings = from ?? new PartyFiveKit.Settings();
        settings.Enabled = true;
        settings.Shape = GetPartyFormationKind();
        return settings;
    }

    public RandomizerKit.Settings Randomizer { get; set; } = new();
    public BalanceOptions Balance { get; set; } = new();
    public QoLOptions QoL { get; set; } = new();
}

/// <summary>
/// Curated balance surface. The core AP/turn/burn/crit values are deliberately
/// fixed in <see cref="ToTweaks"/> so the seed generator cannot break the
/// overhaul's damage curve.
/// </summary>
public sealed class BalanceOptions
{
    // Enemy & economy
    public bool BuffRegularEnemies { get; set; } = true;
    public double[] RegularEnemyHpBonus { get; set; } =
        (double[])RegularEnemyBuffKit.DefaultHpBonus.Clone();
    public double[] RegularEnemySpeedBonus { get; set; } =
        (double[])RegularEnemyBuffKit.DefaultSpeedBonus.Clone();
    public double[] RegularEnemyAttackBonus { get; set; } =
        (double[])RegularEnemyBuffKit.DefaultAttackBonus.Clone();
    public bool ReduceLuminaDrops { get; set; }
    public double LuminaDropMultiplier { get; set; } = 1.0;

    // Damage caps and Free Aim balance
    public DamageCapKit.Caps DamageCaps { get; set; } = DamageCapKit.Caps.Default();
    public bool FreeAimPenalty { get; set; } = true;

    // Progression
    public int LevelCap { get; set; } = 333;
    public int AttributePointsPerLevel { get; set; } = 2;
    public int SkillPointsPerLevel { get; set; } = 1;
    public int LuminaPerLevel { get; set; } = 2;
    /// <summary>Optional per-character count cap on manually equipped Lumina passives. Off by default.</summary>
    public bool LimitEquippedLuminas { get; set; } = false;
    public int EquippedLuminasPerLevel { get; set; } = LuminaEquipCapKit.DefaultPerLevel;
    public int EquippedLuminasLevelStep { get; set; } = LuminaEquipCapKit.DefaultLevelStep;
    public int AttributeCap { get; set; } = 333;

    // Player power
    public double HpMult { get; set; } = 1.0;
    public double AttackMult { get; set; } = 1.0;
    public double SpeedMult { get; set; } = 1.0;
    public double CritMult { get; set; } = 1.0;
    public double DefenseMult { get; set; } = 1.0;

    // Difficulty
    // Kept for profile compatibility only. Permadeath is not a completed
    // feature, so the generator always writes it off.
    public bool Permadeath { get; set; } = false;
    public bool TightenDefenseWindows { get; set; } = true;
    public double DodgeWindow { get; set; } = 0.165;
    public double ParryWindow { get; set; } = 0.1125;

    // Weapon progression
    public bool WeaponDropLevelEnabled { get; set; } = true;
    public int MaxDropLevel { get; set; } = 222;

    public GameplayTweaksKit.Settings ToTweaks(QoLOptions qol)
    {
        var mastery = (qol.PictoMastery ?? "none").Trim().ToLowerInvariant();
        return new GameplayTweaksKit.Settings
        {
            LevelCap = Math.Clamp(LevelCap, 99, 1000),
            AttributePointsPerLevel = Math.Clamp(AttributePointsPerLevel, 0, 20),
            SkillPointsPerLevel = Math.Clamp(SkillPointsPerLevel, 1, 10),
            LuminaPerLevel = Math.Clamp(LuminaPerLevel, 1, 10),
            LimitEquippedLuminas = LimitEquippedLuminas,
            EquippedLuminasPerLevel = Math.Clamp(EquippedLuminasPerLevel,
                LuminaEquipCapKit.MinPerLevel, LuminaEquipCapKit.MaxPerLevel),
            EquippedLuminasLevelStep = Math.Clamp(EquippedLuminasLevelStep,
                LuminaEquipCapKit.MinLevelStep, LuminaEquipCapKit.MaxLevelStep),
            AttributeCap = Math.Clamp(AttributeCap, 99, 1000),
            HpMult = Math.Clamp(HpMult, 0.1, 10),
            AttackMult = Math.Clamp(AttackMult, 0.1, 10),
            SpeedMult = Math.Clamp(SpeedMult, 0.1, 10),
            CritMult = Math.Clamp(CritMult, 0.1, 10),
            DefenseMult = Math.Clamp(DefenseMult, 0.1, 10),

            // Core invariants: the overhaul's movesets and damage curve assume
            // these. They are intentionally not exposed in the generator UI.
            MaxAP = 21,
            MaxConsecutiveTurns = 3,
            MaxForetell = 30f,
            MaxShields = 5,
            MaxGradientCharges = 10,
            CritDamageIncrease = GameplayTweaksKit.DefaultCritDamageIncrease,
            CritRateDamageScaling = true,
            // Source-based damage caps are part of the core damage curve.
            // The table is editable in the Balance tab.
            DamageCaps = true,
            DamageCapsConfig = DamageCaps.Clone(),
            FreeAimPenalty = FreeAimPenalty,
            // 100 stacks ≈ 3 basic attacks per tick at the burn graph's
            // reference stats (Atk 400 / Def 300): 0.075 is the k=2.0
            // calibration, and the shipped k=3.0 tail-off needs ×1.3.
            BurnMultiplier = 0.0975,
            BurnPlayerScale = 0.01,
            BurnDuration = 3,
            BurnTailOff = 3.0,

            // Not a finished feature; never enable it from the generator.
            Permadeath = false,
            TightenDefenseWindows = TightenDefenseWindows,
            DodgeWindow = DodgeWindow,
            ParryWindow = ParryWindow,
            // Tutorials are always skipped in the generator.
            DisableTutorials = true,
            MaskKeeperFullMoveset = qol.MaskKeeperFullMoveset,
            SireneFullMoveset = qol.SireneFullMoveset,
            AutoPictoMastery = mastery == "onebattle",
            InstantPictoMastery = mastery == "instant",
            LimitPictoPopups = qol.LimitBattleProcCards,
            PictoPopupCap = Math.Clamp(qol.PictoPopupCap, PictoPopupCapKit.MinCap,
                PictoPopupCapKit.MaxCap),
            BuffRegularEnemies = BuffRegularEnemies,
            RegularEnemyHpBonus = ClampBonusArray(RegularEnemyHpBonus, RegularEnemyBuffKit.DefaultHpBonus),
            RegularEnemySpeedBonus = ClampBonusArray(RegularEnemySpeedBonus, RegularEnemyBuffKit.DefaultSpeedBonus),
            RegularEnemyAttackBonus = ClampBonusArray(RegularEnemyAttackBonus, RegularEnemyBuffKit.DefaultAttackBonus),
            ReduceLuminaDrops = ReduceLuminaDrops,
            LuminaDropMultiplier = Math.Clamp(LuminaDropMultiplier, 0.1, 5.0),
        };
    }

    private static double[] ClampBonusArray(double[]? values, double[] fallback) =>
        values is { Length: 5 }
            ? values.Select(v => double.IsFinite(v) ? Math.Clamp(v, -0.95, 30) : 0).ToArray()
            : (double[])fallback.Clone();

    public WeaponDropLevelKit.Settings ToWeaponDropLevel() => new()
    {
        Enabled = WeaponDropLevelEnabled,
        MaxDropLevel = Math.Clamp(MaxDropLevel, 33, 333),
    };
}

public sealed class QoLOptions
{
    /// <summary>"instant" or "none". Off is the Expedition Infinity default.</summary>
    public string PictoMastery { get; set; } = "none";
    /// <summary>When off the vanilla unlimited battle-proc stack is used.</summary>
    public bool LimitBattleProcCards { get; set; } = true;
    public int PictoPopupCap { get; set; } = PictoPopupCapKit.DefaultCap;
    /// <summary>Restore vanilla Light-stain substitution for eligible Lune
    /// moves. Off in the shipped presets; can be toggled from Quality of Life
    /// (which marks the profile Custom).</summary>
    public bool LightStainWildcard { get; set; }
    public bool SkipTutorials { get; set; } = true;
    public bool BulkUpgradeEnabled { get; set; } = true;
    public int BulkUpgradeLevels { get; set; } = 10;
    public bool BulkTapPlusOne { get; set; }
    public bool MaskKeeperFullMoveset { get; set; } = true;
    public bool SireneFullMoveset { get; set; } = true;
    /// <summary>Per-slot hover glow on the selected ally. Off by default.</summary>
    public bool TargetGlow { get; set; } = false;

    public SkillOverhaulKit.Settings ToSkillOverhaul()
    {
        var s = new SkillOverhaulKit.Settings
        {
            LightStainWildcard = LightStainWildcard,
        };
        return s;
    }

    public WeaponBulkUpgradeKit.Settings ToWeaponBulkUpgrade() => new()
    {
        Enabled = BulkUpgradeEnabled,
        Levels = Math.Clamp(BulkUpgradeLevels, 1, WeaponBulkUpgradeKit.BulkLevels),
        // The tap-for-one-level path is not reliable; the generator does not
        // expose it and always leaves it off.
        TapPlusOne = false,
    };
}
