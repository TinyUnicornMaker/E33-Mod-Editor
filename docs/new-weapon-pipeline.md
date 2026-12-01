# New-weapon pipeline for Expedition Infinity

**Status:** production design, based on the validated TreeSword pipeline
(2026-11-24). The TreeSword is a test asset, not a shipped weapon.

This document is the end-to-end path for adding new weapons to the **single
Expedition Infinity pack**. It replaces the separate test-pack approach used
while proving the asset chain.

---

## 0. The core rule: one pack owns the tables

Expedition Infinity is one mod. It already owns the full weapon tables:

```text
DT_jRPG_Items                 (parent)
DT_jRPG_Items_Composite
DT_WeaponDefinitions
DT_WeaponIcons
```

A `.pak` cannot ship a partial row for a DataTable. It ships the **entire table
asset**. If a second pack also ships `DT_jRPG_Items`, only one of those table
assets is loaded; the other pack’s new rows disappear.

Therefore:

- New weapon rows are added to the **main build’s staged tables**.
- New weapon assets are staged in the **same `work/mod` tree**.
- The final output is **one** Expedition Infinity container set.
- The separate `zz_TreeSwordStep*_P` packs were test scaffolding only and must
  not be part of the final build.

This is the “merge strategy”: not merging two packs at runtime, but merging the
new rows/assets into the one build that owns the tables.

---

## 1. Character pools

Target: **50 new weapons**, 10 per pool.

| Pool | Characters | Notes |
| --- | --- | --- |
| Noah | Gustave / Verso | Vanilla shares the `BP_WeaponSkin_Noah_*` family. Decide per weapon whether it is Gustave-only, Verso-only, or usable by both. |
| Lune | Lune | Static staffs mostly; some vanilla specials are skeletal. |
| Maelle | Maelle | Static rapier/sword; easiest static pipeline. |
| Sciel | Sciel | Static scythe plus the always-present skeletal cards. |
| Monoco | Monoco | Every weapon is skeletal with the 47-bone rig + AnimDynamics. |

If a Noah weapon should be usable by **both** Gustave and Verso, it needs one
item row per owner (and therefore distinct item IDs) because `Item_Subtype`
selects the owner. The mesh/DA/skin can be shared.

---

## 2. Weapon identity and naming

One logical weapon uses one ID across all data:

```text
Item row name = weapon definition row name = icon row name
```

Suggested ID convention:

```text
EI_<CharOrPool>_<Name>
```

Examples:

```text
EI_Maelle_Bramble
EI_Lune_Thornstaff
EI_Monoco_Rootwheel
```

Do not start weapon IDs with `WepFx_`; that prefix is reserved for passive
effect IDs.

Paths:

```text
Mesh (static/skeletal): /Game/Mods/E33/Weapons/<Pool>/SM_<Name>
Material (optional):    /Game/Mods/E33/Weapons/<Pool>/MI_<Name>
Icon texture:           /Game/Mods/E33/UI/T_UI_<Pool>_Weapon_<Name>
Gear DA:                /Game/Gameplay/Pictos/Gear/Weapons/<Pool>/DA_WeaponPictos_<Pool>_<Name>
Skin BP:                /Game/Characters/Weapons/<Pool>/BP_WeaponSkin_<Pool>_<Name>
```

Every cloned asset must have a unique `UAsset.FolderName`, or IoStore will
collapse the clone.

---

## 3. What a new weapon needs

