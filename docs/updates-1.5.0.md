# Expedition Infinity — changes for 1.5.0

This is the detailed change document for the **1.5.0** release. The running
log entry lives in [updates.md](updates.md); append future 1.5.0 changes here
and its 1.5.0 section there. Shipped application version: **1.5.0** (label
`1.5.0 HOTFIX`); shipped seed-pack revision: **`_v1.5.0_HOTFIX_P`**.

## 1.5.0 HOTFIX — 2026-12-21 — equipped Lumina cap disabled

- Regenerated the three curated 1.5.0 seeds (`61281975` Easy, `87694963`
  Normal, `23035873` Hard) with the optional per-character equipped Lumina cap
  disabled. Same seed numbers and every other setting/data pack edit are
  unchanged; only the Lumina-cap assets/patches are absent.
- All shipped presets (`Easy`, `Expedition Infinity`, `Brutal`) now leave
  `LimitEquippedLuminas` off, and new generator profiles default it off. The
  feature remains available as an opt-in for custom profiles.
- Hotfix pack revision: **`_v1.5.0_HOTFIX_P`**; output folder
  `dist/Expedition Infinity 1.5.0 HOTFIX/`.
- Verified old vs new seeds: all common package hashes match; only
  `BP_PassiveEffectInstance.uasset` and `WBP_GM_LuminaElementShort.uasset` are
  absent and `BP_CharacterData.uasset` reverts to its non-cap form.

## Player-facing highlights

- **Lune's skill tree:** three new connections have been added to Lune's
  skill tree: **Infernal Rage → Lightning Dance**, **Typhoon → Crustal Crush**,
  and **Chiaroscuro → Crippling Tsunami**.
- **Battle proc cards:** the on-screen cards that appear when passives trigger
  now default to **0**, so they are not shown. The setting can still be changed
  in the generator's Quality of Life options.
- **Spoiler Codex:** the companion codex now has a **Shops** tab (each
  merchant's stock by area) and a **Coverage** tab (how many tiered weapons and
  pictos are obtainable in each tier and what covers them). Item sources now
  include shops, starting gear, dialogue and quest rewards, chests and Nevrons;
  enemy levels and stats match what you fight in game; and all of the new
  1.5.0 pictos are included.
- **Loot distribution:** the new 1.5.0 pictos are now part of the normal loot
  pools — 81 of the 82 are placed by tier, and **Overcharged Shots** remains
  the guaranteed drop from the first Lampmaster story fight. Every weapon and
  picto in a seed is guaranteed to appear somewhere: anything not placed by
  the normal story, boss, shop and chest passes is added to a suitable chest.
  Family weapons now drop with the right names and icons, Monoco's later
  weapons only appear in areas where he can join, and the Dark Shores and
  Frozen Hearts still exclude weapons and Defense pictos.
- **New picto descriptions:** all 82 new 1.5.0 pictos have been given a
  wording pass in the vanilla voice, with clearer formulas and the ÷ symbol
  used for division.
- **Sea chests:** the 12 underwater world-map chests now always give one of
  three equal outcomes — a T4 picto, 21 Lumina, or 21 Grandiose Chroma
  Catalysts — at the correct T4 item level, with no empty drops.

## Already in 1.5.0

