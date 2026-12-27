# Expedition Infinity — changes from 1.5.2 to 1.5.3

1.5.3 is a **program-only** release. It ships the Windows and Linux seed
generators; no Easy/Normal/Hard seed-pack bundle is included. Newly generated
packs use `_v1.5.3_P`.

## Place-name staging is now non-fatal

- `PlaceNameLevelsKit.Apply` no longer throws when `ST_LevelData.uasset` is
  absent from the donor cache or cannot be read; it logs a warning and skips
  the place-name labels for that build.
- Missing place-name keys in an older or partial `ST_LevelData` are skipped
  individually with a warning listing the first missing keys. Present keys are
  still updated.
- The warning is passed to the build log callback, so it appears in the seed
  generator log window and the saved build log.
- `ST_LevelData` is only staged into the mod tree when at least one label is
  actually updated; an untouched/broken donor table is never packed.

## Donor extraction verifies single-asset filters

- `DonorExtract.EnsureAll` now checks every non-prefix filter after
  `retoc to-legacy` and throws a clear error when the filter produced no usable
  asset.
- Previously only prefix filters (ending in `_`) checked their output; a
  single-asset filter such as `ST_LevelData` could silently extract zero files,
  report "1 extraction task(s) completed", leave the setup prompt reappearing
  every launch, and then fail the build later.
- A failed single-asset extraction now stops extraction with an actionable
  message ("game may be outdated, incomplete, or an unsupported version") and
  leaves the cache incomplete so the prompt is not falsely cleared.

## Versioning and release prep

- `GeneratorInfo.AppVersion` → **1.5.3**; `PackRevision` → **`_v1.5.3`**.
- `E33Packer.App.csproj` assembly/file/informational versions → **1.5.3**.
- Updated the in-app random-encounter note to 1.5.3 in all seven UI locales.
- Added `docs/updates-1.5.3.md` and `docs/release-notes-1.5.3.md`; updated
  `docs/updates.md`, `README.md` publish paths and the desktop-entry script
  version comment.
- Updated `GeneratorOptionMappingTests` for `_v1.5.3_P`.
- Added `PlaceNameLevelsTests.Apply_WithMissingDonorTable_WarnsAndDoesNotThrow`.

## Release contents

- Application binaries:
  - `dist/application/1.5.3/linux/ExpeditionInfinity-1.5.3`
  - `dist/application/1.5.3/windows/ExpeditionInfinity-1.5.3.exe`
- No seed-pack bundle; 1.5.2 seed packs remain compatible.

## Verification

- `dotnet test src/E33Packer.Tests/E33Packer.Tests.csproj -c Release`:
  all tests pass.
- Linux and Windows x64 single-file publishes complete with versioned artifact
  names `ExpeditionInfinity-1.5.3` / `ExpeditionInfinity-1.5.3.exe`.
