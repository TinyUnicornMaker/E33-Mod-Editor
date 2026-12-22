# Expedition Infinity 1.5.0 — new pictos, random encounters and endgame fixes

Released 2026-12-22. **Standalone generator and seed-pack update** for
Windows x64 and Linux x64. Shipped seed packs use **`_v1.5.0_HOTFIX_P`** (see
the 1.5.0 HOTFIX section below).

> **1.5.0 HOTFIX (2026-12-21):** the optional per-level equipped Lumina cap
> was disabled for all three seeds and presets. Seed numbers and all other
> settings/data are unchanged. The cap remains an opt-in for custom profiles.
> Details: [release-notes-1.5.0-hotfix.md](https://github.com/TinyUnicornMaker/E33-Mod-Editor/blob/v1.5.0/docs/release-notes-1.5.0-hotfix.md).

## Highlights

- **Lune's skill tree:** three new connections have been added:
  **Infernal Rage → Lightning Dance**, **Typhoon → Crustal Crush**, and
  **Chiaroscuro → Crippling Tsunami**.
- **Battle proc cards:** the on-screen cards that appear when passives trigger
  now default to **0**, so they are not shown. The setting can still be changed
  in the generator's Quality of Life options.
- **82 new 1.5.0 pictos:** 81 are placed in the normal tiered loot pools, and
  **Overcharged Shots** remains the guaranteed drop from the first Lampmaster
  story fight. All 82 new pictos received a description and translation pass.
- **Random Nevron encounters:** regular overworld and dungeon encounters now
  roll from 16 possible rosters on every battle start, with tier caps of T1 3,
  T2 4, T3 5, T4 6 and T5 7 enemies. Bosses, alphas, scripted fights and
  non-random areas are excluded.
- **Sea chests:** the 12 underwater world-map chests now always give one of
  three equal outcomes — a T4 picto, 21 Lumina, or 21 Grandiose Chroma
  Catalysts — at the correct T4 item level, with no empty drops.
- **Spoiler Codex:** adds **Shops** and **Coverage** tabs, fuller item sources,
  in-game enemy levels/stats and all 1.5.0 pictos.

## Loot and picto distribution

- **100% weapon and picto coverage:** every weapon and picto in a seed is
  guaranteed to appear somewhere. Anything not placed by the normal dialogue,
  boss, Nevron, shop and chest passes is added to a suitable chest.
- **Family weapon field drops:** `Reach*`, `Siren*` and `VD_*` weapons now drop
  with their correct names and icons from Nevrons, chests, bosses and
  randomized dialogue rewards.
- **Roster and area rules:** Monoco's later weapons only appear in areas where
  he can join, and the Dark Shores and Frozen Hearts still exclude weapons and
  Defense pictos.
- **Sea-chest fix:** the weighted-roll loop in the loot system was corrected so
  weighted chest rows cannot exit without selecting an item.

## Combat and balance

- **Simon boss fix:** Simon phase 2 and the Star variant now keep targeting
  centred correctly, and the extra approach-distance bonus that pushed Simon
  past his authored stand-off positions was reverted.
- **Exponential battle XP fix:** the no-damage XP bonus is now applied once
  after the enemy loop instead of compounding inside it.
- **Post-99 XP curve:** levels 100–222 ramp gently to `66,666,666`, levels
  223–333 accelerate to `333,333,333` at level 333, and levels 334–1000 cap at
  `333,333,333`. The obsolete flat `ExtraXpPerLevel` setting was removed.
- **T4/T5 boss Speed curve:** boss Speed is now anchored to the regular Nevron
  baseline, averaging about 1.20× the regular midpoint across T4/T5 curve rows.
  Hard keeps the Normal Speed schedule; it still doubles HP, scales Attack
  ×1.5 and enables the extreme T4–T5 boss defense curve.
- **Boss curve controls:** Attack, Speed and Defense curve rates are exposed in
  the Balance tab and persisted in profiles.
- **Regular-enemy buff corrections:** fixed double-buffed rows, Elite Speed
  stacking and several endgame Speed/HP mismatches, including `Duolliste_P2`
  and the HardOnly boss archetypes.
- **Gestral Balloon:** `VD_GestralBalloon` now pays regular-Nevron XP/Chroma
  instead of the T5 boss payout.
- **Gestral Village events:** Jujubree's Weird Pictos conversion and the
  gambler quiz reward now roll seeded T2 pictos.

## Encounters and formations

- **Representing Nevron preserved:** every generated roster keeps the
  encounter's representing Nevron at least once, including shared rows with
  multiple distinct enemies.
- **Capsule-size-aware formations:** enemy groups are centred on the average
  authored enemy position (matching vanilla's average formation depth) with a
  30% breathing-space margin between capsules, scaling down only when a group
  would exceed the map line.

## Seed packs

The release includes three seeds (built as **`_v1.5.0_HOTFIX_P`**, with the
optional equipped Lumina cap off):

- **Easy** — seed `61281975`
- **Normal** — seed `87694963`
- **Hard** — seed `23035873`

See `SEED-DIFFERENCES.md` in the seed-pack folder for the gameplay differences.

## Download

- **Windows x64:** `ExpeditionInfinity-1.5.0.exe`
- **Linux x64:** `ExpeditionInfinity-1.5.0`
- **Seed packs:** `ExpeditionInfinity_1.5.0_seed-packs.zip` (1.5.0 HOTFIX packs)
- **Hashes:** `ExpeditionInfinity_1.5.0_SHA256SUMS`

The Linux file is a plain self-contained ELF executable. Run
`chmod +x ExpeditionInfinity-1.5.0` before launching it.