| Piece | Asset / table | Authoring rule |
| --- | --- | --- |
| Identity | `DT_jRPG_Items` **parent** | Clone a same-owner donor. Set `Item_HardcodedName`, display name/description, `Item_Type=NewEnumerator0`, owner `Item_Subtype`, `Pictos_Data` → new DA, `Item_Icon` character HUD icon. Leave `Weapon_SkeletalMesh` / `Pictos_SkinTexture` empty. |
| Stats | `DT_WeaponDefinitions` | Clone donor. Set `DefinitionID`, `BaseStatsMultipliers`, `AttributeScaling`, `BaseDamageType`, `FreeAimDamageType`, chroma / Free Aim multipliers. **Leave `Level1Lumina`…`Level5Lumina` empty.** |
| Icon row | `DT_WeaponIcons` | Clone donor icon row. Set `WeaponIcon` to the new texture; keep/clone `IconTransform` and `BackgroundTexture` (use `Angle=+45` instead of the donor `-135` if the icon texture is hilt-bottom). |
| Gear DA | `DA_WeaponPictos_<Pool>_<Name>` | Clone donor DA. Set `WeaponSkin` to the new skin BP class. |
| Skin BP | `BP_WeaponSkin_<Pool>_<Name>` | Clone same-pool donor. Set mesh component(s), `OverrideMaterials` if used, transforms, and visual/glow/trail values. |
| Mesh | `SM_*` / `SK_*` | New cooked asset or a retargeted vanilla mesh. |
| Material | `MI_*` | New cooked MI, cloned vanilla MI, or no override (mesh material). |
| Localization | `ST_Items` + `Game.locres` | New `ITEM_<Id>_Name` / `ITEM_<Id>_Description` keys. |
| Placement | Tier Editor / `item_tiers.json` | Required for randomizer passives and drops. |

Do **not** add the new rows to `DT_jRPG_Items_Composite`. Add them to the parent
table; the main build’s composite already consumes the parent.

---

## 4. Passive rule: leave them empty

New weapons do **not** author passives.

When cloning the definition row:

```text
Level1Lumina =
Level2Lumina =
Level3Lumina =
Level4Lumina =
Level5Lumina =
```

Expedition Infinity’s randomizer fills 1–5 passives from the effect pool based
on the weapon’s item tier and the randomizer settings. `WeaponPassiveSlotKit`
adds the fifth field to every row; `RandomizerKit` fills it.

Consequences:

- Do not copy `CritAppliesBurn`, `AttackBurn`, etc. from the donor.
- Do not add `WepFx_*` IDs in the definition row.
- The new weapon must be placed in the **Weapons T1–T5** tier list. If it is
  Unplaced, the randomizer does not fill its passives and it will be passive-less.
- The final pack must run with **Randomize weapon passives** enabled. If that
  toggle is off, new weapons intentionally keep empty slots.
- The randomizer’s existing character/element/condition rules apply:
  Lune stain effects are element-gated, Monoco mask loops are blocked, etc.
  No per-weapon extra logic is needed.

Stats and element are still authored per weapon; only passives are random.

---

## 5. Asset pipeline: GLB to cooked game asset

### 5.1 Model preparation

Input: text/image → 3D → **GLB**.

Before importing:

1. Scale to the donor/reference length. UE is centimetres; glTF is metres.
2. Put the grip at the origin. The weapon’s local long axis should be **+Y** in
   UE, matching the donor.
3. For static weapons, match the donor’s local orientation and pivot. For
   Maelle the blade component is `Weapon_R_SM_Blade`; for Lune the staff is on
   `Weapon_L_SM_Blade`.
4. UV unwrap. AI meshes often have no UV0.
5. Clean normals and remove degenerate faces. **Simplify only with a
   UV/attribute-aware tool** (see below); do not use Blender's unconstrained
   Collapse Decimate on a textured mesh.
6. Keep a single/few material slots; use the vanilla master
   `M_WeaponsTestPacked` when possible.
7. Export GLB (or FBX via Blender if a rig is needed).

#### UV-safe simplification

Blender's `remove_doubles` + Decimate Collapse at a low ratio welds across UV
seams and interpolates the atlas into noise. The model can still look fine in
the viewport without textures, but the game samples the wrong islands and the
texture becomes a streaky mess. For ~20–30k triangles use meshoptimizer via
`gltf-transform`:

```bash
npx --yes @gltf-transform/cli weld input.glb work/models/<name>_welded.glb
npx --yes @gltf-transform/cli simplify work/models/<name>_welded.glb \
  work/models/<name>_simplified.glb --ratio 0.03 --error 1
```

