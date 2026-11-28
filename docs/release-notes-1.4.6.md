# Expedition Infinity 1.4.6 — damage, loot and new weapons

Released 2026-11-28. **Standalone generator and seed-pack update** for
Windows x64 and Linux x64. Seed packs use `_v1.4.6_P`.

## Damage

- Damage caps now depend on the source instead of sharing one flat cap. Skills,
  counters, base attacks, Free Aim, Burn and Lumina each have their own limit.
- Normal and Ultima damage caps can be adjusted in the generator. Setting a cap
  to `0` removes it.
- Free Aim has an optional repeat-shot penalty, enabled by default.
- Burn now uses the correct damage reason, and the Ultima caps for Burn and
  Lumina have been raised.
- Target glow is available as an optional quality-of-life setting.

## Picto distribution

- Pictos and weapons are assigned in tier order, so high-tier loot is placed
  before shops and chests begin repeating items.
- Shops and chests prefer items that have not been placed yet, then fall back
  to tier-appropriate repeats.
- Tint shards and potency shapes stay within T1–T3.
- T4/T5 bosses use one high-tier weapon or picto plus T1–T3 pictos. Hand-authored
  boss packages keep their designed rewards.
- Unreachable fight variants now copy their playable counterpart’s drops, and
  the remaining unreachable non-tutorial rows drop nothing.

## Weapon distribution and new weapons

- **Reacher weapon variants** are now included at **T4**.
- **Siren weapon variants** are now included at **T3**.
- **VD DLC weapon variants** are now included at **T5**.
- **Baguettes** are now included at **T1**.
- That adds **36 weapon variants** to the pools: 10 Reacher, 10 Siren,
  11 VD and 5 Baguettes.
- These family weapons now display correctly in shops with their real names,
  icons, levels and stats instead of question-mark placeholders.
- Test-only custom weapon content is excluded from mainline seeds.

## Seed packs

The release includes three seeds:

- **Easy** — seed `61281975`
- **Normal** — seed `87694963`
- **Hard** — seed `23035873`

See `SEED-DIFFERENCES.md` in the seed-pack folder for the gameplay differences.

## Download

- **Windows x64:** `ExpeditionInfinity-1.4.6.exe`
- **Linux x64:** `ExpeditionInfinity-1.4.6`
- **Seed packs:** `ExpeditionInfinity_1.4.6_seed-packs.zip`
- **Hashes:** `ExpeditionInfinity_1.4.6_SHA256SUMS`

The Linux file is a plain self-contained ELF executable. Run
`chmod +x ExpeditionInfinity-1.4.6` before launching it.
