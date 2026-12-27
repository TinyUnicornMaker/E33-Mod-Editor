# Expedition Infinity — running update log

This is the permanent, newest-first chain of every recorded Expedition Infinity
update. Each entry links to the detailed change document where one exists.
Version tags in this repository begin at `v1.3.3`; the pre-tag history is noted
at the bottom.

## 1.5.3 — 2026-12-27 — Robust donor extraction and place-name fallback

**Detail:** [updates-1.5.3.md](updates-1.5.3.md) ·
[release notes](release-notes-1.5.3.md)

- **Program-only release** for Windows x64 and Linux x64; no seed-pack bundle
  is included.
- `PlaceNameLevelsKit` now warns and skips missing/unreadable `ST_LevelData`
  donor data or missing place-name keys instead of aborting the seed build.
- Donor extraction now verifies that single-asset filters actually produced a
  usable asset; a zero-output extraction raises a clear error and leaves the
  cache incomplete instead of silently reporting success.
- Application version **1.5.3**; generated pack revision `_v1.5.3_P`.

## 1.5.2 — 2026-12-26 — Place-name levels, Traditional Chinese and Hard defense tuning

**Detail:** [updates-1.5.2.md](updates-1.5.2.md) ·
[release notes](release-notes-1.5.2.md) ·
[seed differences](seed-differences-1.5.2.md)

- Added **place-name level indicators**: area names show their current
  Expedition Infinity level (`Spring Meadows (LVL 3)`, `Frozen Hearts (LVL 79)`,
  `Lumière (LVL 99)`). **Endless Tower** is the only range exception:
  `Endless Tower (LVL 55-99)`. Places without a combat level keep their vanilla
  names (no `LOOT`/`GAME` labels).
- Added **Traditional Chinese (`繁體中文`)** as a seventh supported language
  for the generator UI and game language packs, with its own
  `Languages/zh-Hant/zz_ExpeditionInfinity_v1.5.2_zh-Hant.pak` built from the
  game's official `zh-Hant/Game.locres`.
- **Hard T4–T5 boss defense tuning:** the extreme defense curve now ramps from
  1× at the T4 floor to **10×** at level 99 (down from 30×). Hard Act III
  Renoir is 114,301,440 defense; Hard super bosses are 34.6M–124.6M.
- Regenerated Easy/Normal/Hard seed packs with the same curated seed numbers
  (`61281975`, `87694963`, `23035873`) under the new `_v1.5.2_P` revision, plus
  the Windows and Linux 1.5.2 generator builds.
- Application version **1.5.2**; generated pack revision `_v1.5.2_P`.

## 1.5.1 — 2026-12-23 — Lune Light-stain substitution toggle

**Detail:** [updates-1.5.1.md](updates-1.5.1.md) ·
[release notes](release-notes-1.5.1.md)

- Program-only release for Windows x64 and Linux x64; no seed-pack bundle.
- Adds **Quality of Life → Light stains → Restore Light-stain substitution for
  Lune**. Off by default in shipped presets; toggling marks the profile Custom
  and is saved in generator profiles.
- On restores vanilla Light-stain substitution for eligible Lune moves.
  Elemental Genesis, Elemental Cataclysm and Mayhem stay strict.
- Ultima Noir always requires and consumes 4 hard Dark stains; the toggle never
  switches it to Light substitution.
- Application version **1.5.1**; generated pack revision `_v1.5.1_P`.

## 1.5.0 — 2026-12-18 — Simon boss fix, T4/T5 boss speed curve and curve controls

**Detail:** [updates-1.5.0.md](updates-1.5.0.md)

### 1.5.0 HOTFIX — 2026-12-21 — equipped Lumina cap disabled

- Regenerated the 1.5.0 Easy/Normal/Hard seeds as **`_v1.5.0_HOTFIX_P`** with
  the per-level equipped Lumina cap disabled. Same seed numbers and all other
  settings/content unchanged.
- Presets and new-profile defaults now leave `LimitEquippedLuminas` off; the
  optional cap remains available to custom profiles.
