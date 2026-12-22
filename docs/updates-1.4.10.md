# Expedition Infinity — changes from 1.4.9 to 1.4.10

1.4.10 is a **program-only** release. It ships the Windows and Linux seed
generators; no Easy/Normal/Hard seed-pack bundle is included. Generated packs
use `_v1.4.10_P`.

## Critical damage rebalance

`CritDamageKit` edits `BP_BattleDamages.ApplyCriticalHitModifiers`. The old
curve was `2.5 × max(1, critRate/100)`; the new curve is:

```
critMultiplier = [ (1 + CritDamageIncrease) + 0.005 × max(0, critRate − 100) ] × ExtraCriticalHitDamageMultiplier
```

- Base multiplier lowered from ×2.5 to ×1.25: `CritDamageIncrease` is now
  **0.25** (was 1.5).
- Linear crit-rate scaling is now **+0.005 per 1% Critical Rate above 100%**
  (was multiplicative: +0.025 per 1% at the old ×2.5 base).
- Critical hits are flat below 100% Critical Rate; there is no penalty for low
  crit rate.

| Critical Rate | Old multiplier | New multiplier |
|---:|---:|---:|
| ≤100% | ×2.50 | ×1.25 |
| 150% | ×3.75 | ×1.50 |
| 200% | ×5.00 | ×1.75 |
| 250% | ×6.25 | ×2.00 |
| 300% | ×7.50 | ×2.25 |

The per-attack `ExtraCriticalHitDamageMultiplier` still multiplies the result.
The new base and slope are applied to all generator presets and to the default
gameplay-tweak settings; existing saved `work/gameplay_tweaks.json` files should
set `CritDamageIncrease` to `0.25` to match.

## UI and text

- The full editor's Critical damage panel describes the new base and
  `+0.005× per 1% above 100%` scaling.
- The attribute-screen Critical Rate description now reads “Critical hits deal
  more damage, gaining +0.005× per Critical Rate above 100%.” in all shipped
  languages.
- Generator UI balance summaries show the ×1.25 base and +0.005× scaling.

## Versioning

- Application version: **1.4.10**.
- Pack revision: `_v1.4.10_P`.
- Linux desktop shortcuts point at a versioned executable, so rerun
  `install-desktop-entry.sh` from the new application folder after upgrading.

## Verification

- Solution build: succeeded.
- `dotnet test`: **37/37** passed.
- `tweaks-smoke`: passed; verified the new `Add / Multiply / FMax(Subtract(critRate, 100), 0)` bytecode shape and attribute text for scaling-only, addend-only and addend+scaling, then reverted `BP_BattleDamages` cleanly.
