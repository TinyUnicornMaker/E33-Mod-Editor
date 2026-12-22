# More than three enemies (battle groups, first pass)

Status: **runtime mode enabled by default in every 1.5.0 seed.** The runtime
random encounters (16 possible rosters per eligible encounter, re-rolled on
every battle start) are included in Easy, Expedition Infinity, Brutal and
custom-created 1.5.0 profiles; fixed-roster battle groups remain an opt-in
full-editor tool. Variant re-rolls are confirmed working in-game; camera
framing and larger-group offsets may still need tuning.

## Why vanilla stops at four

`BP_BattleMap` ships four `BP_jRPG_EnemyBattleSpot` child actors (slot indices
0–3). Most battle-map Blueprints inherit those anchors instead of declaring
their own, and the rest of the battle code is array-driven:

* `AC_jRPG_BattleManager.SpawnEnemies` loops the encounter's `Enemies` map keys
  and calls `SpawnEnemyOnSpot` for each one.
* `GetProperBattleSpawnPointTransform` looks up the matching spot actor by
  `SlotIndex`; there is no fallback, so a slot without an anchor spawns at the
  origin.
* `DispatchEnemiesAlongSpline` then lays the spawned enemies out along the
  map's `EnemyLineSpline`, using `FL_jRPG_CustomFunctionLibrary`'s fixed
  left-to-right order table. The vanilla table has four entries.
* `WBP_HUD_TurnOrder`, the per-enemy overhead health bars and the targeting
  groups are already dynamic — they have no three/four enemy cap.

So the limiting pieces are the **spot order tables** and the **missing spawn
transform for slots ≥ 4**, not the HUD.

## What `BattleGroupKit` changes

`src/E33ModEditor.Core/Loot/BattleGroupKit.cs` patches three vanilla assets:

| Asset | Change |
|---|---|
| `FL_jRPG_CustomFunctionLibrary` | `GetEnemyIndexesLeftToRight` and `GetEnemyIndexToBattleSpotsLeftToRight` grow to the configured capacity (vanilla four entries preserved, extra slots appended). This lets `DispatchEnemiesAlongSpline` process every enemy. |
| `BP_jRPG_Character_Battle_Base` | The enemy half of `GetBattleSpotIndexLeftToRight_(WhenFacingCharacters)` grows to the same capacity. Extra slots reuse the clamp-safe `0..2` order values. |
| `AC_jRPG_BattleManager` | `GetProperBattleSpawnPointTransform` keeps vanilla slots 0–3 on their authored anchors and aliases only extra enemy slots 4..capacity-1 to anchor 0 with a fallback offset. `SpawnEnemies` then calls `DispatchEnemiesAlongSpline` for every non-boss fight (static-location maps included). `DispatchEnemiesAlongSpline` is rewired to place the group on a capsule-spaced line centred on the centroid of the map's authored enemy spots (preserving map area/rotation and matching vanilla's average formation depth instead of the backmost spot), using each enemy's real capsule radius and scaling only if the group would exceed the map line. |

No battle-map assets, new spot actors or third-party packages are needed. Boss
fights keep their authored anchors and skip dispatch; generated non-boss groups
(including static-location maps like the Monolith Verso Draft battles) get real
capsule-size-aware placement from the spawned actors, not fixed offsets.

Default field capacity is **32** (`BattleGroupKit.FieldCapacity`). Only 4-8 is
validated in-game; 32 is an experimental stress setting. The alias chain, order
tables and offset expression are count-generic, but the four authored spot
actors, the single enemy spline (`DispatchEnemiesAlongSpline`), the per-map
cameras and the turn-order HUD were designed for small groups. Expect bunched
placement, no camera coverage and an overflowing HUD long before the bytecode
complains. `FieldCapacityOverride` lets a pack patch 32 slots while normal
rosters stay small.

**Spline dispatch guard (2026-10-29).** Vanilla `DispatchEnemiesAlongSpline`
laid every enemy on one spline curve by accumulating capsule widths; if total
width exceeded the spline it clamped and piled up. `BattleGroupKit.PatchSplineDispatch`
keeps an early-out guard for the experimental >8-enemy stress setting (enemies
then stay on their spawn transforms). Groups of 8 or fewer use the upgraded
dispatch below.

**Capsule-size-aware anchored line (2026-12-20).** `PatchDynamicSpawnLayout`
rewires `DispatchEnemiesAlongSpline` so it no longer samples the base-map
spline curve, and runs it for every non-boss fight including
`UseStaticCharacterLocations` maps:
* The line centres on the average of the map's four authored enemy spots, so
  static maps keep their authored area (e.g. Monolith `x≈950`) instead of being
  pulled onto the base `x≈400` arc, while the group sits at vanilla's average
  formation depth rather than at the backmost spot 0. This fixes the formation
  sitting noticeably farther from the party than in vanilla.
