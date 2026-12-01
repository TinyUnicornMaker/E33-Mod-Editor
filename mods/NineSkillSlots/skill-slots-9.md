# Nine equipped skills (experimental)

Standalone, export-only build of the 6→9 equipped-skill expansion.

## Build

```bash
export PATH="$HOME/.dotnet:$PATH"
export DOTNET_ROOT="$HOME/.dotnet"
CLI=src/E33ModEditor.Cli/bin/Release/net10.0/E33ModEditor.Cli.dll

dotnet "$CLI" skill-slots --out work/mod_skill9
```

This writes `Export/SkillSlots9_P.pak/.utoc/.ucas` and **does not copy
anything into `~mods`**. Install manually only after the other mods you are
testing are out of the way. To remove it later, delete those three files from
`~mods`.

## What it changes

| Asset | Change |
|---|---|
| `FL_GameConstants` | `GetMaxSkillsCount` multiplier 2 → 3, so the data cap is 9 |
| `WBP_HUD_SkillWheel` | adds a third `WBP_HUD_SkillList-Active` column and extends the left/right column state machine to three columns |
| `WBP_GM_AssignedSkills` | 3×3 grid (`Skill0..Skill8`), matching click/focus handlers and delegate bindings |
| `WBP_GM_SkillsPanel` | `PreSelectSlot` arrays include `Skill6..8` |

The battle wheel still uses the same three face-button input actions
(`IA_Battle_FirstSkill` / `SecondSkill` / `ThirdSkill`); the column toggle
cycles **left → right → third → left**. Six-skill characters keep the
vanilla two-column behaviour.

The mod editor save panel now exposes 9 equipped-skill slots.

## Known limitations

- `WBP_GM_AssignedSkillsShort` (the small strip on the character overview)
  still draws six slots. The equipment screen is the authoritative one.
- `ForceSkillButton` only searches the left/right columns. Story moments that
  force a specific skill button should still work for the first six skills.
- This overrides `FL_GameConstants`, `WBP_HUD_SkillWheel`,
  `WBP_GM_AssignedSkills` and `WBP_GM_SkillsPanel`. Load-order conflicts with
  other UI/gameplay mods that touch the same assets are possible.
- `FL_GameConstants` is also where the weapon-overlevel kit stores its
  333 upgrade cap. This standalone pack starts from vanilla, so installing it
  over a weapon-overlevel pack will reset that cap unless the two are merged
  or load order is managed. Do not install both blindly.

## Smoke / verification

`skill-slots` runs `SkillSlotsKit.Verify` before packing and refuses to ship
unless it finds the 9-cap, the third wheel column and all nine menu slots.
After packing, `retoc verify` can be run on the `.utoc`.
