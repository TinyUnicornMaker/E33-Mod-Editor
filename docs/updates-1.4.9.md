# Expedition Infinity — changes from 1.4.8 to 1.4.9

1.4.9 is a **program-only** release. It ships the Windows and Linux seed
generators; no Easy/Normal/Hard seed-pack bundle is included. Generated packs
use `_v1.4.9_P`.

1.4.9 is the first shipped release since 1.4.7, so it also includes the
unreleased 1.4.8 party-formation work.

## Party formation

- Party of Five now offers both formations in the seed generator's **Quality of
  Life** tab:
  - **Two-row** — members 1/2 front, 3/5/4 back, left to right. Default.
  - **C-shape** — a crescent opening toward the enemies, filled 1→5 left to
    right. Characters 1/5 are the forward wings, 2/4 step back and 3 is the
    deepest centre.
- The C-shape uses its own party-slot → battle-spot remap (`[2,3,0,4,1]`) and
  ally left-to-right table (`[1,0,2,2,0]`).
- The C-shape has no front/back rows, so the optional back-row damage rule is
  disabled while it is selected.
- Each formation keeps its own editable offsets. The full editor and the CLI
  (`party5 --cshape` / `party5 --tworow`) expose the same choice.
- Generator profiles and build manifests record the selected formation.

## Boss self-healing

Boss HP is raised heavily by the randomizer's monster-stat curve. Several
heals restore a percentage of max HP, so they were restoring enormous absolute
amounts. `EnemyHealingKit` divides the affected heal rates by **5**:

| Fight | Heal | Vanilla | Mod |
|---|---|---:|---:|
| Mask Keeper — Joy mask | `MF_MaskKeeper_JoyMaskSkill` | 10% max HP | **2%** |
| Visages heart — heal mask | `MF_Axon_Visages_HealMaskHeal` | 5% max HP | **1%** |
| Jovial Moissonneuse | `BP_EnemyBattle_Moissonneuse_MaskJoy` | 20% max HP | **4%** |

- The patch runs only while monster-stat scaling is active; other enemy heals
  are untouched.
- See [enemy-healing.md](enemy-healing.md).

## Generator plumbing

- Generator profiles store `PartyFormation` and round-trip it through saved
  profiles.
- Build manifests include `partyFormation`.
- The build log prints the selected formation.
- The release builder honors the profile's formation while keeping the tuned
  offsets.

## Versioning

- Application version: **1.4.9**.
- Pack revision: `_v1.4.9_P`.
- Linux desktop shortcuts point at a versioned executable, so rerun
  `install-desktop-entry.sh` from the new application folder after upgrading.

## Verification

- Solution build: succeeded.
- `dotnet test`: **37/37** passed.
- `party5-smoke`: **40/40** checks passed.
- `row-damage-smoke`: **16/16** checks passed.
- `enemy-heal-smoke`: **7/7** checks passed.
