# Expedition Infinity 1.5.3 — Robust donor extraction and place-name fallback

Released 2026-12-27. **Program-only release** for Windows x64 and Linux x64.
No seed-pack bundle is included. Generated packs use **`_v1.5.3_P`**.

## Fixes

### Seed builds no longer abort on missing place-name donor data

- If `ST_LevelData` is missing, unreadable or from an older/partial game
  extraction, the generator now logs a warning and builds the seed without
  place-name level labels instead of failing the whole build.
- If only some place-name keys are present, the available keys are updated and
  the missing ones are listed in the warning.
- No other gameplay content changes; the seed pack remains playable.

### Extraction now verifies single-asset filters

- The one-time game data extraction now checks that every single-asset filter
  actually produced a usable asset.
- A filter that matches nothing now raises a clear error instead of reporting
  success and leaving the setup dialog to reappear on every launch/build.
- This addresses the repeated "1 of 560 items still need to be read" prompt and
  the later build failure caused by missing `ST_LevelData.uasset`.

## Versioning

- Application version: **1.5.3**.
- Pack revision for newly generated packs: **`_v1.5.3_P`**.
- Existing 1.5.2 seed packs remain compatible; no seed packs are bundled with
  this release.

## Download

- **Windows x64 generator:** `ExpeditionInfinity-1.5.3.exe`
- **Linux x64 generator:** `ExpeditionInfinity-1.5.3`

The Linux file is a plain self-contained ELF executable. Run
`chmod +x ExpeditionInfinity-1.5.3` before launching it.