`weld` only merges bitwise-identical vertices, so UV seams stay split.
`simplify` is attribute-aware and preserves the UV mapping. Apply the final
axis/pivot/scale transform in Blender afterward without welding or decimating.

If the source has no usable UVs, or if simplification still damages the atlas,
unwrap the low-poly and **bake** BaseColor/Normal/ORM from the high-poly source
to the new UVs. Never ship a decimated textured mesh without checking it in
game or with a UV/texture preview.

For forge projects, use the **refined textured GLB** (for example
`runs/<timestamp>-refine/model.glb`). Its `refined_raw.glb` sibling is an
untextured, no-UV intermediate and must not be the export source. The
Pixal3D build GLB under `runs/...-model/` is the fallback if refinement is
suspect; both should render the same blue shell.

### 5.2 Static vs skeletal

| Character/pool | Mesh component | Model requirement |
| --- | --- | --- |
| Maelle | `Weapon_R_SM_Blade` (+ handle) | Static mesh; one- or two-piece. |
| Lune | `Weapon_L_SM_Blade` | Static staff; one mesh. |
| Sciel | `Weapon_R_SM_Handle` scythe + skeletal cards | Static scythe; cards remain on the donor skin. |
| Gustave / Verso | Noah blade/handle/dagger/gun components | Static multi-part; clone a simple Noah skin. |
| Monoco | `WeaponMesh_R_SK` | Skinned skeletal mesh; 47-bone skeleton + AnimDynamics ABP. |
| Vanilla specials (Lune/Maelle/Sciel/Noah) | `WeaponMesh_R_SK` | Avoid as donors for static weapons. |

Monoco-specific:

- All 15 vanilla meshes share `SK_Monoco_Weapon_Skeleton`.
- Each mesh carries a `PostProcessAnimBlueprint` with `AnimDynamics` nodes.
- The ABP binds named bones (`Chain_01..06`, `Rope_*`, `Candy_*`, etc.).
- Reuse the vanilla skeleton and an existing ABP where possible; design the new
  mesh around the existing chain/rope bones.
- A new bone layout needs a new skeleton + new AnimDynamics ABP.
- A rigid root-skinned mesh is the cheap fallback; it follows the hand but does
  not sway.

### 5.3 UE import and cook

Use **UE 5.4.4**. Our test showed that a **Linux UE 5.4 cook** of a static mesh,
material, textures, and icon loaded correctly in the Windows game. Treat that
as validated for static assets, but keep a Windows launch check as the release
gate.

1. Import the GLB as a Static Mesh (or Skeletal Mesh):
   - metres → centimetres; check size.
   - Combine Meshes on.
   - Generate Lightmap UVs off.
   - Auto Generate Collision off.
   - Nanite off.
   - Materials/textures on if using the AI material; off if using a vanilla MI.
2. Save to `/Game/Mods/E33/Weapons/<Pool>/`.
3. **Verify the imported material instance.** The glTF/Interchange importer
   creates a `MaterialInstanceConstant` (not a `Material`) whose parent is
   `/Interchange/gltf/MaterialInstances/MI_Default_Opaque_DS`. Its
   `TextureParameterValues` can be **null** after renames, which renders the
   weapon untextured even though the textures cooked. Bind all four parameters
   by name:
   - `BaseColorTexture` → `T_<Name>_BaseColor`
   - `NormalTexture` → `T_<Name>_Normal`
   - `MetallicRoughnessTexture` → `T_<Name>_ORM`
   - `OcclusionTexture` → `T_<Name>_ORM`
   Check the cooked asset with `dumpcdo`: each texture parameter must show an
   object import, not `obj=null`.
   If the importer created `Image_0`/`Image_1`/`Image_2-Image_3` and those were
   renamed later, the MI can still point at the old package paths and fall back
   to the Interchange white/default textures. Rename in-editor so references
   follow, or rewrite the MI's package/object imports before cooking.
   **Also verify the pixels.** A texture asset can have the right name but the
   wrong image content (for example, `T_<Name>_BaseColor` actually containing
   the ORM image) after an import/rename round-trip. Names and `obj` imports
   alone do not prove the material is correct. Capture an unlit/base-color
   render, or create a temporary unlit material from the BaseColor texture and
   confirm the blue/shell/etc. albedo is visible before cooking.
