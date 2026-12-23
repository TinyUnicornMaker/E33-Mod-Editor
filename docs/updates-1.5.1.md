# Expedition Infinity — changes from 1.5.0 to 1.5.1

1.5.1 is a **program-only** release. It ships the Windows and Linux seed
generators; no Easy/Normal/Hard seed-pack bundle is included. Newly generated
packs use `_v1.5.1_P`.

## Lune Light-stain substitution toggle

- Added **Quality of Life → Light stains → Restore Light-stain substitution
  for Lune** in the seed generator UI (`MainWindow.QoL.cs`).
- Toggling the option updates `QoLOptions.LightStainWildcard`; generator
  profiles store the value and changing it marks the profile **Custom**.
- `QoLOptions.ToSkillOverhaul()` now passes the selected value into
  `SkillOverhaulKit.Settings.LightStainWildcard` instead of forcing `false`.
- `MainWindow.NormalizeProfile` preserves a Custom profile's saved choice.
  Named presets still create with the strict setting, and the standard
  Expedition preset is repaired to strict on load.
- With the toggle **off**, Lune keeps the strict `BP_StainHolderComponent`
  override. With it **on**, the override is omitted/removed so vanilla
  Light-stain substitution is available for eligible Lune moves.
- **Elemental Genesis**, **Elemental Cataclysm** and **Mayhem** are unchanged:
  Genesis/Cataclysm keep exact four-element requirements and Mayhem still never
  consumes Light.

## Ultima Noir remains Dark-only

- `LuneApocalypseKit.Apply` and `PatchNoir` no longer accept or branch on
  `lightStainWildcard`.
- Ultima Noir always gets the 4× `ConsumeStainByType(Dark)` consume patch, in
  both strict and wildcard modes. The previous wildcard behavior that kept the
  native consume (and could allow Light substitution) was removed.
- `FullPackKit` calls `LuneApocalypseKit.Apply(modDir)` without the wildcard
  flag. No other apocalypse move or Lune value changed.

## UI and localization

- `GeneratorInfo.AppVersion` bumped to **1.5.1**; `PackRevision` bumped to
  **`_v1.5.1`** (generated pack names use `_v1.5.1_P`).
- Application assembly/package version bumped to **1.5.1** in
  `E33Packer.App.csproj`; the window title, loading screen and version footer
  derive from `GeneratorInfo.AppVersion`.
- Added localized scope note for the toggle in all six supported languages:
  only the substitution changes, and Ultima Noir still requires 4 Dark stains.

## Verification

- `dotnet test src/E33Packer.Tests/E33Packer.Tests.csproj -c Release`:
  **52/52 passed**.
- `lune-heal-smoke` passed, including:
  - strict mode: Ultima Noir consumes 4 Dark;
  - wildcard ON: Ultima Noir still consumes 4 Dark with no Light substitution;
  - wildcard ON: stale strict holder removed from a reused pack;
  - Cataclysm remains strict and Mayhem still never consumes Light.