- Seed packs: `dist/Expedition Infinity 1.5.0 HOTFIX/` and its `.zip`.

### Player-facing highlights (2026-12-20)

- **Lune's skill tree:** three new connections have been added: **Infernal
  Rage → Lightning Dance**, **Typhoon → Crustal Crush**, and **Chiaroscuro →
  Crippling Tsunami**.
- **Battle proc cards:** the cards that pop up when passives trigger now
  default to **0**, so they are not shown. The Quality of Life setting can
  still turn them back on.
- **Spoiler Codex:** the codex now includes a **Shops** tab (merchant stock by
  area), a **Coverage** tab (how many tiered weapons and pictos are obtainable
  per tier and what covers them), and fuller item sources — shops, starters,
  dialogue and quest rewards, chests and Nevrons. Enemy levels and stats match
  in-game values, and the new 1.5.0 pictos are included.
- **Loot distribution:** the new 1.5.0 pictos are now in the normal loot pools
  — 81 of the 82 are tiered, and **Overcharged Shots** remains the guaranteed
  drop from the first Lampmaster story fight. Every weapon and picto in a seed
  is guaranteed to appear somewhere, with leftover items added to suitable
  chests. Family weapons drop with the right names and icons, Monoco's later
  weapons only appear after he can join, and the Dark Shores and Frozen Hearts
  still exclude weapons and Defense pictos.
- **New picto descriptions:** all 82 new 1.5.0 pictos have been given a
  wording pass in the vanilla voice, with clearer formulas and the ÷ symbol
  used for division.
- **Sea chests:** the 12 underwater world-map chests now always give one of
  three equal outcomes — a T4 picto, 21 Lumina, or 21 Grandiose Chroma
  Catalysts — at the correct T4 item level, with no empty drops.
- Fixed **Simon** in phase 2 and the Star variant (`BP_EnemyBattle_Simon_ALPHA`):
  - Skills 1/2/3/4/6 now use `AcquireTargetMiddleHero` so targeting stays
    centred while the game's target-acquisition side effects still run. This
    keeps `TargetedCharacters` / `TargetedCharacter`, defense controls and the
    reaction system in sync with the chosen hero, fixing his moves facing and
    hitting the wrong direction/target.
  - LifeTaker keeps its `AcquireTargetWithHigherHealth` targeting.
  - Reverted the extra `StartMoveToControlledBySequence` distance bonus, which
    pushed Simon past the authored phase 2 / Star stand-off positions and made
    the camera clip through the ground.
  - **Verified in-game 2026-12-20:** the regular story Simon sequence
    (Phase 1 → transition → Phase 2) and the Endless Tower Star Simon
    (`Boss_Simon_ALPHA`) are working.
- The Verso's Drafts balloon Gestral (`VD_GestralBalloon`) no longer pays the
  T5 boss XP/Chroma payout; its rewards now match a regular Nevron kill in the
  area (253,125 XP / 3,141 Chroma at L86).
- Fixed the vanilla exponential XP bug in
  `AC_jRPG_BattleManager.RollBattleRewards`: the `Generic_NoHitXPIncreased`
  bonus (×1.2) was applied to the running total inside the per-enemy loop, so
  defeating N enemies compounded it to ~1.2^N (clone-heavy fights could hit the
  XP cap). The bonus now runs once after the enemy loop.
- Gestral Village event-based picto rewards now use the seeded T2 picto pool
  like any other randomized drop:
  - Jujubree's Weird Pictos conversion (`BP_Dialog_Merchant_GV_GestralBazar1`,
    vanilla `AugmentedAim`) now rolls a T2 picto.
  - The gambling quiz reward (`BP_Dialogue_GV_GestralGambler`, vanilla
    `Roulette`) now rolls a T2 picto.