4. Put the asset in a saved level or cook-all, then cook for the target.
5. Copy the cooked `.uasset` / `.uexp` / `.ubulk` tree into:

```text
work/mod/Sandfall/Content/Mods/E33/Weapons/<Pool>/
```

The skin BP points at the cooked package path, not the source GLB.

### 5.4 Icon pipeline

Validated format for weapon-panel icons:

- **137 × 512** PNG, transparent background.
- Vertical composition: the hilt and blade must lie on the same vertical axis.
- Leave ~15–20 px transparent margin at the **tip end** so the blade tip is
  never clipped.
- Use the donor icon row’s `IconTransform` and `BackgroundTexture`. For Maelle
  swords that is `Angle=-135`, scale `1`, `T_UI_LongWeaponBackground`.
- **Texture orientation and the angle must agree.** Vanilla Maelle icons are
  authored with the **hilt at the top and tip at the bottom**; their
  `Angle=-135` puts the hilt at the bottom-left in the UI.
  - If the render has the hilt at the **top**, keep `Angle=-135`.
  - If the render has the hilt at the **bottom** (the Francium render), keep
    the texture and set `Angle=+45` — exactly 180° from the donor angle. The
    hilt still lands bottom-left.
  - Alternatively, rotate the render 180° before cooking and keep `-135`.
- Do not use a horizontal square icon; it will not match the list orientation.
- Cook the PNG as a `Texture2D` in UE and copy it to
  `work/mod/Sandfall/Content/Mods/E33/UI/`.

The final DT_WeaponIcons row should point at the cooked texture, not the PNG.

---

## 6. DA and skin Blueprint rules

### 6.1 DA soft-class path

`DA_WeaponPictos_*.WeaponSkin` is a **soft class**, stored as:

```text
FSoftObjectPath(
  PackageName = /Game/Characters/Weapons/<Pool>/BP_WeaponSkin_<Pool>_<Name>,
  AssetName   = BP_WeaponSkin_<Pool>_<Name>_C,
  SubPath     = ""
)
```

The class name (`_C`) goes in `AssetName`; `SubPathString` is empty. Putting
`_C` in `SubPathString` makes the game fail to load the skin and fall back to
the character’s base weapon.

### 6.2 Skin Blueprint

Clone a same-pool donor:

- Retarget `FolderName` and package/name.
- Set `Weapon_R_SM_Blade.StaticMesh` (or `Weapon_L_SM_Blade` for Lune).
- Set both `SkeletalMesh` and `SkinnedAsset` for skeletal components.
- If using a new MI, set `OverrideMaterials`.
- Keep the donor’s relative location/rotation/scale unless the new pivot differs.
- Preserve/retune `Color`, `Emissive Color`, `Glow`, `Fresnel Power`, trail
  colours.
- Do not edit the shared `MI_Monoco_Weapon_A` or other vanilla MIs in place.

### 6.3 FolderName

Every cloned DA and skin BP must have a unique `UAsset.FolderName`; verify with:

```bash
retoc list --path <pack>.utoc
```

---

## 7. Build integration

Insert `WeaponsCreateKit` into `FullPackKit` **after** the create-table stage
and **before** the weapon curve / over-level / drop-level / bulk-upgrade /
passive-slot / randomizer stages:

```text
PictosCreateKit.CopyCreateTables
WeaponEffectsCreateKit.Inject
WeaponsCreateKit.Inject          ← new
WeaponCurveKit.Apply
WeaponOverLevelKit.Apply
WeaponDropLevelKit.Apply
WeaponBulkUpgradeKit.Apply
WeaponPassiveSlotKit.Apply
RandomizerKit.Apply
LocalizationKit.Apply
Retoc.PackCombined
```

