# Enemy self-healing

Several enemies heal themselves for a percentage of their **maximum HP**.
That is fine against vanilla pools, but the pack's boss HP curve multiplies
those pools by tens of times, so the same heal becomes an enormous absolute
restore and can out-damage the party.

`EnemyHealingKit` divides the heal rates in the named boss fights by **5**:

| Enemy | Heal source | Vanilla | Mod |
|---|---|---|---|
| Mask Keeper (Visages) — Joy mask | `MF_MaskKeeper_JoyMaskSkill` | 10% max HP | **2%** |
| Visages heart — heal mask | `MF_Axon_Visages_HealMaskHeal` | 5% max HP | **1%** |
| Jovial Moissonneuse | `BP_EnemyBattle_Moissonneuse_MaskJoy` | 20% max HP | **4%** |

The first two are rows in
`Sandfall/Content/Gameplay/Battle/ScalingSystem/BalancingTables/Content/DT_Balancing_EnemySkills`.
The Jovial Moissonneuse value is a literal `GetMaxHP × 0.2` double in the
enemy BP; the kit replaces that 8-byte value in the `.uexp` in place, so no
expression sizes or bytecode offsets change.

The patch runs only when the randomizer is rolling monster stats — i.e. when
the boss HP curve is active. With vanilla HP the original heal rates are left
alone, and other enemy heals are untouched.

## Verification

```bash
dotnet $CLI enemy-heal-smoke
```

The smoke test stages both assets, applies the patch, verifies the three new
rates, and confirms a second apply is a no-op.
