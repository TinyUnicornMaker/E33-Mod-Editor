# T4 / T5 Boss Speed Audit — Normal and Hard presets

Analysis date: 2026-12-18. This was the pre-fix audit of the code and staged
enemy table outputs. **All seven issues below were addressed in 1.5.0** — see
[updates-1.5.0.md](updates-1.5.0.md) for the fixes and verification. Post-fix
summary: T4/T5 curve Speed averages **1.198×** the regular midpoint (floor
**1.12×**, minimum above the regular maximum band roll), Hard keeps the Normal
regular-speed schedule, Elites normalise their 1.5× Speed base, curve rows are
excluded from the regular buff, `Duolliste_P2` Speed is non-zero, HardOnly
archetype pins use the runtime tables, and effective stats use runtime combat
levels. This historical report remains as the baseline comparison.

## 1. Scope and model

- **Question:** why T4/T5 bosses can act less often than regular Nevrons.
- **Presets:** **Normal** = `GeneratorPresets.Expedition` (`Expedition Infinity`,
  seed 87694963) and **Hard** = `GeneratorPresets.Brutal` (seed 23035873).
  The only *speed* difference between them is the regular-enemy speed bonus:
  Hard scales that array by `1.5`. `ExtremeBossDefense` affects defence only.
- **Inputs:** `DT_jRPG_Enemies` (522 staged rows), the Normal/Hard archetype
  tables (`work/tables/DT_EnemyArchetype_*`), and the current
  `RandomizerKit` / `RegularEnemyBuffKit` / `GeneratorPresets` code.
  Staged runs are in `work/analysis/stage_Normal` and `stage_Hard`; helper
  metadata is in `work/analysis/speed_audit.json`.

**Normal vs Hard game-difficulty archetype tables:** Speed is identical at
every level 1–99 for every archetype (Regular, Elite, Boss, Alpha, Strong,
Weak, Elusive, Petank, OPBoss); the Hard archetype tables only raise HP and
attack. The speed gap between the Normal and Hard presets therefore comes
entirely from the regular-enemy speed buff.

### Effective speed formulas

```text
Curve boss (T4/T5 gate: isBoss && tier >= 4):
  SPD = spdShare x (5,000 + 10,000 x clamp((L - 21) / 78, 0, 1)^1.8)
  spdShare = sqrt(0.75 - atkShare^2 - defShare^2), floor 0.20
  default shares (0.70 atk / 0.30 def): spdShare = 0.4123
  balanced shares (0.50/0.50): spdShare = 0.50

Regular enemy:
  SPD = archetypeSpeed(L) x vanillaSpeedScaling x band[tier] x (1 + speedBonus[tier])
  Elite rows use the Elite archetype = 1.5x Regular base speed
  T4 band 1.20-1.50; T5 band 1.50-1.80

Preset regular speed bonuses:
           T1     T2     T3     T4     T5
Normal   +20%   +30%   +40%   +50%  +100%
Hard     +30%   +45%   +60%   +75%  +150%
```

T4/T5 bosses are absolute-pinned, so `BossSpeed` (the UI's default +100%
boss speed boost) is overwritten by the curve pass — see Issue 3 below.

## 2. Level sweep

The table below uses the **conservative** baseline vanilla Speed scaling = 1.0
and even band odds (the mid column is the midpoint of the random band). Actual
T4/T5 regular rows have vanilla Speed scaling: T4 min/median/mean/max =
0.80 / 1.00 / 1.09 / 1.50; T5 = 0.75 / 1.00 / 1.09 / 1.70, so many real rows
are faster than this baseline. `Elite` rows are 1.5× the regular base.