`WeaponsCreateKit` must:

1. Use the **main staged tables** as the base (not vanilla copies).
2. Clone/insert the item, definition, and icon rows; leave passives empty.
3. Clone DA/skin BPs and stage cooked meshes/materials/icons.
4. Add tier placements; unplaced weapons will not receive random passives.
5. Add locres keys.
6. Never write to `DT_jRPG_Items_Composite`.
7. Never create a second table-owning pack.

The final output is one Expedition Infinity container set. The test packs are
discarded.

---

## 8. 50-weapon batch plan

Per weapon, the spec should carry:

```json
{
  "id": "EI_Maelle_Bramble",
  "pool": "Maelle",
  "owner": "Maelle",
  "donor": "Brulerum",
  "displayName": "Bramble",
  "description": "A living branch forged into a blade.",
  "element": "Fire",
  "stats": {
    "baseMultiplier": 1.0,
    "attributeScaling": { "Agility": "A", "Luck": "S" }
  },
  "passives": [],
  "mesh": "/Game/Mods/E33/Weapons/Maelle/SM_Bramble",
  "skin": {
    "donor": "BP_WeaponSkin_Maelle_Brulerum",
    "mode": "static",
    "meshProperty": "Weapon_R_SM_Blade"
  },
  "material": {
    "mode": "vanilla",
    "mi": "/Game/Characters/Heros/Maelle/Sword/Texture/MI_Maelle_Last"
  },
  "icon": {
    "texture": "/Game/Mods/E33/UI/T_UI_Maelle_Weapon_Bramble",
    "donorRow": "Brulerum"
  },
  "tier": "T3",
  "placement": ["save-editor-first"]
}
```

`"passives": []` is deliberate.

The creator should generate:

- 50 new item rows
- 50 definition rows (empty passives)
- 50 icon rows
- 50 DAs
- 50 skin BPs
- 50 meshes (or reused vanilla meshes)
- 50 icon textures
- locres keys
- tier placements

The 10 Monoco weapons add the skeletal/ABP work; the rest are mostly static.

---

## 9. Randomizer and tier placement

For a new weapon to get passives:

1. Add its ID to `src/E33ModEditor.Core/Loot/Data/item_tiers.json` under
   `Weapon` T1–T5, or place it in the Tier Editor.
2. Keep `Level1Lumina`…`Level5Lumina` empty.
3. Keep **Randomize weapon passives** enabled in the final build.
4. Run:
   - `fx-roll` for effect/condition checks
   - `rando-smoke` for weapon stat/element rolls
   - `loot-audit` to confirm every tier ID resolves
   - `retoc verify` for the final pack

If a weapon is Unplaced, it will not receive random passives. That is expected,
but not what the final 50 should do.

---

## 10. Localization

Add per weapon:

```text
ITEM_<Id>_Name
ITEM_<Id>_Description
```

to the localization catalogs and build `Game.locres`. Culture-invariant FText
works for a test, but the production pack should use the normal catalog path so
all six shipped languages cover the 50 weapons.

---

## 11. QA checklist

For each weapon:

- [ ] ID matches in item, definition, and icon tables
- [ ] owner `Item_Subtype` matches the intended character
- [ ] `Pictos_Data` points at the new DA
- [ ] DA `WeaponSkin` soft class path has `_C` in `AssetName`, empty `SubPath`
- [ ] skin BP `FolderName` unique
- [ ] static mesh component references the cooked mesh
- [ ] skeletal mesh references `SkeletalMesh` **and** `SkinnedAsset`
- [ ] `PostProcessAnimBlueprint` present for Monoco/skeletal motion
- [ ] icon is 137×512, hilt bottom-left in the UI, blade tip not clipped
- [ ] `IconTransform.Angle` compensates for the texture's hilt orientation
  (`-135` for hilt-top donor-style icons, `+45` for hilt-bottom renders)