- Sea chests (the 12 underwater world-map treasures sharing
  `Chest_Generic_5xLuminaPoint`) now roll one equal-chance outcome instead of
  5 Lumina: a T4 picto, 21 Lumina, or 21 Grandiose Chroma Catalysts
  (33.33% each, one draw per chest). Their shared
  `BP_Chest_Regular_Worldmap_Underwater` CDO now sets `OverrideLootParameters`
  to `Endgame_TwilightSanctuary` (encounter level 70 → item level 24), so the
  T4 drop rolls at T4 level instead of level 1; only those 12 sea chests are
  affected. The pack also patches `BP_LootSystemComponent.RollLootTableSection`
  to fix the weighted-entry loop that could exit without selecting an entry
  (making weighted rolls drop nothing); the sea-chest row remains 105 T4
  pictos weight 1 + Lumina weight 105/qty 21 + catalyst weight 105/qty 21.
- Post-99 XP now follows the approved two-stage curve instead of a flat
  `33,333,333` per level: L100–222 ramps gently to `66,666,666`, then L223–333
  accelerates to `333,333,333` at level 333 (~10× L99); levels 334–1000 cap at
  `333,333,333`. The old `ExtraXpPerLevel` UI setting was removed.
- **Regular Nevron encounters (overworld and dungeons):**
  - Every generated roster keeps the encounter's representing Nevron at least
    once. Overworld rows use the referencing world-enemy Blueprint's actor
    folder and name/animation tokens to identify the Nevron; shared rows (e.g.
    Benisseur + Boucheclier) keep every distinct representative. Dungeon rows
    fall back to the row-name lead, then the first original enemy.
  - Encounter sizes are capped by tier: **T1 3, T2 4, T3 5, T4 6, T5 7**.
    `MaxEnemiesPerBattle` default is now 7 (outer ceiling); runtime variants
    sample every valid size uniformly.
  - Every eligible encounter gets **16 possible rosters** (rewritten base row +
    15 `RAND_` variants). Enemy groups use the capsule-size-aware dispatch line
    centred on the authored enemy formation (vanilla average depth, not the
    backmost spot) with 30% extra breathing room between enemies, scaling down
    only when a group would exceed the map line.
  - Picto distribution is unchanged for a given seed: loot allocation runs
    before encounter rewriting and is keyed per enemy row/tier/area, so no
    picto is added, removed or re-tiered. Only in-game drop frequency can rise
    because fights can contain more enemies.
  - Verification: `battle-groups-smoke` 11/11, `random-battles-smoke` 38/38,
    `dotnet test` 51/51.
- **Encounter exclusions follow-up:** removed non-random areas from encounter
  generation (`GA_`/`GV_` Gestral Village and Dark Gestral Arena, `EN_` Esquie’s
  Nest, `LU_Act1_`/`CAMP_` Lumiere Act 1, `FC_` Flying Cemetery, `SL_` Crushing
  Cavern, `DarkGestralArena_*`, and `Portier_DoorSoul` in Esoteric Ruins).
  Battles containing any boss-flagged creature are now skipped in both base
  and added-enemy pools; `RD_Creation` is the sole allowed exception in
  Renoir’s Drafts. World-map boss rows (including `WM_GrossTete` and all
  `WM_Bourgeon_*`) are verified untouched. Coastal Cave remains eligible
  because the Chromatic Hexga fight is `SC_Hexga_Alpha*1` in Stone Wave Cliffs
  Cave, not Coastal Cave.
- Fixed family weapon drops (`Reach*`, `Siren*`, `VD_*`) from Nevrons, chests,
  bosses and randomized dialogue grants: field loot now writes the complete
  alias row ids (`Reacherim_1_Shop`, `VD_Maelle_1_Shop`, etc.) just like shops,
  so item → `Item_HardcodedName` → `DT_WeaponDefinitions` → icon all resolve.
  Spoiler/source and save-plan views map aliases back to the canonical tier id.
- **100% weapon and picto coverage:** after the normal dialogue → bosses /
  Nevrons → shops → chests distribution, any packed tier-pool weapon or picto
  still unplaced is written into an existing ChromaPack chest drop in a
  compatible area tier (same tier first, then nearby tiers; one-point Lumina
  is the fallback if chroma slots run out, then a new single-entry section).
  Roster-gated weapons only use tiers where their owner can be recruited, so
  Monoco's T2 weapons are covered in T3+ chests, and Dark Shores / Frozen
  Hearts never receive weapons or Defense pictos. `rando-smoke` verifies all
  non-fixed tiered gear appears in a chests-only staging.