| Lvl | Tier | Reg base | Reg Normal (min–mid–max) | Reg Hard (min–mid–max) | Elite Normal (min–mid–max) | Elite Hard (min–mid–max) | Boss @0.20 | Boss @0.412 | Boss @0.50 |
|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 60 | T4 | 1,225 | 2,205–2,481–2,756 | 2,572–2,894–3,216 | 3,308–3,721–4,134 | 3,859–4,341–4,823 | 1,574 | 3,246 | 3,936 |
| 61 | T4 | 1,247 | 2,245–2,525–2,806 | 2,619–2,946–3,273 | 3,367–3,788–4,209 | 3,928–4,419–4,910 | 1,601 | 3,301 | 4,003 |
| 63 | T4 | 1,292 | 2,326–2,616–2,907 | 2,713–3,052–3,392 | 3,488–3,924–4,360 | 4,070–4,579–5,087 | 1,656 | 3,415 | 4,141 |
| 65 | T4 | 1,337 | 2,407–2,707–3,008 | 2,808–3,159–3,510 | 3,610–4,061–4,512 | 4,212–4,738–5,264 | 1,714 | 3,533 | 4,284 |
| 70 | T4 | 1,452 | 2,614–2,940–3,267 | 3,049–3,430–3,812 | 3,920–4,410–4,900 | 4,574–5,146–5,717 | 1,866 | 3,847 | 4,665 |
| 75 | T4 | 1,569 | 2,824–3,177–3,530 | 3,295–3,707–4,119 | 4,236–4,766–5,295 | 4,942–5,560–6,178 | 2,032 | 4,189 | 5,079 |
| 79 | T4 | 1,665 | 2,997–3,372–3,746 | 3,496–3,934–4,371 | 4,496–5,057–5,619 | 5,245–5,900–6,556 | 2,173 | 4,480 | 5,433 |
| 80 | T5 | 1,689 | 5,067–5,574–6,080 | 6,334–6,967–7,601 | 7,600–8,361–9,121 | 9,501–10,451–11,401 | 2,210 | 4,556 | 5,525 |
| 81 | T5 | 1,714 | 5,142–5,656–6,170 | 6,428–7,070–7,713 | 7,713–8,484–9,256 | 9,641–10,605–11,570 | 2,247 | 4,633 | 5,618 |
| 83 | T5 | 1,762 | 5,286–5,815–6,343 | 6,608–7,268–7,929 | 7,929–8,722–9,515 | 9,911–10,902–11,894 | 2,323 | 4,789 | 5,808 |
| 86 | T5 | 1,836 | 5,508–6,059–6,610 | 6,885–7,574–8,262 | 8,262–9,088–9,914 | 10,328–11,360–12,393 | 2,440 | 5,031 | 6,101 |
| 90 | T5 | 1,936 | 5,808–6,389–6,970 | 7,260–7,986–8,712 | 8,712–9,583–10,454 | 10,890–11,979–13,068 | 2,604 | 5,368 | 6,510 |
| 92 | T5 | 1,986 | 5,958–6,554–7,150 | 7,448–8,192–8,937 | 8,937–9,831–10,724 | 11,171–12,288–13,406 | 2,689 | 5,543 | 6,721 |
| 95 | T5 | 2,062 | 6,186–6,805–7,423 | 7,732–8,506–9,279 | 9,279–10,207–11,135 | 11,599–12,759–13,919 | 2,819 | 5,812 | 7,048 |
| 99 | T5 | 2,165 | 6,495–7,144–7,794 | 8,119–8,931–9,742 | 9,742–10,717–11,691 | 12,178–13,396–14,614 | 3,000 | 6,185 | 7,500 |

Full 1–99 sweep: `work/analysis/boss_speed_level_sweep.csv`.

### Share required to match regular enemies (same level, vsp = 1)

| Lvl | Tier | Normal min–mid–max share | Hard min–mid–max share |
|---:|---|---:|---:|
| 60 | T4 | 0.28–0.32–0.35 | 0.33–0.37–0.41 |
| 61 | T4 | 0.28–0.32–0.35 | 0.33–0.37–0.41 |
| 63 | T4 | 0.28–0.32–0.35 | 0.33–0.37–0.41 |
| 65 | T4 | 0.28–0.32–0.35 | 0.33–0.37–0.41 |
| 70 | T4 | 0.28–0.32–0.35 | 0.33–0.37–0.41 |
| 75 | T4 | 0.28–0.31–0.35 | 0.32–0.36–0.41 |
| 79 | T4 | 0.28–0.31–0.34 | 0.32–0.36–0.40 |
| 80 | T5 | 0.46–0.50–0.55 | 0.57–0.63–0.69 |
| 81 | T5 | 0.46–0.50–0.55 | 0.57–0.63–0.69 |
| 83 | T5 | 0.46–0.50–0.55 | 0.57–0.63–0.68 |
| 86 | T5 | 0.45–0.50–0.54 | 0.56–0.62–0.68 |
| 90 | T5 | 0.45–0.49–0.54 | 0.56–0.61–0.67 |
| 92 | T5 | 0.44–0.49–0.53 | 0.55–0.61–0.66 |
| 95 | T5 | 0.44–0.48–0.53 | 0.55–0.60–0.66 |
| 99 | T5 | 0.43–0.48–0.52 | 0.54–0.60–0.65 |

