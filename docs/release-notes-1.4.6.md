# Expedition Infinity 1.4.6 — weapon tiers and shop-safe families

Released 2026-11-28. **Standalone generator and seed-pack update** for
Windows x64 and Linux x64. Seed packs use `_v1.4.6_P`.

## What changed

- **Weapon tier repair.** Reacher variants are T4, Siren variants are T3,
  `VD_*` DLC variants are T5, and the Baguettes are T1.
- **One tier source of truth.** `src/E33ModEditor.Core/Loot/Data/item_tiers.json`
  is now the only weapon-tier source. The `work/` overlay and old copies were
  removed.
- **Shop-safe family aliases.** Reacher, Siren and VD family rows now receive
  normal row-id shop aliases with cloned item, weapon-definition and icon rows.
  Crépappa and other merchants can display them without falling back to `?`.
- **Cleaner mainline content.** Test-only custom weapon rows are stripped from
  mainline seed builds.
- Tint shards and potency shapes remain T1–T3; the 1.4.5 loot ordering, T4/T5
  boss rules, and hand-authored boss exemptions are unchanged.

## Download

| Platform | File |
|---|---|
| Windows x64 | `ExpeditionInfinity-1.4.6.exe` |
| Linux x64 | `ExpeditionInfinity-1.4.6` |
| Seed packs | `ExpeditionInfinity_1.4.6_seed-packs.zip` |
| Hashes | `ExpeditionInfinity_1.4.6_SHA256SUMS` |

The Linux file is a plain self-contained ELF executable; after downloading,
run `chmod +x ExpeditionInfinity-1.4.6` before launching it.

## Verification

- `dotnet test`: 35/35 passed.
- `loot-audit`: clean.
- Local Normal seed `87694963`: `retoc verify: verified`.
- Seed pack `retoc verify` for Easy, Normal and Hard.