* Total capsule diameter is summed from `GetCharacterRadiusForPlacement` over
  all spawned enemies and multiplied by `CapsuleSpacingFactor` (1.3); scaling is
  `min(1, lineLength / (diameterSum × 1.3))`, so normal groups keep the extra
  30% spacing and only genuinely overflowing rosters get compressed to fit
  instead of clamping into clumps.
* Every enemy is placed at its own capsule radius × 1.3 spacing factor
  (`local_currentCharacterHalfWidth`) with the group centred on the line, giving
  about 30% more breathing room between enemies than touching capsules. The
  group still compresses uniformly when the widened span would exceed the map
  line. No fixed scatter cells are used in the active path.
* `BattleGroupKit.EnemyOffsets` remains only as the spawn-frame fallback for
  extra slots 4–6 (and the >8 stress early-out); vanilla slots 0–3 keep their
  authored anchors and zero offset. Generated rosters still write
  size-ordered slots (`OrderForFormation`), so bulky enemies stay in rear slots.

The patch composes with **Party of Five**: both kits stage
`AC_jRPG_BattleManager`, `FL_jRPG_CustomFunctionLibrary` and
`BP_jRPG_Character_Battle_Base`, and each edit is keyed to its own table/branch.
`battle-groups-smoke` applies both kits to the same staged tree and re-verifies
the battle-group tables afterwards.

## Randomizer groups

`RandomizerKit.Settings` gains:

| Setting | Default | Meaning |
|---|---|---|
| `BattleGroups` | `false` | Master toggle. Also patches field capacity when on. |
| `MaxEnemiesPerBattle` | `7` | Optional outer ceiling (1–32). Encounters are still capped per tier: T1 3, T2 4, T3 5, T4 6, T5 7. |
| `FieldCapacityOverride` | `0` | Patch this many field slots regardless of roster size (0 = use the roster max). |
| `ExtraEnemiesChance` | `50` | Percent chance per eligible encounter to add at least one enemy. |
| `ShuffleBattleRosters` | `true` | Shuffle the finished roster instead of appending adds. |

For each eligible row in `DT_jRPG_Encounters` and
`DT_WorldMap_Encounters`, the generator:

1. Reads the vanilla/current roster (all originals stay, so the representing
   Nevron is never dropped).
2. Skips bosses, alphas, superbosses, merchants/petanks, **any battle with a
   boss-flagged creature** (`IsBoss`, boss archetype or White Nevron), cut
   content, narrative fights, tutorial/test/quest rows and
   `LootCatalog.BrokenEncounters`. The only boss-flagged exception is
   `RD_Creation` in Renoir's Drafts, which is used as a regular enemy there.
   Non-random areas are skipped as well: `GA_` / `GV_` (Gestral Village and
   Dark Gestral Arena), `EN_` (Esquie's Nest), `LU_Act1_` / `CAMP_` (Lumiere
   Act 1), `FC_` (Flying Cemetery), `SL_` (Crushing Cavern),
   `DarkGestralArena_*` and `Portier_DoorSoul` (Esoteric Ruins). World-map boss
   rows (`WM_GrossTete`, `WM_Serpenphare`, `WM_Sprong` and every
   `WM_Bourgeon_*` row) are left untouched. Coastal Cave's
   `CC_Cruler*1Bruler*1` stays eligible because the Chromatic Hexga fight is
   `SC_Hexga_Alpha*1` in Stone Wave Cliffs Cave, not Coastal Cave.
3. Computes the encounter tier and its cap: **T1 3, T2 4, T3 5, T4 6, T5 7**
   (also bounded by `MaxEnemiesPerBattle`).
4. Rolls `ExtraEnemiesChance`; on a hit picks a target size between
   `current + 1` and the tier cap.
5. Fills the new slots from the **same area prefix and same tier** as a random
   original member (e.g. a `YF_` fight only draws `YF_` rows). A thin pool
   duplicates the original row rather than importing a stranger from another
   biome.
6. Optionally shuffles the roster and writes contiguous spot keys `0..N-1`.

It runs at the very end of `RandomizerKit.Apply`, after loot/stat passes and
after the variant kits have repointed endgame/world-map rows. The Endless Tower
(`DT_jRPG_Encounters_CleaTower`) is deliberately untouched for now.

## Random battle every time (runtime)

The fixed-roster mode above rewrites an encounter once at pack time. The
runtime mode uses the game's own encounter-variation mechanism instead.