**Read this as:** on Normal at L99 a boss needs `spdShare >= 0.43` just to
match the slowest T4/T5 regular (vsp=1), `0.48` to match an average roll, and
`0.52` to beat the fastest band roll. On Hard those thresholds become
`0.54 / 0.60 / 0.65`. The default share is only `0.412`; the floor is `0.20`.

## 3. Nevron-level results

There are **122 pure T4/T5 curve rows** (82 native rows + 40 `BV_` boss-venue
clones; 59 T4 and 63 T5). Seven more curve rows are double-buffed by the
regular buff pass and are covered separately in Issue 4. `spdShare`
distribution: 29 rows at the 0.20 floor, 86 rows at or below the 0.4123
default, and 36 rows above it (28 at ≥0.50).

| Tier | Curve rows | Below regular min N | Below regular mid N | Below elite min N | Below regular min H | Below regular mid H | Below elite min H |
|---|---:|---:|---:|---:|---:|---:|---:|
| T4 | 59 | 16 | 16 | 37 | 18 | 20 | 40 |
| T5 | 63 | 46 | 50 | 59 | 51 | 55 | 63 |
| All | 122 | 62 | 66 | 96 | 69 | 75 | 103 |

The same comparison for the 82 native (non-venue-clone) curve rows:

- Normal: 40/82 below regular min, 44/82 below regular mid, 58/82 below elite min.
- Hard: 47/82 below regular min, 53/82 below regular mid, 63/82 below elite min.

Key ratios: **51% of all pure T4/T5 curve bosses are slower than the slowest
possible regular (vsp=1, min band) on Normal and 57% on Hard.** In T5 alone
that is **46/63 (73%) on Normal and 51/63 (81%) on Hard**; against T5 Elite
regulars it is 59/63 on Normal and **63/63 (100%) on Hard**.

### Slowest curve bosses relative to an average regular at the same level

| Boss | Tier/L | spdShare | Boss SPD | Reg min N/H | Reg mid N/H | Boss vs Reg mid N | Boss vs Reg mid H |
|---|---:|---:|---:|---:|---:|---:|---:|
| `QUEST_JudgeOfMercy` | T5/L80 | 0.200 | 2,210 | 5,067 / 6,334 | 5,574 / 6,967 | 0.40× | 0.32× |
| `WM_Petank_Alpha` | T5/L81 | 0.200 | 2,247 | 5,142 / 6,428 | 5,656 / 7,070 | 0.40× | 0.32× |
| `CFH_GrossTete` | T5/L83 | 0.200 | 2,323 | 5,286 / 6,608 | 5,815 / 7,268 | 0.40× | 0.32× |
| `RD_Creation` | T5/L91 | 0.200 | 2,646 | 5,883 / 7,354 | 6,471 / 8,089 | 0.41× | 0.33× |
| `RD_Creation_Alpha` | T5/L91 | 0.200 | 2,646 | 5,883 / 7,354 | 6,471 / 8,089 | 0.41× | 0.33× |
| `Duolliste_B` | T5/L99 | 0.200 | 3,000 | 6,495 / 8,119 | 7,144 / 8,931 | 0.42× | 0.34× |
| `Duolliste_P2` | T5/L99 | 0.200 | 3,000 | 6,495 / 8,119 | 7,144 / 8,931 | 0.42× | 0.34× |
| `FB_Dualliste_CleasTower` | T5/L99 | 0.200 | 3,000 | 6,495 / 8,119 | 7,144 / 8,931 | 0.42× | 0.34× |
| `SC_LampMaster_CleasTower` | T5/L99 | 0.200 | 3,000 | 6,495 / 8,119 | 7,144 / 8,931 | 0.42× | 0.34× |
| `SM_Portier_ALPHA` | T5/L99 | 0.200 | 3,000 | 6,495 / 8,119 | 7,144 / 8,931 | 0.42× | 0.34× |
| `VD_Osquio` | T5/L99 | 0.200 | 3,000 | 6,495 / 8,119 | 7,144 / 8,931 | 0.42× | 0.34× |
| `YF_Chevaliere_A_Alpha` | T5/L99 | 0.200 | 3,000 | 6,495 / 8,119 | 7,144 / 8,931 | 0.42× | 0.34× |
| `YF_Chevaliere_B_Alpha` | T5/L99 | 0.200 | 3,000 | 6,495 / 8,119 | 7,144 / 8,931 | 0.42× | 0.34× |
| `YF_Jar_ALPHA` | T5/L99 | 0.200 | 3,000 | 6,495 / 8,119 | 7,144 / 8,931 | 0.42× | 0.34× |

