# Expedition Infinity 1.4.9 — party formations and boss healing

Released 2026-12-10. **Program-only release** for Windows x64 and Linux x64.
No seed-pack bundle is included. Generated packs use `_v1.4.9_P`.

This is the first shipped release since 1.4.7 and includes the unreleased 1.4.8
party-formation work.

## Party formation

Party of Five now supports two layouts, selectable in the **Quality of Life**
tab:

- **Two-row** (default) — members 1/2 in front, 3/5/4 in back, left to right.
- **C-shape** — a crescent opening toward the enemies, filled 1→5 left to
  right. Characters 1/5 form the forward wings, 2/4 step back and 3 holds the
  deepest centre.

The C-shape has no front/back rows, so the optional back-row damage rule is
disabled for it. The two-row layout keeps the existing back-row damage behavior
when that module is enabled.

Each formation stores its own editable offsets, so switching layouts does not
lose tuning. The full editor's Party of Five tile and the CLI
(`party5 --cshape` / `party5 --tworow`) expose the same choice.

## Boss self-healing

Boss HP is much higher in Expedition Infinity, so percentage-of-max-HP heals
were restoring enormous amounts. Three named heals are now reduced to one-fifth
of their vanilla rates:

- Mask Keeper (Visages) Joy-mask heal: **10% → 2%** max HP.
- Visages heal-mask heal: **5% → 1%** max HP.
- Jovial Moissonneuse heal: **20% → 4%** max HP.

The change applies only while monster-stat scaling is active. Other enemy
heals are untouched.

## Generator details

- Saved generator profiles remember the chosen formation.
- Build manifests include `partyFormation`.
- The build log prints the selected formation.
- The release builder honors the profile's formation while keeping the
  repository's tuned offsets.

## Separate mods

The Gustave Reimagined compatibility work and the experimental 6 → 9
equipped-skill mod are **not** part of 1.4.9. Their sources and notes live
under `mods/`.

## Download

- **Windows x64:** `ExpeditionInfinity-1.4.9.exe`
- **Linux x64:** `ExpeditionInfinity-1.4.9`

The Linux file is a plain self-contained ELF executable. Run
`chmod +x ExpeditionInfinity-1.4.9` before launching it.

Existing Linux desktop shortcuts point at a specific versioned executable.
After upgrading, run `install-desktop-entry.sh` from the new application
folder so the icon launches the new build; if the launcher is pinned, unpin and
re-pin it afterwards.

No seed packs are attached to this release. Users can generate their own
`_v1.4.9_P` seed from the app.