- Removed the stale `rando-smoke` assertions that expected Paintress physical /
  magical attack and Sirene physical attack to match old doubled T3 attack
  bands; the remaining Paintress/Sirene HP, XP, Chroma, defense and Speed
  assertions stay.

### T4/T5 boss speed curve and endgame fixes (1.5.0)

- **T4/T5 boss Speed curve rebuilt around regular Nevrons.** Boss Speed is now
  anchored to the level/tier regular speed baseline (Regular archetype Speed ×
  mid stat band × default regular speed bonus) instead of the old 5,000–15,000
  scale: 0.20 share floor = **1.12×** the regular midpoint (above the maximum
  regular band roll), default 0.4123 share = **1.20×**, speedsters up to
  ~1.35×. Average across the T4/T5 curve roster is **~1.198×** regular midpoint;
  minimum is **1.12×**. Works for both Normal and Hard.
- **Hard no longer widens the speed gap.** The Hard (`Brutal`) preset keeps the
  Normal regular-speed bonus schedule (HP remains 2×, Attack remains 1.5×,
  extreme T4–T5 defense stays on).
- **Elites no longer stack the regular speed boost on their 1.5× base.**
  `RegularEnemyBuffKit.SpeedFactor` divides the Elite archetype's 1.5× Speed
  base back out of the regular speed boost so Elite and regular post-buff
  speeds match instead of Elites outrunning T4/T5 bosses.
- **Regular buff classification unified with the curve gate.** Bosses, alphas,
  WhiteNevronBoss rows and `IsBoss` Regular-archetype rows (e.g. White Chalier
  trio, Danseuse parry trial/clone, Gestral Balloon, Ono Puncho) are no longer
  double-buffed after receiving a curve/pin. Ono Puncho's absolute Speed pin
  is restored to **500** (was 1,000/1,250 after the stray T5 regular buff).
- **New granular T4–T5 boss curve rates:** `BossAttackCurveRate`,
  `BossSpeedCurveRate`, `BossDefenseCurveRate` (0.1–10×, default 1.0) in
  `RandomizerKit.Settings`, profiles, and the Balance tab under **Bosses →
  T4–T5 boss curve rates**. `BossSpeed` is now explicitly T1–T3 only and its
  UI tooltip says so; all three curve rates reset with **Reset boss boosts**.
- **Zero-scaling curve pins fixed:** a curve target now writes an absolute
  scaling when the vanilla field is 0.0. `Duolliste_P2` Speed is no longer 0;
  it lands on the new curve target (8,002 effective at L99).
- **HardOnly archetype pins fixed:** curve/stat derivation now uses the same
  runtime archetype resolver as gameplay (`HardOnly_Boss` → `Boss_Hard`,
  `HardOnly_OPBoss` → `OPBoss_Hard`). Super-boss rows hit their curve targets
  instead of multiplying the `OPBoss_Hard` base on top of a normal-Boss pin
  (previously ×1.333 Speed and 19.23× HP on those rows).
- **Effective stats use runtime combat levels:** `EnemyEffectiveStats.TryCompute`
  and the shared `EnemyRuntimeLevels` resolver now use area scaling, encounter
  overrides and row pins (the same rules the spoiler codex uses) instead of the
  row template `Level`; the editor no longer under-reports regular enemy stats
  (e.g. Frozen Hearts `MM_Danseuse` 35 → 63, `CFH_Mime` 13 → 83).
- **Verification:** `dotnet test` 43/43 passed; `balance-smoke` passed; staged
  Normal/Hard audit confirms every curve row lands on target (including
  `Duolliste_P2` and all six `HardOnly_OPBoss` rows). `rando-smoke` passes
  cleanly after removing the stale Paintress/Sirene T3 attack-band assertions.
- Future 1.5.0 entries should be appended to the 1.5.0 section here and in
  [updates-1.5.0.md](updates-1.5.0.md).

### 1.5 Update pictos and 1.5.0 default seeds (2026-12-20)

