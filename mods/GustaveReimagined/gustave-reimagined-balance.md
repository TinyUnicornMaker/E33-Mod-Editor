# Gustave Reimagined — Infinity balance pass

Gustave Reimagined stays installed and remains the source of Gustave's kit.
Only its combat balance is changed for the Hard `23035873` seed.

## AP costs

The two starters keep their original **combat AP** costs, are free to unlock,
and are explicitly re-unlocked after a respec so they start learned:

- Lumière Assault — **3 AP**, unlock cost **0**
- Gunslinger of Lumière — **6 AP**, unlock cost **0**

Every other skill's tree unlock cost equals its combat AP cost, so the numbers
on the nodes match the AP shown in the tooltip.

| AP | Skill |
|---:|---|
| 1 | Calculated Shift |
| 2 | Second Wind |
| 3 | Lumière Assault (starter), Last Stand |
| 4 | Guardian |
| 5 | Relentless Assault |
| 6 | Gunslinger of Lumière (starter), Shared Pain |
| 7 | Burning Hatred |
| 8 | Sturm |
| 9 | Overload |
| 10 | Blind Rage |
| 11 | Lightning Rush |
| 12 | Grim Embrace |
| 13 | Volt Strike |
| 14 | Fire of Verdun |
| 15 | Fading Hope |
| 16 | Blade Storm |
| 17 | Rolling Thunder |
| 18 | Absolute Zero |
| 19 | Final Judgement |
| 20 | Sword of Lumière (Shatter) |
| 21 | Fist of Lumière (Overcharge) |

## Skill-tree graph

The seed is built with **Infinity's Gustave overhaul disabled**, so the UE4SS
mod receives the vanilla Noah graph. The graph is expanded to 27 nodes and 28
edges so the mod's 23 main nodes plus its Maelle/Homage/gradient nodes all have
real slots instead of cloning node/edge 1. The extra dummy node that showed as
a second Lumière Assault was trimmed. The mod also strips the auto-granted
Fist of Lumière after a respec.

## Damage

Base total at a tier:

```
clamp(AP) = 0.33 × AP                    (AP ≤ 9)
clamp(AP) = 3 × e^(0.24 × (AP − 9))       (AP > 9)
```

- Gustave's own eight moves use the full `clamp(AP)` curve.
- Imported Verso/Maelle moves use `0.75 × clamp(AP)`, matching their home
  characters.
- AoE moves use the 0.75 factor.
- Marking Shot at 6 AP has a 0.99 base and 2× overcharge total of 1.98.
- Conditional bonuses (Marked, low Health, Speed difference, Free Aim, full
  charges) stack on top of the base, as with the other characters.

## Overcharge at 33 charges

- Cap: **33** (3× vanilla).
- At **0 charges**: **0.2 × clamp(21) = 10.69×**.
- At **33 charges**: **2 × clamp(21) = 106.89×**.
- Per-charge increase: **0.272727** of the base per charge.
- The old 2.5 full-charge multiplier is replaced by this linear ramp (full
  multiplier 1.0; the charge count supplies the scaling).

The row values live in the `zz_..._Overcharge33_P` delta pak, not in the mod.

## Other charge spenders

The 33-cap applies to every charge spender. Their per-charge values are scaled
by `10/33`, so the 33-charge total matches the old 10-charge bonus instead of
tripling it. Full-charge flat bonuses are zeroed; the base rows carry the
damage.

## Runtime damage scaling

`main.lua` has a small `AP_DAMAGE_SCALE` table. It multiplies the final damage
multiplier for each ability so the base total lands on the new AP tier. The
multipliers are derived from the seed's current rows and the table above.

## Files

- `.../ue4ss/Mods/OverchargeReimagined/Scripts/config.lua`
- `.../ue4ss/Mods/OverchargeReimagined/Scripts/main.lua`
- `.../ue4ss/Mods/OverchargeReimagined/Scripts/modules/patches.lua`
- `~mods/ExpeditionInfinity_23035873_v1.4.6i_P.{pak,utoc,ucas}`
- `~mods/zz_ExpeditionInfinity_23035873_v1.4.6_Overcharge33_P.{pak,utoc,ucas}`

Backup of the untouched mod: `work/OverchargeReimagined-backup-20261129/`.

## Pending

This pass is still a curve/charge pass. Per-move effect pricing (AP refunds,
Mark/stun, cleanse, delayed hits, support buffs) is the next pass and should be
tuned from in-game testing rather than by raw AP alone.

## Effect-aware pass

Pure utility and buffs were moved out of the damage tiers:

- Overload is now 9 AP (utility).
- Blind Rage is 10 AP (buff).
- The damaging moves from Lightning Rush upward were shifted one tier.

This keeps the 1–21 spread while making the top tiers damage/ultimate slots
rather than support slots.