Every world enemy Blueprint carries a `PossibleEncounters` array of
`FDataTableRowHandle`s. On `ReceiveBeginPlay` vanilla calls
`Array_Random(PossibleEncounters)` once and stores the result in
`SelectedEncounter`; `StartBattle` then uses that stored handle. To make the
same overworld enemy roll a fresh group every time it is attacked:

1. **Pack time** (`RandomBattles` on): generate **15** `RAND_` variant encounter
   rows per eligible original, so the family has **16 possible rosters** (the
   rewritten base row + 15 variants). Every roster is independently sized
   uniformly over the valid sizes `representativeFloor..tierCap` (T1 1–3,
   T2 1–4, T3 1–5, T4 1–6, T5 1–7). The base row keeps `BattleVariants` only
   for legacy profile compatibility; runtime always uses 16.
2. **Representative Nevron.** Overworld representative detection scans every
   world-enemy Blueprint that references the row and matches it to candidate
   enemy rows by actor folder plus name/animation tokens (`MatchScore`). Shared
   rows keep every distinct representative (e.g. Benisseur + Boucheclier,
   Orphelin Hammer/Nail/Spoon trio). Dungeon/placed rows fall back to the
   row-name lead, then the first original enemy. Every one of the 16 rosters
   includes each required representative at least once; the minimum size is
   raised to the number of required representatives (always ≤ 3, inside the
   T1 cap).
3. **Pack time**: append the 15 variant handles to every world enemy Blueprint
   whose `PossibleEncounters` references the original. The original stays in the
   array, so it remains one of the family outcomes.
4. **Pack time**: patch
   `BP_jRPG_Enemy_World_Base_Seamless.StartBattle` to call
   `Array_Random(PossibleEncounters)` and write the result to
   `SelectedEncounter` before building `FBattleStartParams`.
5. **Pack time**: rewrite eligible base rows in place with a seeded
   randomized roster (same pool rules as the variants). Level-placed
   instances, `BP_EnemyGroup`s and triggers name base rows directly and never
   consult `PossibleEncounters` — verified: the Flying Waters
   (`Level_Goblu_Main_V5`) map embeds rows such as
   `GO_Bruler*1_Demineur*1` and `GO_Demineur*2` in placed-actor data while no
   world-enemy Blueprint references those multi-enemy rows (each roaming
   `BP_EnemyWorld_*` only holds its own single-enemy encounter). Without the
   in-place rewrite those placed fights stay vanilla no matter what the
   re-roll does.
6. **Pack time + runtime**: extend the `StartBattle` patch with a
   variant-family re-pick. After the stage-1 pick, the patch breaks
   `SelectedEncounter` into its DataTable + RowName, builds the
   `RAND_<base>_r1..r15` names with string concatenation, guards on
   `DoesDataTableRowExist` for the r1 name, and — when a family exists —
   re-picks uniformly from the base row plus its 15 variants. This is what makes
   placed fights roll a fresh group every attempt: their instance arrays only
   ever name base rows, but the family is derived from the selected row at
   runtime. Rows without a family (bosses, narrative, tower, already-variant
   picks) keep the stage-1 selection untouched.
   > **Status 2026-10-29: SHIPPED and confirmed working in-game** — variants
   > plus the rewritten base seen rolling per attempt at a placed Flying Waters
   > fight. Bisect history: mode 1 (guard-only) ran clean; mode 2 crashed twice
   > on `Array_Add` defects (RValue mispointed at the array, then the dead-code
   > `EX_LocalOutVariable` operand shape — its only template source is the
   > uncalled `CheckForErrors`); live `Array_Add`s pass the array explicitly.
   > `FamilyRepipckMode` in `BattleGroupKit.cs` retains the modes if a future
   > game update ever breaks the block.

The `StartBattle` insert is the same two-statement pattern vanilla already uses
in `ReceiveBeginPlay` (`Array_Random` with two locals, then
`SelectedEncounter = OutItem`), so it reuses the existing imports and the
DataTableRowHandle local type.

Settings:

| Setting | Default | Meaning |
|---|---|---|
| `RandomBattles` | `true` | Master runtime toggle. On in every 1.5.0 preset and default profile; also patches field capacity. |
| `BattleVariants` | `15` | Legacy profile field only; runtime uses a fixed 16-roster family (base + 15 variants). |
| `BattleGroupsAreaPrefix` | `""` | Optional test filter shared with fixed-roster mode (`GO_` = Flying Waters). |

Bosses, alphas, narrative/tutorial fights and the other exclusions are the same
as the fixed-roster mode, so a boss world enemy with one authored encounter is
left with a one-entry `PossibleEncounters` array and the re-roll is a no-op.

### Caveats

* This stages every world enemy Blueprint that references an eligible encounter
  (roughly 100 in vanilla), so it is a larger override set than fixed-roster
  mode.