Named examples of the cliff:

- **T5 floor-share bosses (0.20, SPD 3,000 at L99):** `YF_Chevaliere_A_Alpha`,
  `YF_Chevaliere_B_Alpha`, `SM_Portier_ALPHA`, `YF_Jar_ALPHA`,
  `SC_LampMaster_CleasTower`, `FB_Dualliste_CleasTower`, `Duolliste_B`,
  `VD_Osquio`. Slowest T5 regular is 6,495 Normal / 8,119 Hard — the boss is
  **2.17× slower on Normal and 2.71× slower on Hard**. Against T5 Elite
  regular min (9,742 / 12,178) it is 3.25× / 4.06× slower.
- **T5 early-area floor-share boss:** `QUEST_JudgeOfMercy` (Blanche) L80 SPD
  2,210 vs regular 5,067–6,080 Normal / 6,334–7,601 Hard; `WM_Petank_Alpha`
  L81 SPD 2,247; `CFH_GrossTete` L83 SPD 2,323; `RD_Creation` and
  `RD_Creation_Alpha` L91 SPD 2,646.
- **T4 floor-share bosses:** L61 `MF_Boucheclier_ALPHA`, `MM_Braseleur_ALPHA`,
  `MM_Gargant` SPD 1,601 vs regular T4 min 2,245 Normal / 2,619 Hard;
  L65 `WM_Sprong` / `YF_Glaise_ALPHA` SPD 1,714 vs min 2,407 / 2,808;
  L69 `RC_Alicia` SPD 1,835 vs min 2,572 / 3,001.
- **Other T5 bosses also lose:** `CFH_LampMaster` L83 SPD 4,598 (share
  0.34) vs regular mid 5,815 Normal / 7,268 Hard;
  `CT_Boss_Paintress_CleaTower` L99 SPD 4,779 (share 0.32) vs 7,144 /
  8,931; `CFH_Goblu` L83 SPD 5,333 (share 0.41) vs 5,815 / 7,268;
  `CFH_Dualliste` L83 SPD 5,756 (share 0.45) vs 5,815 / 7,268.
- **T4 high-vsp regulars can also beat normal-share bosses:** a vsp-1.5
  T4 regular (e.g. `TS_PotatoBag_Ranger_Twilight` at L73) reaches ~4,766
  mid Normal / 5,540 mid Hard, above the default-share T4 boss ~4,188
  before random band variation; at L79 the same vsp-1.5 band is
  ~5,058 mid Normal / ~5,879 mid Hard vs default-share boss 4,480.

### Fast regular examples (T5, at row loot level)

| Regular row | Arch | vsp | Normal min–mid–max | Hard min–mid–max |
|---|---|---:|---:|---:|
| `T5_FB_Troubadour` | Regular | 1.70 | 11,042–13,250 | 13,802–16,562 |
| `T5_MF_Contorsionniste` | Elite | 1.00 | 9,744–11,693 | 12,180–14,616 |
| `T5_SC_Hexga` | Elite | 1.00 | 9,744–11,693 | 12,180–14,616 |
| `T5_YF_Chevaliere_A` | Regular | 1.50 | 9,742–11,691 | 12,178–14,614 |
| `T5_MM_Danseuse` | Regular | 1.30 | 8,444–10,132 | 10,554–12,665 |
| `VD_Barbasucette` | Strong | 1.50 | 8,262–9,914 | 10,328–12,393 |
| `RD_Contorsionniste` | Elite | 1.00 | 8,826–10,591 | 11,032–13,239 |
| `T5_FB_ChalierSpear` | Strong | 1.40 | 9,093–10,912 | 11,366–13,640 |

Full per-row values: `work/analysis/boss_speed_nevrons.csv` and
`work/analysis/boss_speed_regular_nevrons.csv`.

## 4. Issues found

### Issue 1 — T5 boss curve is too low for the regular speed buff/band (primary cause)

The absolute boss speed curve grows smoothly from L79 to L80, but regular
enemies cross the T4→T5 boundary at L80:
- regular band jumps 1.20–1.50 → 1.50–1.80 (+25%/+20%),
- regular speed bonus jumps +50% → +100% Normal (+33%) and +75% → +150%
  Hard (+43%),