- **1.5 Update pictos:** 82 current rows packaged — 81 batch rows across
  `Picto15Batch01Kit`…`Picto15Batch10Kit` plus the existing **Unlucky Mark**
  refit (13 LP, T2-intended). **78 rows are tested and working in-game**:
  - Mark: Unlucky Mark, On Target I–III, Lightning Mark I–III, Marked for
    Death, Marking Dance, Marking Strikes I–III, Luckless Mark, Return To
    Sender, Enraging Mark, Detonating Mark, Contagion Mark, Rotting Mark,
    Marked for Duel I–III, Echo Mark, Bound Mark I–V, Withering Mark I–II,
    Fracture Mark I–II, Riposte Mark, Clock Mark, Sniper's Mark.
  - Tint / Burn / Status: Corrupting Shield, Quick Pockets, Gradient Tonic,
    Volatile Tint, Backdraft, Fire Eater, Immolating Death, Burning Heart
    I–V, Rampage, Running On Fumes, From the Ashes, Exhaustive Rebound I–V,
    Liquid Courage I–V, Fuelling Rage, Drunken Master, Scheduled Nap.
  - Free Aim / Curse / AP: Alicia's Curse I–II, Ricochet I–III,
    Penetrating Shot, Penetrating Attack, Finisher Shot, Overcharged Shots,
    With Interest, Giant Specialist, Regular Specialist, Stacked Odds,
    Cheap Skate, Adrenaline I–II, Executioner, Overdrive.
  - **Running On Fumes** works (dynamic Exhaust AP-cost reduction) but its
    battle proc card/notification does not display.
  - **All 82 built rows tested:** Marked For Healing, Bound Mark IV, Bound Mark V
    and Focused Shot were also confirmed working on 2026-12-20. **Patient Mark** remains removed from the pack;
    15 parked families remain unbuilt. 81 of the 82 rows are now placed in the
    normal tiered loot pools; **Overcharged Shots** remains the guaranteed
    single drop from the first Lampmaster story fight. Full status and test
    notes:
    [Planning/1.5 Update Picto List.md](../Planning/1.5%20Update%20Picto%20List.md).
- **All 1.5.0 seeds now use the latest defaults:** every generator preset
  (Easy, Expedition Infinity, Brutal) and newly created custom profile enables
  runtime random Nevron encounters (`RandomBattles = true`): 16 possible
  rosters per eligible encounter, tier caps T1 3 / T2 4 / T3 5 / T4 6 / T5 7,
  re-rolled on every battle start, with bosses/alphas/scripted and no-random
  areas excluded. Fixed-roster `BattleGroups` remains opt-in in the full
  editor. The 1.5 pictos, boss-stat/curve fixes, sea chests, XP curve,
  weapon-family drops and 100% gear coverage remain always-on for every seed.
- **Profile migration:** `GeneratorProfile.CurrentFormat` is now **4**.
  Legacy format-3 named profiles rebuild from the canonical 1.5.0 presets;
  legacy custom profiles migrate their encounter fields (random encounters
  on, max 7, 16-roster family) while preserving their other choices. The
  standalone app adds **Randomizer ▸ Encounters → Random encounters**
  (default on, localized in all six app languages), and format-4 custom
  profiles can turn it off. `work/randomizer.json` now matches the 1.5.0
  defaults; the obsolete `ExtraXpPerLevel` key was removed from
  `work/gameplay_tweaks.json`. The full editor also persists the 1.5 boss
  curve fields in `randomizer.json`.
- **Application version:** bumped to **1.5.0**, pack revision
  **`_v1.5.0_P`**; README publish paths and release-builder default folder
  updated to 1.5.0. No GitHub Actions build or tag was created from this
  source update.
- **Verification:** `dotnet test src/E33Packer.Tests` **51/51 passed**
  (including 1.5 preset defaults, legacy named/custom profile migration,
  boss-curve and gear coverage tests).
