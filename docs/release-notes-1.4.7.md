# Expedition Infinity 1.4.7 — burn and loot fixes

Released 2026-12-01. **Program-only release** for Windows x64 and Linux x64.
No seed-pack bundle is included. Generated packs use `_v1.4.7_P`.

## Burn

- Standard burn damage is recalibrated to **0.0975** with a **3.0** tail-off,
  so 100 stacks land at roughly three basic attacks per tick.
- The unfinished burn stack-cap experiment and its generator option are gone.

## Loot

- Reacher, Siren and VD family weapons still display correctly in shops.
- Chests, enemy drops and boss drops no longer reference the shop-only
  `_Shop` aliases; they keep the vanilla family/rank identity so weapons grant
  normally.
- The spoiler codex no longer lists shop aliases as real weapons.

## Other

- Shared language packs are best-effort: a missing culture file or an
  untranslated new key skips that language pack instead of failing the whole
  build. The seed still installs and runs in English.

## Separate mods

The Gustave Reimagined compatibility work and the experimental 6 → 9
equipped-skill mod are **not** part of 1.4.7. Their sources and notes live
under `mods/`.

## Download

- **Windows x64:** `ExpeditionInfinity-1.4.7.exe`
- **Linux x64:** `ExpeditionInfinity-1.4.7`

The Linux file is a plain self-contained ELF executable. Run
`chmod +x ExpeditionInfinity-1.4.7` before launching it.

No seed packs are attached to this release. Users can generate their own
`_v1.4.7_P` seed from the app.