- regular mid speed over the boundary: L79 2,707 Normal / 3,270 Hard →
  L80 5,574 Normal / 6,967 Hard, while default boss speed only moves
  4,480 → 4,556 (+1.7%).

The 0.20 share floor is also below the vanilla Boss archetype base at L99
(3,248): 14 T5 and 15 T4 rows are pinned at the floor (3,000 at L99; 1,574
at L60), so the curve actually makes low-speed builds slower than vanilla
bosses before any regular buff is considered. 86/122 pure curve rows have
share ≤ 0.4123. The pool budget (0.75) and 0.20 floor were designed around
attack/defence shares without accounting for the multiplicative regular
speed band and buff.

### Issue 2 — Regular speed buff stacks multiplicatively and includes Elites; Hard widens the gap

`RegularEnemyBuffKit.Apply` multiplies the staged `EnemyScaling.Speed` by
`1 + speedBonus[tier]` after `RandomizerKit` already multiplied it by the
tier band. Elite rows are included (`Elite` is not in the boss exclusion list),
and their base speed is already 1.5× Regular. The Hard preset scales the
speed bonus by 1.5, so regular enemies get **+16.7% speed at T4 and +25% at
T5** over Normal while boss curve targets are identical in both presets.
This is why the slow-boss count rises from 62→69 (min baseline) and 66→75
(mid baseline) between Normal and Hard.

### Issue 3 — `BossSpeed` (+100% default) is silently ignored by T4/T5 curve rows

In `RandomizeMonsterStats`, `factor *= s.BossSpeed` runs for every boss, but
the curve block later replaces `factor = curveTarget / archVal / cur` for
HP/ATK/Speed. For normal pure curve rows, staged effective speed equals the
curve target (ratio 1.0; the OPBoss mismatch and zero-scaling rows are
exceptions covered in Issues 5–6), not 2.0. The UI still labels this control
"Boss speed boost" / "Extra speed multiplier applied to bosses", and the
code comment says "every tier". `AbsoluteStatPins` Speed pins also skip the
multiplier. If the 2× multiplier were actually applied to curve targets, the
number of pure curve rows below the regular minimum would fall from 62 to 15
on Normal and 69 to 17 on Hard — still not a complete fix, but the control
is currently a no-op for exactly the T4/T5 bosses it is supposed to help.

### Issue 4 — Seven curve rows are double-buffed as regulars

`RegularEnemyBuffKit.IsRegularRow` only rejects `row.IsBoss &&
IsRealBossRow(...)`. It misses rows that are bosses through the
`WhiteNevronBoss` set while `IsBoss` is false, and it treats `IsBoss=true`
`Regular`-archetype rows as regular because `IsRealBossRow` returns false for
the Regular/Petank archetypes. `RandomizerKit` does put these rows on the
T4/T5 curve, so the curve pin lands first and the regular buff multiplies the
already-pinned Speed afterwards:

| Row | Tier | Curve/Target SPD | Buff N/H | Effective SPD N/H | Note |
|---|---:|---:|---:|---:|---|
| `QUEST_Danseuse_DanceClass` | T4 | 3,415 | ×1.50 / ×1.75 | 5,122 / 5,975 | curve row also treated as regular |
| `Quest_GestralSumo9999` | T5 | 500 | ×2.00 / ×2.50 | 1,000 / 1,250 | AbsoluteStatPins Speed = 500 |
| `FC_ChalierSword` | T4 | 4,480 | ×1.50 / ×1.75 | 6,721 / 7,841 | curve row also treated as regular |
| `FC_ChalierHammer` | T4 | 4,480 | ×1.50 / ×1.75 | 6,721 / 7,841 | curve row also treated as regular |
| `FC_ChalierSpear` | T4 | 4,480 | ×1.50 / ×1.75 | 6,721 / 7,841 | curve row also treated as regular |
| `QUEST_Danseuse_DanceClass_Clone` | T4 | 2,942 | ×1.50 / ×1.75 | 4,413 / 5,148 | curve row also treated as regular |
| `VD_GestralBalloon` | T5 | 3,859 | ×2.00 / ×2.50 | 7,717 / 9,647 | curve row also treated as regular |

Consequences: `FC_ChalierSword/Hammer/Spear` (White Chalier trio, T4) run at
~6,720 Normal / ~7,840 Hard instead of the documented 4,480; the Danseuse
parry trial and clone get the same T4 inflation; `VD_GestralBalloon` gets
~7,717 / ~9,648 instead of 3,859; and Ono Puncho (`Quest_GestralSumo9999`)
has its intentional absolute Speed pin of 500 raised to **1,000 Normal /
1,250 Hard** — a direct violation of its special-case rule.

