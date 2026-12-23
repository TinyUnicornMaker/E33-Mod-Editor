# Expedition Infinity 1.5.1 — Lune Light-stain substitution toggle

Released 2026-12-23. **Program-only release** for Windows x64 and Linux x64.
No seed-pack bundle is included. Generated packs use `_v1.5.1_P`.

## Lune Light-stain substitution

- The generator's **Quality of Life** tab now includes **Light stains →
  Restore Light-stain substitution for Lune**.
- **Off (default):** Lune's stain requirements stay strict.
- **On:** vanilla Light-stain substitution is restored for eligible Lune moves,
  so a held Light stain can cover another missing required stain.
  **Elemental Genesis**, **Elemental Cataclysm** and **Mayhem** remain strict.
- **Ultima Noir is unchanged:** it always requires and consumes **4 Dark
  stains**. The Light-stain toggle never switches it to Light substitution.
- No other move, stain requirement, balance value or default seed setting is
  changed. The toggle is stored in generator profiles and marks the profile
  **Custom** when changed; shipped presets keep it off.

## UI and versioning

- The generator window title, loading screen and version display now read
  **Expedition Infinity 1.5.1**.
- The toggle and its scope note are localized in English, French, Polish,
  Russian, Spanish and Simplified Chinese.
- Application version: **1.5.1**.
- Pack revision for newly generated packs: **`_v1.5.1_P`**.
- Existing 1.5.0 HOTFIX seed packs remain compatible.

## Download

- **Windows x64:** `ExpeditionInfinity-1.5.1.exe`
- **Linux x64:** `ExpeditionInfinity-1.5.1`

The Linux file is a plain self-contained ELF executable. Run
`chmod +x ExpeditionInfinity-1.5.1` before launching it.

Existing Linux desktop shortcuts point at a specific versioned executable.
After upgrading, run `install-desktop-entry.sh` from the new application
folder so the icon launches the new build; if the launcher is pinned, unpin and
re-pin it afterwards.
