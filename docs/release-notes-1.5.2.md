# Expedition Infinity 1.5.2 — Place-name levels, Traditional Chinese and Hard defense tuning

Released 2026-12-26. This release ships updated Windows and Linux seed
generators plus a regenerated **Easy / Normal / Hard** seed-pack bundle.
Generated packs use **`_v1.5.2_P`**.

## At a glance

- **Area levels on place names:** loading screens and the map now show the
  current Expedition Infinity area level next to place names in every newly
  generated seed and in all three 1.5.2 seed packs.
- **Traditional Chinese (`繁體中文`):** added as the seventh supported language
  for both the generator UI and the game language packs.
- **Hard boss defense tuning:** the Hard-only extreme T4–T5 boss defense curve
  now ramps from 1× at the T4 floor to **10×** at level 99 instead of 30×.
- **All seeds regenerated:** Easy `61281975`, Normal `87694963`, Hard
  `23035873`; the same curated seed numbers, new `_v1.5.2_P` pack revision.
- Includes all 1.5.0 HOTFIX and 1.5.1 content (new pictos, random encounters,
  Lune's Light-stain toggle, endgame fixes and the rest of the overhaul).

## Place-name level indicators

Place names now include their actual current area level, for example:

- `Spring Meadows (LVL 3)`
- `Flying Waters (LVL 8)`
- `Crimson Forest (LVL 60)`
- `Frozen Hearts (LVL 79)`
- `Lumière (LVL 99)`
- `The Abyss (LVL 99)`

Details:

- One level per place, using the current edited area levels and endgame
  remaps.
- **Endless Tower** is the one intentional range exception:
  `Endless Tower (LVL 55-99)`.
- Places without a combat level (the mini loot levels and `Gestral Beach`)
  keep their vanilla names; no `(LOOT)` or `(GAME)` tags are added.
- This only changes the place-name text table; no gameplay data is affected.

## Traditional Chinese

- Added **繁體中文** as a seventh language in the seed generator's language
  selector, alongside English, French, Polish, Russian, Spanish and Simplified
  Chinese.
- The generator UI is translated into Traditional Chinese.
- New shared language pack:
  `Languages/zh-Hant/zz_ExpeditionInfinity_v1.5.2_zh-Hant.pak`.
- The Traditional Chinese pack is built from the game's official
  `zh-Hant/Game.locres` with only the mod's own strings merged, so untranslated
  vanilla text stays the game's official Traditional Chinese localisation.
  It is separate from the Simplified Chinese pack and does not convert or
  replace the whole game's language.

## Hard boss defense tuning

The Hard preset's optional extreme T4–T5 boss defense curve was reduced from a
top multiplier of 30× to **10×** at level 99 (still 1× at the T4 floor, ramping
smoothly between):

- Hard Act III Renoir: **114,301,440** defense (previously 342,904,320).
- Hard Creation: **207,820,800** (previously 623,462,400).
- Hard Echassier: **114,301,440**.
- Hard super bosses: **34,636,800–124,623,332** defense, compared with
  **3,463,680–12,462,333** on Normal.

Easy and Normal keep the standard defense curve.

## Seed-packs

The bundle includes:

- `[Easy] 61281975/` — seed `61281975`
- `[Normal] 87694963/` — seed `87694963`
- `[Hard] 23035873/` — seed `23035873`
- `Languages/<culture>/` — shared language packs for all seven languages,
  including the new Traditional Chinese pack
- `SHA256SUMS`, `RELEASE-NOTES.md`, `SEED-DIFFERENCES.md` and `BUILD.txt`

Install only one seed pack at a time into
`Sandfall/Content/Paks/~mods/`. Existing saves remain compatible.

## Download

- **Seed pack bundle:** `Expedition Infinity 1.5.2.zip`
- **Windows x64 generator:** `ExpeditionInfinity-1.5.2.exe`
- **Linux x64 generator:** `ExpeditionInfinity-1.5.2`

The Linux file is a plain self-contained ELF executable. Run
`chmod +x ExpeditionInfinity-1.5.2` before launching it.