### Issue 5 — Zero-scaling curve pin failure: `Duolliste_P2` Speed is 0

Vanilla `Duolliste_P2.EnemyScaling.Speed` is `0.0`. The curve branch only
sets `factor` when `cur > 0`, then multiplies the zero field by the leftover
band factor, so it stays **0.0** in both presets instead of the curve target
3,000. The defence branch already uses an absolute `SetNumber` for exactly
this reason; Speed still takes the multiplicative path. In-game this row has
effective Speed 0 rather than 3,000 (and `Duolliste_P2` is also one of the
`HardOnly_OPBoss` rows in Issue 6, but 0× any base is still 0).

### Issue 6 — `HardOnly_OPBoss` pin derivation uses a different archetype than the runtime resolver

Six Super-Boss rows have `EnemyArchetype = HardOnly_OPBoss`
(`Boss_Simon_ALPHA`, `Boss_LampMaster_ALPHA`, `Boss_Clea_ALPHA`,
`Duolliste_A`, `Duolliste_B`, `Duolliste_P2`). The pin code derives scaling
using the catalog archetype `SuperBoss` → resolved to the normal `Boss` table,
while `EnemyEffectiveStats.RuntimeArchetype` maps the row to `OPBoss_Hard`
(base Speed 4,330 vs 3,248 at L99 = **×1.333**). Thus their effective speed
is 1.333× the documented curve target (`Boss_Simon_ALPHA`: 11,139 → 14,850;
`Boss_Clea_ALPHA`: 8,258 → 11,009; `Duolliste_A`: 3,200 → 4,265;
`Duolliste_B`: 3,000 → 3,999; `Boss_LampMaster_ALPHA`: 5,562 → 7,415).
This makes these rows faster, not slower, but it breaks the documented
targets and is the same class of derivation/runtime mismatch flagged for HP
in `work/story-boss-stat-verdicts.md` (the OPBoss_Hard HP ratio is 19.23×).

### Issue 7 — Effective-stat helpers can misreport regular rows

For regular rows, `EnemyEffectiveStats.TryCompute` computes
`archetype[EncounterLevelForEnemy(rowLevel, tableLevel)] x scaling`, using the
row's template `Level` rather than the area/encounter level used at runtime
(`MM_Danseuse` template Level 35, catalog fight level 58/loot level 74;
`CFH_Mime` template 13, catalog fight level 83). The spoiler codex has a
separate `RuntimeLevel` path, but the full editor's Monsters grid uses
`TryCompute`; this makes regular enemy speeds look lower than they are in
game and can hide the boss/regular inversion in editor views. It is a
reporting issue rather than the cause of the in-game behaviour.

## 5. Suggested directions (for discussion, not applied)

- Decide whether the T4/T5 curve should be the sole speed authority or the
  `BossSpeed` multiplier should apply on top of curve targets; if applied,
  make the UI/description and exception rows consistent.
- Make `RegularEnemyBuffKit` and the curve gate share one boss/regular
  classification helper (including `WhiteNevronBoss`, curve rows, and
  `IsBossRow`); never buff a row that just received a curve or absolute pin.
- Fix curve pin assignment for zero-scaling fields (write an absolute
  `SetNumber` like the defence path, rather than only scaling nonzero
  values).
- Rebalance the speed pool against the actual regular multipliers: raise
  the T5 curve/floor (or lower the T4/T5 regular speed bonuses), account for
  Elites (1.5× base), and smooth the L80 discontinuity.
- Derive `HardOnly_*` pins with the same archetype resolver used at runtime
  (`Boss_Hard` / `OPBoss_Hard`) or confirm the intended target tables.

## 6. Reproduction artifacts

- `work/analysis/SpeedAudit/` — minimal C# harness that stages both presets,
  applies `RandomizerKit` + `RegularEnemyBuffKit`, and dumps row metadata.
- `work/analysis/speed_audit.json` — per-row metadata and staged scaling for
  Normal/Hard; `work/analysis/staged_Normal.json`, `staged_Hard.json`.
- `work/analysis/arch/` — dumped Normal and Hard archetype tables.
- `work/analysis/boss_speed_level_sweep.csv`, `boss_speed_nevrons.csv`,
  `boss_speed_regular_nevrons.csv` — full numeric tables.
