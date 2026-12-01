# Expedition Infinity — changes from 1.4.6 to 1.4.7

1.4.7 is a **program-only** release. It ships the Windows and Linux seed
generators; no Easy/Normal/Hard seed-pack bundle is included. Generated packs
use `_v1.4.7_P`.

## Burn damage

- The standard burn multiplier moved from **0.075** to **0.0975**, the
  calibration where 100 stacks deal about three basic attacks per tick at the
  burn graph's Atk 400 / Def 300 reference.
- Burn tail-off is **3.0** in both `GameplayTweaksKit.Settings` and the
  generator profile default.
- The unfinished Burn Stack Cap experiment and its generator option were
  removed. Burn stacks are no longer capped by that kit.
- Generator tests now lock the default burn multiplier, player scale, duration
  and tail-off to the Expedition preset.

## Loot and spoiler fixes

- Shop-only `_Shop` aliases no longer leak into chests, enemy drops or boss
  drops. Those sources keep the vanilla family/rank identity, so loot grants
  normally.
- The spoiler codex no longer lists shop aliases as real weapons or shows
  `"VD Lune 2 Shop"`-style names.
- Shops still use the 1.4.6 shop-safe aliases for `Reach*`, `Siren*` and
  `VD_*` weapons.

## Language-pack builds

- Shared language packs are now best-effort. A missing culture `Game.locres`,
  or a new staged StringTable key that is not in that culture's catalog, skips
  only that culture's locres pak instead of aborting the whole build after the
  seed container has been packed.
- The seed remains installed and playable in English when a language pack is
  skipped. The build log records the exact missing culture/key.

## Verification

- `dotnet test`: **36/36 passed**
- App-style end-to-end build with the default profile: completed;
  `retoc verify: verified`
- Spoiler codex after the alias fix: **0** `_Shop` entries
- `rando-smoke`: alias-related chest/drop/boss checks pass; remaining failures
  are the pre-existing Paintress/Sirene stat and missing archetype-table checks
  in this checkout.

## Pack names

Generated seed packs use `_v1.4.7_P`. The 1.4.7 release does not include
prebuilt seeds.