* `PossibleEncounters` is a class default. If a level instance overrides that
  array, the instance copy wins and will not see the appended variants. This
  was confirmed in-game for Flying Waters multi-enemy fights (they repeated the
  vanilla roster): the placed instances reference base rows directly. The
  in-place base rewrite plus the runtime family re-pick (steps 4–5 above)
  cover those fights — every battle path now rolls per attempt.
* Roaming world enemies re-roll every battle from their extended array; placed
  fights re-roll every battle from the selected base row's variant family
  (step 5) — confirmed working in-game 2026-10-29.
* The `ReceiveBeginPlay` pick is still what pre-battle checks such as
  `IsPlayerTooPowerfullToChase` see until the first battle starts. `StartBattle`
  then re-rolls, so the first battle and every subsequent one use a fresh
  `PossibleEncounters` pick.
* `random-battles-smoke` verifies the variant rows, the fixed 16-roster family,
  representative preservation (Ramasseur, shared Benisseur/Boucheclier,
  Lumiere Fleuret), per-tier size caps, boss/no-random-area exclusion,
  `RD_Creation` allowance, untouched world-map boss rows, the Gault
  `PossibleEncounters` growth to 16, the `StartBattle` insert and jump
  integrity. It does not run the game.

### Picto distribution

Battle-group encounter generation runs **after** all loot passes in
`RandomizerKit.Apply`. `RandomizeEnemyDrops` and `LootPlacement.AllocateByArea`
assign pictos per enemy row, tier and area using `LootCatalog.Checks` — they do
not inspect encounter rosters. Therefore, for the same seed:

* the set of picto IDs placed on each tier/area and each enemy row is
  unchanged; no picto is added, removed, re-tiered or re-allocated;
* only in-game drop frequency can shift, because variants can field more
  enemies per battle and can surface different same-tier/same-prefix rows (and
  duplicated rows) more often. That raises total expected drop rolls per fight
  roughly with the average roster size, rather than changing the picto pool
  distribution.

If drop-rate parity is wanted later, the per-enemy picto chances or overworld
gear odds can be scaled down to compensate; no loot-table change is required
for this encounter feature.

## Running it

```bash
CLI=src/E33ModEditor.Cli/bin/Release/net10.0/E33ModEditor.Cli.dll

# Patch-only smoke: capacity + composition with Party of Five + group writing.
dotnet $CLI battle-groups-smoke

# Runtime variant smoke: variant rows, world-enemy handle appends, StartBattle re-roll.
dotnet $CLI random-battles-smoke

# Apply to an existing staged mod (default work/mod) for a quick test.
dotnet $CLI battle-groups --mod-dir work/mod --max 7 --chance 50 --seed 123
dotnet $CLI random-battles --mod-dir work/mod --max 7 --chance 50 --seed 123

# Normal path: set Battle groups in the Randomizer, then run `rebuild-mod` / the standalone generator.
```

The full editor exposes the fixed-roster settings under **Randomizer ▸ Battle
groups (experimental)** and the runtime toggle under **Randomizer ▸ Random
battle every time**. The standalone generator exposes **Random encounters**
under **Randomizer ▸ Encounters** (on by default in every 1.5.0 profile).

## Known limits / next steps

* **Camera.** The overview/targeting camera paths are per-map. Capsule-aware
  placement keeps the authored anchor depth/area and was confirmed in-game on
  2026-12-20; a wide 6–8 enemy group may still frame tightly on some maps.
* **Static-location maps.** Non-boss fights on `UseStaticCharacterLocations`
  maps now run the same anchored, capsule-spaced layout; boss/scripted fights
  skip dispatch and keep their authored anchors.
* **Enemy visual size.** `DispatchEnemiesAlongSpline` reads real capsule bounds
  (`GetCharacterRadiusForPlacement`) for every spawned enemy, so larger enemies
  reserve proportionally more lateral space and do not overlap or hide smaller
  ones. Only when the total width exceeds the map line does spacing scale down
  uniformly. Generated rosters also keep size-ordered slots (`OrderForFormation`)
  so bulky enemies stay in rear slots.
* **Boss fights** are intentionally excluded from roster growth; their scripted
  cameras, phases and add spawns assume the authored roster.
* **Encounter rows are rewritten, not created.** New rows would not be
  referenced by world actors/triggers, so the randomizer edits the rows the game
  already uses. Adding brand-new encounter IDs needs a source-side repoint.
* **In-game validation:** capsule-size-aware placement was confirmed working
  in-game on 2026-12-20. Keep an eye on overhead bars, turn order, left/right
  targeting, free-aim target cycling, and post-battle drops in unusually wide
  groups on extreme maps.
