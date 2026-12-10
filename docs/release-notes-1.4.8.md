# Expedition Infinity 1.4.8 — party formations

Released 2026-12-09. **Program-only release** for Windows x64 and Linux x64.
No seed-pack bundle is included. Generated packs use `_v1.4.8_P`.

## Party formation

Party of Five now supports two layouts, selectable in the **Quality of Life**
tab:

- **Two-row** (default) — members 1/2 in front, 3/5/4 in back, left to right.
- **C-shape** — a crescent opening toward the enemies, filled 1→5 left to
  right. Characters 1/5 form the forward wings, 2/4 step back and 3 holds the
  deepest centre.

The C-shape has no front/back rows, so the optional back-row damage rule is
disabled for it; those members deal and take vanilla damage. The two-row
layout keeps the existing back-row damage behavior when that module is enabled.

Each formation stores its own editable offsets, so switching layouts does not
lose tuning. The full editor's Party of Five tile and the CLI
(`party5 --cshape` / `party5 --tworow`) expose the same choice.

## Generator details

- Saved generator profiles remember the chosen formation.
- Build manifests include `partyFormation`.
- The build log prints the selected formation.
- The release builder honors the profile's formation while keeping the
  repository's tuned offsets.

## Separate mods

The Gustave Reimagined compatibility work and the experimental 6 → 9
equipped-skill mod are **not** part of 1.4.8. Their sources and notes live
under `mods/`.

## Download

- **Windows x64:** `ExpeditionInfinity-1.4.8.exe`
- **Linux x64:** `ExpeditionInfinity-1.4.8`

The Linux file is a plain self-contained ELF executable. Run
`chmod +x ExpeditionInfinity-1.4.8` before launching it.

Existing Linux desktop shortcuts point at a specific versioned executable.
After upgrading, run `install-desktop-entry.sh` from the new application
folder so the icon launches the new build; if the launcher is pinned, unpin and
re-pin it afterwards.

No seed packs are attached to this release. Users can generate their own
`_v1.4.8_P` seed from the app.