- [ ] imported material instance has non-null BaseColor/Normal/ORM/Occlusion
  texture parameters (`dumpcdo` shows object imports, not `obj=null`)
- [ ] all passives are empty
- [ ] weapon is in a T1–T5 tier
- [ ] names/descriptions in locres
- [ ] pack contains all new assets; no duplicate `/Game/...` paths
- [ ] `loot-audit`, `fx-roll`, `rando-smoke`, `retoc verify` pass
- [ ] in-game: appears, equips, correct mesh/icon/stats, random passives appear
- [ ] save loads and round-trips
- [ ] menu preview and cinematics checked where relevant

Batch checks:

- [ ] no second table-owning pack is installed
- [ ] main pack has the new rows in its staged tables
- [ ] randomizer passives are populated on all placed new weapons
- [ ] no vanilla weapon rows were lost when cloning
- [ ] item and definition row counts increase by exactly 50
- [ ] icon row count increases by exactly 50

---

## 12. Known traps

1. **Two table-owning packs** — the main pack silently wins; new rows vanish.
2. **`DT_jRPG_Items_Composite`** — add rows to the parent, not the composite.
3. **Soft class path** — class name `_C` belongs in `AssetName`, not `SubPath`.
4. **`FolderName`** — duplicate folder names collapse cloned DA/skin assets.
5. **Icons** — square/horizontal icons appear sideways and clip; use 137×512
   vertical with the hilt bottom-left in the UI. The texture and
   `IconTransform.Angle` must agree: donor-style hilt-top textures use `-135`;
   hilt-bottom renders need `+45`.
6. **Passives** — a cloned donor’s passives must be cleared; otherwise the
   randomizer has no empty slots.
7. **Tier placement** — unplaced weapons get no random passives.
8. **Linux cook** — static mesh/material/texture/icon passed our Windows test;
   still run a Windows launch check. Skeletal Monoco assets need their own test.
9. **Monoco rig** — a new mesh without the expected bone names will not move;
   a new bone layout needs a new ABP.
10. **Skin preview / cinematics** — separate weapon props may not use new skins;
    test if relevant.
11. **Untextured weapon** — the Interchange glTF material instance can lose its
    `TextureParameterValues` after image/material renames. The mesh then loads
    with a valid material but no textures. Bind the four parameters and confirm
    the cooked material shows object imports.
12. **Decimation destroying UVs** — Blender's Collapse Decimate at low ratios,
    especially after `remove_doubles`, destroys the texture atlas even though
    the mesh geometry is recognizable. Use `gltf-transform simplify` (or bake
    to new UVs) and inspect a textured render before cooking.
13. **Right texture name, wrong pixels** — after a mesh/material reimport, a
    reused `T_<Name>_BaseColor` can contain the ORM, normal, or an old version
    of the albedo. The material binds successfully and the mesh is not
    “untextured”; it just looks wrong/gold/streaky. Validate the actual base
    color with an unlit render, not only the parameter names.

---

## 13. What is automated vs art work

Automated by the editor/creator:

- Table row clones and field edits
- DA/skin BP clones, FolderName retargeting, mesh/material references
- Icon table edits and locres keys
- Tier placement
- Staging cooked assets and packing one Expedition Infinity build
- Icon rendering from the prepared model (Blender)
- Validation/smoke tests

Still art/manual:

- Text → image → 3D generation and cleanup
- UV/normals/decimation
- Monoco rigging, skin weights, and AnimDynamics ABP authoring
- Final visual acceptance in game

---

## 14. Current validated state

The TreeSword test proved:

- table rows + new DA + cloned skin BP + new mesh/material + custom icon all
  work in the Windows game
- Linux UE 5.4 cooking works for the static mesh, material, textures, and icon
- the soft-class path and icon orientation/format are now known
- the only reason the test needs the main pack disabled is table ownership

The next production step is to move the validated row/asset logic into
`WeaponsCreateKit`, add the 50 specs, and merge them into the main Expedition
Infinity build before the randomizer stage.
