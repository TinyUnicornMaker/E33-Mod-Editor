using E33ModEditor.Core;
using E33ModEditor.Core.Loot;

namespace E33Packer.App;

public static class GeneratorPresets
{
    public const string Expedition = "Expedition Infinity";
    public const string Easy = "Easy";
    public const string Brutal = "Brutal";
    public const string Custom = "Custom";

    public static readonly string[] Names =
    {
        Expedition, Easy, Brutal, Custom,
    };

    public static GeneratorProfile Create(string name, int? seed = null)
    {
        var profile = new GeneratorProfile
        {
            Name = Normalize(name),
            Seed = seed ?? NewSeed(),
            Format = GeneratorProfile.CurrentFormat,
            PartyFormation = "TwoRow",
        };
        profile.Randomizer.Seed = profile.Seed;
        // 1.5.0 ships the runtime regular-Nevron random encounters in every
        // preset (16 possible rosters per eligible encounter, re-rolled on
        // every battle start). Fixed-roster battle-group growth remains an
        // opt-in tool in the full editor, and the tuning uses the documented
        // defaults rather than the Flying Waters test filter.
        profile.Randomizer.BattleGroups = false;
        profile.Randomizer.RandomBattles = true;
        profile.Randomizer.BattleVariants = BattleGroupKit.ExtraVariantCount;
        profile.Randomizer.MaxEnemiesPerBattle = 7;
        profile.Randomizer.ExtraEnemiesChance = 50;
        profile.Randomizer.BattleGroupsAreaPrefix = "";
        profile.Randomizer.ShuffleBattleRosters = true;
        // V1.3 keeps the steepened regular-enemy buff on by default.
        profile.Balance.BuffRegularEnemies = true;
        profile.Balance.RegularEnemyHpBonus =
            (double[])RegularEnemyBuffKit.DefaultHpBonus.Clone();
        profile.Balance.RegularEnemySpeedBonus =
            (double[])RegularEnemyBuffKit.DefaultSpeedBonus.Clone();
        profile.Balance.RegularEnemyAttackBonus =
            (double[])RegularEnemyBuffKit.DefaultAttackBonus.Clone();
        // T4/T5 boss curve rates (Attack/Speed/Defense). 1.0 = the default
        // 1.5.0 curves; presets can tune these without touching the regular
        // buff arrays.
        profile.Randomizer.BossAttackCurveRate = RandomizerKit.DefaultBossAttackCurveRate;
        profile.Randomizer.BossSpeedCurveRate = RandomizerKit.DefaultBossSpeedCurveRate;
        profile.Randomizer.BossDefenseCurveRate = RandomizerKit.DefaultBossDefenseCurveRate;
        // The standard 1.3 seeds use strict Light stains. Easy Mode can enable
        // the wildcard explicitly from Quality of Life.
        profile.QoL.LightStainWildcard = false;
        // Instant Picto Mastery is optional and off in the standard profile.
        profile.QoL.PictoMastery = "none";
        // 1.4.x release requirement: the three shipped presets hide battle
        // proc cards entirely (cap 0). Custom keeps its own QoL value.
        if (profile.Name != Custom)
        {
            profile.QoL.LimitBattleProcCards = true;
            profile.QoL.PictoPopupCap = 0;
        }
        switch (profile.Name)
        {
            case Easy:
                profile.Balance.Permadeath = false;
                // 1.5.0 hotfix: the per-level equipped Lumina cap is off by default.
                // Keep the per-difficulty values for custom profiles if re-enabled.
                profile.Balance.LimitEquippedLuminas = false;
                profile.Balance.EquippedLuminasPerLevel = 1;
                profile.Balance.EquippedLuminasLevelStep = 1;
                profile.Balance.TightenDefenseWindows = false;
                profile.Balance.DodgeWindow = 0.22;
                profile.Balance.ParryWindow = 0.15;
                // Easy: double regular Lumina drops.
                profile.Balance.ReduceLuminaDrops = true;
                profile.Balance.LuminaDropMultiplier = 2.0;
                // 25% weaker enemy stat bonuses than the Expedition preset.
                profile.Balance.RegularEnemyHpBonus =
                    Scale(RegularEnemyBuffKit.DefaultHpBonus, 0.75);
                profile.Balance.RegularEnemySpeedBonus =
                    Scale(RegularEnemyBuffKit.DefaultSpeedBonus, 0.75);
                profile.Balance.RegularEnemyAttackBonus =
                    Scale(RegularEnemyBuffKit.DefaultAttackBonus, 0.75);
                profile.QoL.PictoMastery = "instant";
                break;

            case Expedition:
                // Normal keeps vanilla Lumina drops (1x). The per-level
                // equipped Lumina cap is off by default in the 1.5.0 hotfix.
                profile.Balance.LimitEquippedLuminas = false;
                profile.Balance.EquippedLuminasPerLevel = 1;
                profile.Balance.EquippedLuminasLevelStep = 2;
                profile.Balance.ReduceLuminaDrops = false;
                profile.Balance.LuminaDropMultiplier = 1.0;
                break;

            case Brutal:
                // Permadeath is not a completed feature; keep it off.
                profile.Balance.Permadeath = false;
                // 1.5.0 hotfix: the per-level equipped Lumina cap is off by
                // default; keep the Hard values for custom profiles if re-enabled.
                profile.Balance.LimitEquippedLuminas = false;
                profile.Balance.EquippedLuminasPerLevel = 1;
                profile.Balance.EquippedLuminasLevelStep = 3;
                // The hard seed includes the alternate T4-T5 boss defense
                // curve: 1x at the T4 floor ramping to 30x the regular curve
                // at the top of T5 (L99).
                profile.Randomizer.ExtremeBossDefense = true;
                profile.Balance.TightenDefenseWindows = true;
                profile.Balance.BuffRegularEnemies = true;
                profile.Balance.ReduceLuminaDrops = true;
                profile.Balance.LuminaDropMultiplier = 0.5;
                // Double the HP bonus and make the attack bonus 50% stronger.
                // Speed stays on the Normal schedule so bosses do not fall
                // behind T4/T5 regulars in Hard (see 1.5.0 curve rework).
                profile.Balance.RegularEnemyHpBonus =
                    Scale(RegularEnemyBuffKit.DefaultHpBonus, 2.0);
                profile.Balance.RegularEnemySpeedBonus =
                    (double[])RegularEnemyBuffKit.DefaultSpeedBonus.Clone();
                profile.Balance.RegularEnemyAttackBonus =
                    Scale(RegularEnemyBuffKit.DefaultAttackBonus, 1.5);
                break;

            case Custom:
                break;

            default:
                profile.Name = Expedition;
                break;
        }
        // Easy and Normal ship with instant Picto mastery; Brutal keeps
        // vanilla battle-by-battle progression. Custom keeps the user's value.
        if (profile.Name is Easy or Expedition) profile.QoL.PictoMastery = "instant";
        else if (profile.Name == Brutal) profile.QoL.PictoMastery = "none";
        return profile;
    }

    private static double[] Scale(double[] values, double factor) =>
        values.Select(v => v * factor).ToArray();

    public static string Normalize(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return Expedition;
        if (name.Trim().Equals("Gentler", StringComparison.OrdinalIgnoreCase))
            return Easy; // legacy name
        foreach (var n in Names)
            if (n.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase))
                return n;
        return Custom;
    }

    public static int NewSeed() => Random.Shared.Next(0, 99_999_999 + 1);
}