- **Sea-chest T4 loot verification:** the packed
  `BP_Chest_Regular_Worldmap_Underwater` CDO sets `OverrideLootParameters` to
  `Endgame_TwilightSanctuary` (level 70 → item level 24, T4); `rando-smoke`
  asserts it. Clean seed 33954279 pack installed after re-checking post-99
  `DT_jRPG_Levels` costs, the new 1.5.0 pictos being included in the loot
  distribution (81 tiered; Overcharged Shots on Lampmaster),
  `RunningOnFumes` dynamic Exhaust discount, damage caps/crit checks, and
  absence of test helpers/`Patient Mark`. The packed
  `BP_LootSystemComponent.RollLootTableSection` carries the weighted-selection
  loop fix, also asserted by `rando-smoke`.
- **Lune skill tree and battle proc cards:** the rebuilt seed includes Lune's
  49-link skill tree with the three new connections and battle proc cards
  hidden by default (cap 0); `skill-graph-smoke` and `popup-cap-smoke 0` pass.
- **Codex and distribution coverage:** the Spoiler Codex includes the Shops and
  Coverage tabs and the new 1.5.0 pictos; the distribution coverage check
  passes (`checked=498 uncovered=0`).

## 1.4.10 — 2026-12-15 — critical damage rebalance

**Detail:** [updates-1.4.10.md](updates-1.4.10.md)

- Critical-hit base multiplier lowered from ×2.5 to ×1.25
  (`CritDamageIncrease` 1.5 → 0.25).
- Crit-rate scaling changed from multiplicative
  `× max(1, critRate/100)` to additive `+0.005` per 1% Critical Rate above
  100%.
- Below 100% crit rate crits stay flat at ×1.25; 150% → ×1.50, 200% → ×1.75,
  300% → ×2.25 (before the per-attack crit-damage multiplier).
- Applies to all generator presets and the default gameplay-tweak settings; the
  full editor and the in-game Critical Rate description reflect the new curve.
- Pack revision: `_v1.4.10_P`.

## 1.4.9 — 2026-12-10 — party formations and boss healing

**Detail:** [updates-1.4.9.md](updates-1.4.9.md) ·
[release notes](release-notes-1.4.9.md)

- First shipped release since 1.4.7; includes the unreleased 1.4.8 party
  formation work.
- Party of Five supports the two-row and C-shape formations. The C-shape fills
  1→5 left to right, opens toward the enemies and disables back-row damage.
- Boss self-heals inflated by the HP curve are cut to one-fifth: Mask Keeper
  Joy mask 10% → 2%, Visages heal mask 5% → 1%, Jovial Moissonneuse 20% → 4%
  max HP.
- Generator profiles and build manifests record the selected formation.
- Pack revision: `_v1.4.9_P`.

## 1.4.8 — 2026-12-09 — party formations

**Detail:** [updates-1.4.8.md](updates-1.4.8.md) ·
[release notes](release-notes-1.4.8.md)

- Party of Five now offers both the two-row and C-shape formations in the seed
  generator's Quality of Life tab.
- The C-shape fills 1→5 left to right, opens toward the enemies and has no
  front/back rows, so back-row damage is disabled for it.
- Generator profiles and build manifests record the selected formation.
- The release builder honors the profile's formation while keeping the tuned
  offsets.
- Pack revision: `_v1.4.8_P`.

## 1.4.7 — 2026-12-01 — burn and loot fixes

**Detail:** [updates-1.4.7.md](updates-1.4.7.md) ·
[release notes](release-notes-1.4.7.md)

- Program-only release; no Easy/Normal/Hard seed-pack bundle.
- Standard burn recalibrated to 0.0975 multiplier with 3.0 tail-off.
- Unfinished burn stack-cap experiment and generator option removed.
- Shop-only `_Shop` aliases no longer leak into chests, enemy drops or boss
  drops; spoiler codex also hides them.
- Shared language packs skip a missing/untranslated culture instead of aborting
  the whole build.
- Pack revision: `_v1.4.7_P`.

## 1.4.6 — 2026-11-28 — weapon tier repair and one tier source

**Detail:** [updates-1.4.6.md](updates-1.4.6.md)

