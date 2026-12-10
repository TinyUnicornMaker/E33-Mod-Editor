# Expedition Infinity — changes from 1.4.7 to 1.4.8

1.4.8 is a **program-only** release. It ships the Windows and Linux seed
generators; no Easy/Normal/Hard seed-pack bundle is included. Generated packs
use `_v1.4.8_P`.

## Party formation

- Party of Five now offers both formations in the seed generator's **Quality of
  Life** tab:
  - **Two-row** — members 1/2 in front, 3/5/4 in back, left to right. This stays
    the default.
  - **C-shape** — members fill a crescent that opens toward the enemies, 1→5
    left to right. Characters 1/5 are the forward wings, 2/4 step back and 3 is
    the deepest centre.
- The C-shape uses its own party-slot → battle-spot remap (`[2,3,0,4,1]`) and
  ally left-to-right table (`[1,0,2,2,0]`).
- The C-shape has **no front/back rows**, so the optional back-row damage rule
  is disabled while it is selected. C-shape members deal and take vanilla
  damage.
- Each formation keeps its own editable offset table, so switching back and
  forth does not lose tuning.
- Both formations remain selectable from the full editor's Party of Five tile
  and from the CLI (`party5 --cshape` / `party5 --tworow`).

## Generator plumbing

- Generator profiles store the chosen formation (`PartyFormation`) and
  round-trip it through saved profiles.
- Build manifests record `partyFormation` alongside the profile.
- The release builder reads the profile's formation while keeping the
  repository's tuned offsets.
- The build log prints the selected formation.

## Versioning

- Application version: **1.4.8**.
- Pack revision: `_v1.4.8_P`.
- Linux desktop shortcuts point at a versioned executable, so rerun
  `install-desktop-entry.sh` from the new application folder after upgrading.

## Verification

- Solution build: succeeded.
- `dotnet test`: **37/37** passed, including the new profile formation field
  and JSON round-trip.
- `party5-smoke`: **40/40** checks passed, including both formations, the
  C-shape left-to-right layout, spacing, settings round-trip and row-damage
  skip.
- `row-damage-smoke`: **16/16** checks passed.