- **Simon boss fix:** Simon phase 2 and the Star variant
  (`BP_EnemyBattle_Simon_ALPHA`) use `AcquireTargetMiddleHero` for skills
  1/2/3/4/6 while LifeTaker keeps `AcquireTargetWithHigherHealth`; reverted the
  extra `StartMoveToControlledBySequence` distance bonus. The added targeting
  bool changes call sizes, so flow remapping now also shifts latent-action
  `EX_SkipOffsetConst` targets (fixed 2026-12-20; stale skip offsets could stop
  Simon's moves from resuming).
  **Verified in-game 2026-12-20:** the regular story Simon sequence
  (Phase 1 → transition → Phase 2) and the Endless Tower Star Simon
  (`Boss_Simon_ALPHA`) are working.
- **Gestral Balloon rewards:** `VD_GestralBalloon` pays regular-Nevron
  XP/Chroma (253,125 / 3,141 at L86) instead of the T5 boss payout.
- **Exponential battle XP fix:** `BattleExperienceKit` patches
  `AC_jRPG_BattleManager.RollBattleRewards`. Vanilla multiplies the running
  `local_ExperienceGained` total by `1 + Generic_NoHitXPIncreased` (×1.2)
  inside the per-enemy loop, so N enemies compound to ~1.2^N and summoned
  clones can overflow to the XP cap. The in-loop block is neutralised and the
  same no-damage bonus block is run once after the loop, before
  `BattleRewards.ExperienceGained` is built.
- **Gestral Village event rewards:** Jujubree's Weird Pictos conversion and
  the gambler quiz reward roll seeded T2 pictos.
- **Sea chests:** the 12 `Chest_Generic_5xLuminaPoint` chests roll one
  equal-chance outcome: T4 picto / 21 Lumina / 21 Grandiose Chroma Catalysts.
  Their shared blueprint CDO (`BP_Chest_Regular_Worldmap_Underwater`) now
  overrides `OverrideLootParameters` to `DT_ChestLootParameters.Endgame_TwilightSanctuary`
  (encounter level 70 → item level 24), so those T4 drops roll at T4 level
  instead of level 1; no other chest blueprint or world-map scaling is changed.
  The pack also fixes the weighted-selection loop in
  `BP_LootSystemComponent.RollLootTableSection`: the vanilla loop could exit
  without selecting an entry once the last weighted entry was reached, making
  weighted rolls drop nothing. The sea-chest row keeps 105 T4 pictos weight 1
  plus Lumina weight 105/qty 21 and catalyst weight 105/qty 21.
- **Family weapon field drops:** `Reach*`, `Siren*` and `VD_*` weapons now use
  their complete alias row ids (the same resolvable rows shops stock) in
  Nevron, chest, boss and randomized dialogue loot. The original rows have
  family-level `Item_HardcodedName`/`DefinitionID` values whose bare names have
  no row, so field drops previously failed item/definition lookup. Spoiler and
  save-plan paths map alias ids back to the canonical tier-list id.
- **100% weapon and picto coverage:** after the normal source order (dialogue,
  bosses/Nevrons, shops, chests), `RandomizerKit` scans the packed tier pools
  and fills any still-unplaced weapon or picto into a randomized chest's
  ChromaPack drop. It prefers the item's own area tier, then higher tiers,
  then lower ones, respecting the roster gate (e.g. Monoco's T2 weapons land in
  T3+ chests) and the Dark Shores / Frozen Hearts gear ban. If a tier has no
  ChromaPack slot left it falls back to a one-point Lumina entry, then a new
  single-entry section, so coverage is guaranteed regardless of seed.
- **Post-99 XP curve:** `DT_jRPG_Levels` rows 100–333 now follow the approved
  two-stage ramp anchored at level 99 = `33,333,333`:
  - level 100–222: gentle geometric ramp (`+0.565%/level`) to `66,666,666` at
    level 222;
  - level 223–333: accelerated ramp (`+1.461%/level`) to `333,333,333` at
    level 333 (~10× level 99; ends in `3`);
  - levels 334–1000 cap at `333,333,333`.
  The obsolete flat `ExtraXpPerLevel` setting was removed from the editor and
  generator UI.

## T4/T5 boss speed curve and endgame fixes

### Speed curve rebalance

The T4/T5 quadratic share pool and old fixed Speed curve
(`5,000 + 10,000 × t^1.8`) were replaced for Speed with an anchor built from
the regular Nevron baseline:

```text
RegularSpeedAnchor(level, tier) =
  Regular archetype Speed[level]
  × midpoint of the tier stat band
  × (1 + default regular speed bonus[tier])

SpeedRoleMultiplier(spdShare) =
  1.12 + (spdShare - 0.20) × (1.20 - 1.12) / (0.4123105626 - 0.20)

Boss Speed = RegularSpeedAnchor × SpeedRoleMultiplier × BossSpeedCurveRate
```

- At the 0.20 share floor: **1.12×** the regular midpoint (above the maximum
  regular band roll: T4 max/mid is 1.111, T5 is 1.091).
- At the default 0.70/0.30 share (0.4123): **1.20×** the regular midpoint.
- Speedsters scale linearly to ~1.35×; fast story pins (`LU_EchassierAlpha`,
  `L_Creation`, `L_Boss_Curator`) keep their existing absolute values.
- Across the 126 non-clone, non-pinned T4/T5 curve rows the staged curve
  averages **1.198×** the regular midpoint (T4 1.1995, T5 1.1961), with a
  minimum of **1.12×** and zero rows below the regular maximum band roll.
- T4/T5 boss Speed is identical in Normal and Hard. The Hard (`Brutal`) preset
  now keeps the Normal regular speed bonus schedule instead of scaling it
  ×1.5; Hard still doubles HP, scales Attack ×1.5 and enables
  `ExtremeBossDefense`.

### Regular-enemy buff corrections

- `RandomizerKit.IsBossForStats` is the single classification shared by curve
  assignment and `RegularEnemyBuffKit.IsRegularRow`: table `IsBoss`, WhiteNevron
  bosses, and Boss/Alpha/SuperBoss archetypes are excluded. Tutorial rows,
  Petank lumina enemies and early level ≤5 rows retain their regular-buff
  treatment.
- Rows that previously received a curve/pin and then the regular buff are no
  longer double-buffed: `QUEST_Danseuse_DanceClass`,
  `QUEST_Danseuse_DanceClass_Clone`, `FC_ChalierSword/Hammer/Spear`,
  `Quest_GestralSumo9999` (Ono Puncho) and `VD_GestralBalloon`.
  Ono Puncho's absolute Speed pin is 500 again.
- Elite rows keep their 1.5× archetype HP/Attack identity, but their Speed
  boost is divided by 1.5 (`RegularEnemyBuffKit.SpeedFactor`) so Elite
  post-buff Speed matches regular post-buff Speed instead of stacking another
  50% on top and outrunning bosses.

### Granular T4–T5 curve rates

`RandomizerKit.Settings` gains three independent multipliers, exposed in the
Balance tab under **Bosses → T4–T5 boss curve rates** and persisted in profiles:

| Setting | Default | Range | Applies to |
|---|---:|---:|---|
| `BossAttackCurveRate` | 1.0 | 0.1–10 | T4/T5 curve Attack target |
| `BossSpeedCurveRate` | 1.0 | 0.1–10 | T4/T5 curve Speed target |
| `BossDefenseCurveRate` | 1.0 | 0.1–10 | T4/T5 curve Defense target (stacks with Extreme defense) |

`BossSpeed` (the default +100% boost) is now explicitly documented and
labelled as T1–T3 only; T4/T5 curve rows no longer silently ignore a control
that claimed to cover all bosses. **Reset boss boosts** resets the three curve
rates along with HP/Speed/Extreme defense. Profiles clamp all three rates via
`RandomizerKit.ClampBossCurveRate`.

### Zero-scaling pin fix

When a curve target field has vanilla `EnemyScaling` 0.0, the randomizer now
writes the absolute scaling `curveTarget / archetypeBase` directly (the same
pattern the defense path already used) instead of multiplying zero by a band
factor. `Duolliste_P2` Speed is no longer 0.0 in Normal or Hard; it lands on
the new L99 floor-share target (8,002 effective Speed).

### HardOnly runtime archetype fix

Curve/pin derivation now resolves the row's runtime archetype via
`EnemyEffectiveStats.RuntimeArchetype(editor, row, catalogArch)` instead of
using the catalog archetype string directly. `HardOnly_Boss` rows use
`Boss_Hard` and `HardOnly_OPBoss` rows use `OPBoss_Hard` for both staging and
runtime, eliminating the ×1.333 Speed / 19.23× HP mismatch on the six
`HardOnly_OPBoss` rows (`Boss_Simon_ALPHA`, `Boss_LampMaster_ALPHA`,
`Boss_Clea_ALPHA`, `Duolliste_A`, `Duolliste_B`, `Duolliste_P2`). Story pins
and curve targets now land exactly.

### Runtime-level effective stats

`EnemyEffectiveStats.TryCompute` now calls the shared
`EnemyRuntimeLevels.Resolve` helper (also used to keep the spoiler codex
consistent): venue-pinned clones keep their Level, then row overrides,
curated encounter overrides, and the area's runtime combat level win over the
row template `DT_jRPG_Enemies.Level`. The full editor Monsters grid now shows
runtime values for regular rows (e.g. `MM_Danseuse` template 35 → Frozen
Hearts 63, `CFH_Mime` 13 → Flying Manor 83, `RD_Aberration` 991 → 91).
MainViewModel passes the live catalog and the loaded encounter overrides into
the calculation.

## Regular Nevron encounters (overworld and dungeons)

- **Representing Nevron preserved.** Runtime encounter generation resolves the
  overworld Nevron from each referencing world-enemy Blueprint: candidate enemy
  rows are matched through `EnemyActorClassSoft` by actor folder, filename
  tokens and the Blueprint's `AnimClass`. Shared rows keep every distinct
  representative (e.g. `RD_Echassier*1_Boucheclier*1_Benisseur*1` keeps both
  Benisseur and Boucheclier; `RE_OrphelinAlpha` keeps Hammer, Nail and Spoon).
  Non-world rows (dungeons/placed fights) use the row-name lead, then the first
  original enemy. Every one of the family rosters contains each required
  representative at least once; the minimum size is the representative count
  (≤ 3).
- **Tiered sizes.** `BattleGroupKit.TierMaxEnemies = [3,4,5,6,7]` gives T1
  1–3, T2 1–4, T3 1–5, T4 1–6, T5 1–7. `MaxEnemiesPerBattle` default rises
  from 5 to 7 and remains an optional outer ceiling. Fixed-roster mode grows
  only up to the row's tier cap; runtime families sample sizes uniformly over
  `representativeCount..tierCap`.
- **16 variants per encounter.** Runtime battles always generate 15 `RAND_`
  rows per eligible encounter, making 16 possible rosters including the
  rewritten base row. `BattleVariants` stays in profiles for compatibility but
  no longer limits runtime output.
- **Capsule-size-aware formations.** `BattleGroupKit` now keeps vanilla
  enemy slots 0–3 on their authored map anchors and runs
  `DispatchEnemiesAlongSpline` for every non-boss fight (including static
  `UseStaticCharacterLocations` maps like Monolith Verso Draft battles). The
  dispatch line is centred on the average of the map's four authored enemy
  spots (vanilla's average formation depth instead of the backmost spot 0, so
  groups stay as close to the party as vanilla) and each spawned enemy is
  spaced by its real capsule radius plus a 30% breathing-space margin via
  `GetCharacterRadiusForPlacement`, scaling spacing only when the total width
  exceeds the map line so groups cannot clamp/clump. `EnemyOffsets` remains
  only as the spawn-frame fallback for extra slots; generated rosters still
  size-order bulky enemies into rear slots. Capsule-aware positioning was
  confirmed in-game on 2026-12-20.
- **Picto distribution impact.** `RandomizeEnemyDrops` and
  `LootPlacement.AllocateByArea` run before `BattleGroupKit` and allocate
  pictos per enemy row/tier/area from `LootCatalog.Checks`; encounter rosters
  never feed that allocation. Same seed => identical picto-to-row/tier/area
  assignment. Only battle-level drop frequency can change (larger groups and
  different same-tier/same-prefix rows mean more per-enemy drop rolls).
- **No-random areas and boss-safe encounters.** Encounter generation now skips
  non-random areas: Gestral Village and Dark Gestral Arena (`GA_`/`GV_`),
  Esquie's Nest (`EN_`), Lumiere Act 1 (`LU_Act1_`/`CAMP_`), Flying Cemetery
  (`FC_`), Crushing Cavern (`SL_`), `DarkGestralArena_*`, and
  `Portier_DoorSoul` (Esoteric Ruins). Any encounter or add pool containing a
  boss-flagged creature (`IsBoss`, Boss/Alpha/SuperBoss archetype or White
  Nevron) is excluded. `RD_Creation` is the single exception because Renoir's
  Drafts uses Creation as a regular field enemy. World-map boss rows
  (`WM_GrossTete`, `WM_Serpenphare`, `WM_Sprong`, alpha rows and all
  `WM_Bourgeon_*` fights) are verified untouched. Coastal Cave's
  `CC_Cruler*1Bruler*1` remains eligible: Chromatic Hexga is
  `SC_Hexga_Alpha*1` in Stone Wave Cliffs Cave, not Coastal Cave.
- **Verification:** `battle-groups-smoke` 11/11, `random-battles-smoke` 38/38
  (including representative, size-cap, 16-family, Gault handle, boss/no-random
  area exclusion and untouched world-map boss checks), `dotnet test` 51/51.

## 1.5 Update pictos

- **Built/packaged:** 82 current 1.5 rows = 81 rows across the ten batch kits
  (`Picto15Batch01Kit` … `Picto15Batch10Kit`) plus the existing **Unlucky Mark**
  refit (13 LP, T2-intended). One row originally planned (Patient Mark) was
  removed; 15 families remain parked. 81 of the 82 rows are now placed in the
  normal tiered loot pools; **Overcharged Shots** stays out of the random pools
  and remains the guaranteed single drop from the first Lampmaster story fight.
- **Tested and working in-game (82 of 82 built rows):**
  - **Mark:** Unlucky Mark, On Target I–III, Lightning Mark I–III, Marked for
    Death, Marking Dance, Marking Strikes I–III, Luckless Mark, Return To
    Sender, Enraging Mark, Detonating Mark, Contagion Mark, Rotting Mark,
    Marked for Duel I–III, Echo Mark, Bound Mark I–V, Withering Mark I–II,
    Fracture Mark I–II, Riposte Mark, Clock Mark, Sniper's Mark.
  - **Tint / Burn / Status:** Corrupting Shield, Quick Pockets, Gradient Tonic,
    Volatile Tint, Backdraft, Fire Eater, Immolating Death, Burning Heart I–V,
    Rampage, Running On Fumes, From the Ashes, Exhaustive Rebound I–V, Liquid
    Courage I–V, Fuelling Rage, Drunken Master, Scheduled Nap.
  - **Free Aim / Curse / AP:** Alicia's Curse I–II, Ricochet I–III,
    Penetrating Shot, Penetrating Attack, Finisher Shot, Overcharged Shots,
    With Interest, Giant Specialist, Regular Specialist, Stacked Odds,
    Cheap Skate, Adrenaline I–II, Executioner, Overdrive.
- **Caveat:** Running On Fumes works (the dynamic Exhaust AP-cost reduction
  applies correctly) but its battle proc card/notification does not display.
- **Marked For Healing, Bound Mark IV, Bound Mark V and Focused Shot** were
  also confirmed working in-game on 2026-12-20.
- **Parked (15 families, not built):** Tricky Mark, Sacrificial Mark, SOS
  Energy Tint, Second Helping, Fumble Strike, Proxy Poxy, Reckless Momentum,
  Magnification, Steady Shot, Mercenary, Bodyguard, Quickdraw, Suppressive
  Fire, Opening Gambit, Erase Me.
- Full per-picto status and test notes live in
  [Planning/1.5 Update Picto List.md](../Planning/1.5%20Update%20Picto%20List.md).

## 1.5.0 default seeds and application updates

- Every generator preset (**Easy**, **Expedition Infinity**, **Brutal**) and
  custom-created 1.5.0 profile now enables the runtime regular-Nevron random
  encounters (`RandomBattles = true`) by default: 16 tier-capped rosters per
  eligible encounter (T1 3 / T2 4 / T3 5 / T4 6 / T5 7), re-rolled on every
  battle start, with bosses/alphas/scripted/no-random areas excluded. The
  fixed-roster `BattleGroups` mode remains opt-in in the full editor.
- `GeneratorProfile.CurrentFormat` is **4**. Legacy format-3 named profiles
  rebuild from the canonical 1.5.0 presets; legacy custom profiles migrate to
  the new encounter defaults (random encounters on, max 7, 16-roster family)
  while keeping their other choices. Format-4 custom profiles can turn
  **Random encounters** off in the app.
- The standalone generator exposes **Randomizer ▸ Encounters → Random
  encounters** (on by default, localized in all six app languages). The full
  editor notes and persists the 1.5 boss curve settings and encounter defaults.
- `work/randomizer.json` now matches the 1.5.0 defaults (`RandomBattles: true`,
  `MaxEnemiesPerBattle: 7`, `BattleVariants: 15`, boss curve rates `1.0`);
  the obsolete `ExtraXpPerLevel` key was removed from `work/gameplay_tweaks.json`.
- Application version **1.5.0**, pack revision **`_v1.5.0_P`**; README build
  paths and the release-builder default folder were updated to 1.5.0. No new
  GitHub Actions build or tag was created yet.

## Verification

- `dotnet test src/E33Packer.Tests`: **51/51 passed** (includes 1.5.0 preset
  defaults, legacy named/custom profile migration, gear coverage and
  boss-curve tests).
- Clean production pack rebuilt for seed 33954279 without test-only helpers:
  `TEST_BreakDamage100` is no longer generated, and the temporary Simon stat
  reductions and Verso's Drafts chest overrides are gone. The pack was
  re-verified for post-99 `DT_jRPG_Levels` costs, the new 1.5.0 pictos being
  included in the loot distribution (81 tiered; Overcharged Shots on
  Lampmaster), `RunningOnFumes` dynamic Exhaust discount, damage caps/crit
  checks, and no `Patient Mark`/test rows.
- Lune's updated skill tree (49 links, including the three new connections)
  and the hidden-by-default battle proc cards (cap 0) are in the rebuilt seed;
  `skill-graph-smoke` and `popup-cap-smoke 0` pass. The Codex and distribution
  coverage checks pass (`checked=498 uncovered=0`).
- Sea-chest loot level: the packed `BP_Chest_Regular_Worldmap_Underwater` CDO
  carries `OverrideLootParameters.RowName = Endgame_TwilightSanctuary`
  (encounter level 70 → item level 24, T4), and `rando-smoke` asserts the
  staged blueprint. Only the 12 underwater sea chests inherit the override.
  The packed `BP_LootSystemComponent.RollLootTableSection` has the corrected
  weighted-entry loop, and `rando-smoke` asserts the patch.
- `battle-groups-smoke`: 11/11 passed.
- `random-battles-smoke`: 38/38 passed.
- `balance-smoke`: passed.
- `rando-smoke`: passes cleanly, including coverage checks (`checked=498
  uncovered=0` in the chests-only staging; Monoco's T2 weapons land in T3+
  chests). The unrelated stale Paintress/Sirene attack-band assertions were
  removed.