- Reacher weapon variants moved to **T4** (10 rows).
- Siren weapon variants moved to **T3** (10 rows).
- `VD_*` DLC weapon variants moved to **T5** (11 rows).
- Baguettes moved to **T1** (5 rows), with a roster-gate exception so all five
  can appear at T1.
- `DoNotUse` reduced to `03_Weapon_Placeholder`, `MitigatedPerfection`, and
  `Milerim`.
- `src/E33ModEditor.Core/Loot/Data/item_tiers.json` is now the only
  weapon-tier source. The `work/` overlay, archive copy, and backups were
  deleted without replacement.
- `ItemTiers`, `LootCatalog`, and `StoryPointKit` now share that source.
- Reacher, Siren and VD family rows now receive normal shop aliases with
  cloned item/definition/icon rows, so the merchant UI resolves them.
- Test-only custom weapon rows are stripped from mainline seeds.
- New counts: T1 23, T2 21, T3 37, T4 29, T5 22; 132 tiered weapons total.
- Pack revision: `_v1.4.6_P`.

## 1.4.5 — 2026-11-23 — tier-ordered loot assignment

**Detail:** [updates-1.4.5.md](updates-1.4.5.md)

- Loot sources assigned in tier order: bosses/Nevrons T1→T5, then shops, then
  chests.
- Tint shards and potency shapes restricted to T1–T3.
- Shops and chests prefer unassigned same-tier items, then tier-appropriate
  repeats.
- T4/T5 bosses use one T4/T5 weapon-or-picto plus T1–T3 pictos; T4 bosses never
  draw T5 items.
- Hand-authored boss packages exempted from the one-item T4/T5 rule.
- Unreachable tutorial and venue variants copy their playable row's drops;
  remaining unreachable non-tutorial rows drop nothing.
- Pack revision: `_v1.4.5_P`.

## 1.4.4 — 2026-11-23 — spoiler codex venue variants

**Detail:** [updates-1.4.4.md](updates-1.4.4.md)

- Venue-cloned enemies show `[Venue Lxx]` and the borrowing encounter's area.
- Item-source rows distinguish same-named enemies by area and level.
- No gameplay, loot-table, or pak-content changes.
- Pack revision: `_v1.4.4_P`.

## 1.4.3 — 2026-11-23 — editable damage caps and QoL toggles

**Detail:** [updates-1.4.3.md](updates-1.4.3.md)

- Editable Normal and Ultima damage caps for every damage source.
- Free Aim repeat penalty toggle, on by default.
- Target-glow QoL toggle, off by default.
- Turning weapon-passive randomization off now leaves the whole weapon vanilla.
- Spoiler codex reads staged picto name/description/Lumina tables.
- Pack revision: `_v1.4.3_P`.

## 1.4.2 — 2026-11-21 — Ultima caps for Burn and Lumina

**Detail:** [updates-1.4.2.md](updates-1.4.2.md) ·
[release notes](release-notes-1.4.2.md)

- Raised Ultima `BuffEffect / Burn` and `Lumina` caps from 333,333 to
  3,333,333.
- Normal-state caps unchanged.
- Data-only seed-pack release.
- Pack revision: `_v1.4.2_P`.

## 1.4.1 — 2026-11-21 — Burn / BuffEffect cap correction

**Detail:** [updates-1.4.1.md](updates-1.4.1.md) ·
[release notes](release-notes-1.4.1.md)

- Corrected the numeric `Invalid`/`BuffEffect` mapping introduced in 1.4.0.
- Burn is `DamageReason 2` and was capped at 3,333 instead of 9,999.
- Data-only seed-pack correction; no new generator binary.
- Pack revision: `_v1.4.1_P`.

## 1.4.0 — 2026-11-21 — source-based damage caps

**Detail:** [updates-1.4.0.md](updates-1.4.0.md) ·
[release notes](release-notes-1.4.0.md)

- Replaced the single hero damage cap with per-`DamageReason` caps in
  `BP_BattleDamages.ApplyClamp`.
- Skills, Free Aim, base attacks, counters, Burn, Lumina, items, and gradient
  counters received separate Normal and Ultima limits.
