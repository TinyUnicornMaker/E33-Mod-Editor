# Expedition Infinity — changes from 1.5.1 to 1.5.2

1.5.2 ships updated Windows and Linux seed generators and a regenerated
Easy / Normal / Hard seed-pack bundle. New pack revision: **`_v1.5.2_P`**.

## Place-name level indicators (core module)

- Added `PlaceNameLevelsKit` (`src/E33ModEditor.Core/PlaceNameLevelsKit.cs`),
  wired into `FullPackKit.RebuildAndPack` before localization/packing.
- Stages `ST_LevelData` from the donor cache and writes 55 area-level labels:
  - Single levels for each area, using the current edited levels, including
    endgame remaps (`Lumière (LVL 99)`, `Crimson Forest (LVL 60)`,
    `Frozen Hearts (LVL 79)`, `The Reacher (LVL 60)`, `Renoir's Drafts (LVL 93)`,
    `Floating Cemetery (LVL 79)`, etc.).
  - `Endless Tower (LVL 55-99)` for both Endless Tower entries — the single
    allowed range exception.
  - Mini loot levels (`The Meadows`, `White Tree`, `Ancient Gestral City`,
    `Lost Woods`, `Boat Graveyard`, `Twilight Quarry`, `Blades' Graveyard`)
    and `Gestral Beach` keep their vanilla names; no `LOOT`/`GAME` markers.
- Added `ST_LevelData` to `donor_filters.txt` so standalone builds extract the
  vanilla table on first run.
- Added `PlaceNameLevelsTests` covering the single-level rule, the Endless
  Tower range exception, the absence of marker labels, and vanilla key
  coverage.

## Traditional Chinese (`zh-Hant`)

- Added `new Language("zh-Hant", "zh-Hant", "繁體中文")` to
  `ModLocalization.Supported`.
- Added `src/E33ModEditor.Core/Localization/Data/zh-Hant.json` with full
  coverage: 1,416 table entries + 13 inline entries (1,429 total), matching
  `zh-Hans.json` and `en.json` key-for-key with no blank translations.
- Translations were based on the reviewed Simplified Chinese catalog converted
  with OpenCC `s2twp` and aligned to the official vanilla `zh-Hant/Game.locres`
  terminology (official character/location names, action points, HP, Nevrons,
  status names, elements, etc.).
- `LocalizationKit.Validate` now applies the Chinese clause-reordering and
  number tolerance to both `zh-Hans` and `zh-Hant`.
- `FullPackKit` automatically builds
  `Languages/zh-Hant/zz_ExpeditionInfinity_<revision>_zh-Hant.pak` from the
  game's official `zh-Hant/Game.locres`; only the 1,416 mod-owned entries are
  merged. It remains independent from the Simplified Chinese pack.
- Added the full generator UI translation block in `AppLocalization.cs`
  (443/443 keys), the `"遊戲語言：繁體中文"` subtitle, and the Traditional
  Chinese option/font fallback in `LanguageDialog.cs`.
- Updated CLI language validation/help, docs and tests, including
  `TraditionalChineseLocalizationTests`.

## Hard boss defense multiplier

- `EnemyDefenseKit.ExtremeTopMultiplier` reduced from **30.0 to 10.0**.
- The extreme T4–T5 curve still starts at 1× at the T4 floor (L60) and ramps
  smoothly to 10× at the top of T5 (L99), and still stacks with
  `BossDefenseCurveRate`.
- Hard preset results in the 1.5.2 seed:
  - Act III Renoir: 114,301,440 P.DEF/M.DEF (10× Normal Renoir).
  - Creation: 207,820,800 (18.18× Normal Renoir).
  - Echassier: 114,301,440.
  - Super bosses: Duolliste P2 34,636,800; Duolliste B 50,682,692;
    Duolliste A / Simon Star 53,687,040; Lampmaster 60,614,400; Clea 65,809,920;
    Osquio 124,623,332.
- Updated the generator Balance-tab tooltip in all seven UI locales, the preset
  comment, structural docs and the `ExtremeBossDefense_RefitsTheT4T5Curve` test
  expectations.

## Versioning and release prep

- `GeneratorInfo.AppVersion` → **1.5.2**; `PackRevision` → **`_v1.5.2`**.
- `E33Packer.App.csproj` assembly/file/informational versions → **1.5.2**.
- Updated the in-app random-encounter note version and tests to 1.5.2.
- Added `docs/release-notes-1.5.2.md`, `docs/updates-1.5.2.md` and
  `docs/seed-differences-1.5.2.md`; updated `docs/updates.md`, `README.md` and
  the desktop-entry script comment.
- Updated `docs/localization.md` and the standalone plan for seven languages
  and `zh-Hant`.

## Release contents

- Seed bundle `dist/Expedition Infinity 1.5.2/` and
  `dist/Expedition Infinity 1.5.2.zip`:
  - `[Easy] 61281975`, `[Normal] 87694963`, `[Hard] 23035873`
  - `Languages/` with es, fr-FR, pl, ru, zh-Hans and zh-Hant packs
  - `BUILD.txt`, `RELEASE-NOTES.md`, `SEED-DIFFERENCES.md`, `SHA256SUMS`
- Application binaries:
  - `dist/application/1.5.2/linux/ExpeditionInfinity-1.5.2`
  - `dist/application/1.5.2/windows/ExpeditionInfinity-1.5.2.exe`

## Verification

- `dotnet test src/E33Packer.Tests/E33Packer.Tests.csproj -c Release`:
  **58/58 passed**.
- `loc-smoke`: all seven languages pass with `missing=0 structural=0`;
  `loc-validate --language zh-Hant` and `--language zh-Hans`: no structural
  issues.
- `zh-Hant` merge test against vanilla `zh-Hant/Game.locres`: all 1,416
  catalog entries present with zero mismatches; zero untouched vanilla keys
  lost or modified.
- All three 1.5.2 seed containers pass `retoc verify`; packed `ST_LevelData`
  contains 55 level labels with no `LOOT`/`GAME` markers and
  `Endless Tower (LVL 55-99)`.
- Hard-seed spoiler confirms the 10× defense values above.