- Existing Ultima Power reference count selects the high-cap state.
- Pack revision: `_v1.4.0_P`.

## 1.3.10 — 2026-11-16 — three seeds, shared language packs

**Detail:** [updates-1.3.5-to-1.3.10.md](updates-1.3.5-to-1.3.10.md)

- Shipped Easy, Normal, and Hard seeds.
- Shared language packs under `Languages/<culture>/`, including Simplified
  Chinese.
- Battle proc cards hidden; close/first-person camera disabled in the release
  seeds.
- Easy/Normal instant Picto mastery; Easy 2× Lumina, Hard 0.5×.
- Hard enables extreme T4–T5 boss defense.
- Fixed changed-key locres hashes and staged vanilla Auto Burn/Auto Curse rows.
- Pack revision: `_v1.3.10_P`.

## 1.3.9 — 2026-11-15 — donor extraction restored

**Detail:** [updates-1.3.5-to-1.3.10.md](updates-1.3.5-to-1.3.10.md)

- Restored the 1.3.5 donor-extraction path with script objects enabled.
- Removed the strict per-filter abort added in 1.3.8.
- Kept the Oodle working-directory/PATH hardening.
- Pack revision: `_v1.3.9_P`.

## 1.3.8 — 2026-11-15 — Windows donor extraction fix

**Detail:** [updates-1.3.5-to-1.3.10.md](updates-1.3.5-to-1.3.10.md)

- Ran `retoc` from its bundled tool folder with Oodle discoverable on Windows.
- Added per-filter extraction verification and surfaced real `retoc` errors.
- Temporarily used `--no-script-objects`; 1.3.9 reverted this.
- Pack revision: `_v1.3.8_P`.

## 1.3.7 — 2026-11-14 — Spanish, versioned executables, Picto scaling

**Detail:** [updates-1.3.5-to-1.3.10.md](updates-1.3.5-to-1.3.10.md)

- Added Spanish as a fifth pack and UI language.
- Every executable now carries its version in the filename.
- Extended Picto over-level scaling to 34–333 with linear +1% of the level-33
  base per level.
- Pack revision: `_v1.3.7_P`.

## 1.3.6 — 2026-11-14 — standalone scope cleanup

**Detail:** [updates-1.3.5-to-1.3.10.md](updates-1.3.5-to-1.3.10.md)

- Removed incomplete Permadeath, Challenges, and Burn-stack-cap experiments
  from the standalone pack path.
- Made the game-data folder selectable and movable.
- Added the battle-proc-card toggle.
- Moved Nevron controls from Randomizer to Balance.
- Signed percentage fields and clearer UI.
- Pack revision: `_v1.3.6_P`.

## 1.3.5 — 2026-11-08 — Challenges experiment and Simon facing

**History:** tag `v1.3.5`

- Added the Challenges module and Simon facing fix.
- The standalone 1.3.5 release excluded the experimental Challenges and Burn
  stack-cap modules.
- Pack revision: `_v1.3.5_P`.

## 1.3.4 — 2026-11-07 — extreme boss defense

**History:** tag `v1.3.4`

- Added the extreme T4–T5 boss defense toggle.
- Applied extreme defense to the Act 3 finale pins.
- Added persistence coverage for the extreme-defense setting.
- Pack revision: `_v1.3.4_P`.

## 1.3.3 — 2026-11-05 — first tagged standalone release

**History:** tag `v1.3.3`

- Established the standalone seed generator in this repository.
- Four tabs: Randomizer, Balance, Quality of Life, Language.
- One-time game-data extraction, seed library, profiles, spoiler codex, and
  `retoc verify` before install.
- Packs named `ExpeditionInfinity_<seed>_v1.3.3_P`.

## Before 1.3.3

No tags, update files, or complete changelog survive for earlier releases. The
oldest release still referenced by the repository is **1.2.1** (2026-10-22;
seeds `7777777`, `333333`, `666666`), recorded in
`Planning/Bug Report 1.2.md` and the archived test packs. It predates the
1.3.x standalone generator chain and is not reconstructable as a full update
list.
