# New weapons (including new models) — not built yet

Notes only. There is no weapon-creator module. Custom **effects** are
`docs/custom-weapon-effects.md`. Custom **pictos** are `docs/custom-pictos.md`.
The asset-level investigation (runtime chain, Monoco skeletal rig, retexture
options, cook requirements) is
[weapon-modding-feasibility.md](weapon-modding-feasibility.md). The full
production pipeline for the 50-weapon Expedition Infinity extension is
[new-weapon-pipeline.md](new-weapon-pipeline.md).

## What a vanilla weapon is

135 weapons. The same id is a row in **three** tables: `DT_WeaponDefinitions`,
`DT_jRPG_Items` (parent) and `DT_WeaponIcons`. Item row name = definition row
name = icon row name.

| Piece | Asset | Role |
| --- | --- | --- |
| Identity | `DT_jRPG_Items` **parent** | Runtime lookup. Extra rows on `DT_jRPG_Items_Composite` are wiped on load. `Weapon_SkeletalMesh` and `Pictos_SkinTexture` are unused by the weapon spawn path (`Pictos_SkinTexture` is applied to the character mesh, not the weapon). |
| Stats / passives / elements | `DT_WeaponDefinitions` | Shared 1–33 curve × `BaseStatsMultipliers`; chroma / Free Aim multipliers; up to 3 attribute grades; `BaseDamageType` / `FreeAimDamageType`; `Level1Lumina`…`Level5Lumina` (slots unlock at the tier ends 33/66/111/222/333; `Level5Lumina` is added by `WeaponPassiveSlotKit`). Every slot is empty on vanilla weapons. |
| Display | `Item_DisplayName` / `ItemDescription` | Culture-invariant FText for new ids (same locres trap as pictos). |
| Owner | `Item_Subtype` | Lune, Maelle, Sciel, Gustave, Verso, Monoco. |
| Weapon icon | `DT_WeaponIcons` | `WBP_WeaponIcon.LoadWeaponIcon` does `GetDataTableRowFromName`. A missing row leaves the weapon with no icon. Clone the donor row and point `WeaponIcon` at an existing texture if there is no new icon art. |
| Gear DA | `DA_WeaponPictos_<Char>_<Id>` class `BP_DataAsset_Weapon_C` | One field: `WeaponSkin` → a **soft class** reference to a skin Blueprint (`TSoftClassPtr<BP_WeaponSkin_C>`, not a soft object). |
| Look | `BP_WeaponSkin_<Char>_<Id>` | An Actor spawned by the character and attached to the hand. Static weapons use blade / handle / gun components; skeletal weapons use `WeaponMesh_R_SK` (attached to socket `weapon_r`) plus a mesh `PostProcessAnimBlueprint`. Gustave and Verso share the Noah skin family (`BP_WeaponSkin_Noah_Lanceram`). |
| Inventory | save `InventoryItems` + `WeaponProgressions` | Save Editor catalog comes from `DT_WeaponDefinitions`. |
| Placement | Chests / Drops / Tier Editor | Separate from a creator, same rule as pictos. |

## Monoco

Monoco is the extreme case: **every** Monoco weapon skin is a skeletal mesh
with a 47-bone secondary-motion skeleton and a post-process AnimBP using
`AnimDynamics`. The movement is simulated chain/rope/cloth bones, not baked
animation. A static-mesh swap is not possible on `WeaponMesh_R_SK`; a new
model must be skinned to `SK_Monoco_Weapon_Skeleton` (or ship a new
skeleton + AnimBP), and the mesh asset must carry a compatible
`PostProcessAnimBlueprint`. See
[weapon-modding-feasibility.md](weapon-modding-feasibility.md) → *Monoco deep
dive* for the ABP→bone map and the reuse/rigid/new-rig options.

Other characters also have skeletal special weapons (Lune 7, Sciel 7,
Maelle 3, Noah/Gustave 4), but most of their skins are static.

Clone a neighbour of the **same character**. Retarget `UAsset.FolderName` on
every DA and skin clone or IoStore collapses them (Accelerating Heal class of
bug).

## v1 without new art (still not built)

Clone item + definition + icon row + DA, **reuse** an existing
`BP_WeaponSkin_*`. New id, name, stats, elements, `WepFx_*` or vanilla
passives, old look. That is enough to put extra weapons in the save editor
and in chests. A weapon with a null `WeaponSkin` still shows the character's
`BaseWeaponSkinIfNoWeaponEquipped`; Monoco's battle BP references
`BP_WeaponSkin_Monoco_Base` (the likely fallback). Point the DA at a real
skin rather than relying on that.

## Retexture without cooking

The weapon materials are `MaterialInstanceConstant`s under the shared master
`M_WeaponsTestPacked`. There are three levels:

1. **Colour / glow / trail retune** — clone the skin BP and edit `Color`,
   `Emissive Color`, `Glow`, `Fresnel Power`, `Trail Color`,
   `Trail Emissive Color`. `BP_WeaponSkin.SetWeaponMaterialParameter` pushes
   those to every weapon material. No new assets. This is already how vanilla
   skins differ (e.g. Monoco Baguette `Glow 0` vs Grandaro `Glow 20`).
2. **Material override** — clone an MI, repoint its `AR` / `CAoO` / `NME`
   texture parameters to another vanilla texture and/or change the
   vector/scalar parameters, then set the skin BP component's
   `OverrideMaterials`. Vanilla examples: `BP_WeaponSkin_Lune_Sirenim_1` →
   `MI_Lune_Weapon_Glissando_2`; `BP_WeaponSkin_Sciel_Base` →
   `M_Cards_NoState`; `BP_WeaponSkin_Verso_Base` → `MI_NoahSwordBase`.
   `MaelleHairKit.Retint` proves the UAssetAPI parameter-editing pattern.
3. **New texture art** — not possible in-repo. `AR` / `CAoO` / `NME` are
   packed channels; cook a new `Texture2D` + MI in Unreal 5.4.

Do not edit the shared `MI_Monoco_Weapon_A` in place unless the change should
hit every weapon using it. Clone it and override per skin. New MIs must expose
`Color`, `EmissiveColor`, `FresnelColor`, `Glow` and `FresnelPower`, or the
game's tint/glow/summon feedback silently disappears.

## New models / textures

Lanceram’s skin references pieces such as:

- `/Game/Characters/Heros/Noah/Weapons/SM_Gustave_Weapon_Blade_Lanceram_01`
- `SM_Gustave_Weapon_Dagger_Lanceram_01`
- `SM_Gustave_Weapon_Gun_Lanceram_01`

plus trail / FX components. Socket / component names include
`Weapon_L_SM_Blade`, `Weapon_L_SM_Handle`, `Weapon_R_SM_Blade`,
`Weapon_R_SM_Handle`.

### Export (out of the game)

`retoc to-legacy` already extracts the packages. This repo’s CUE4Parse can
**read** static meshes and textures. It does not include CUE4Parse.Conversion
(glTF / PSK / PNG writers). Practical export today is FModel: mesh → glTF,
texture → PNG/DDS. An in-editor export would add that conversion package.

### Import (new art into the game)

UAssetAPI cannot author a valid UE5.4 `StaticMesh` / `SkeletalMesh` /
`Texture2D` / material from an FBX or PNG. Cook in Unreal 5.4, then pack:

1. Unreal 5.4 project (dummy cook project is enough).
2. Import FBX with the **same socket / component names** the skin Blueprint
   expects. Static weapons use the `SM_*` blade / handle components; skeletal
   weapons use `WeaponMesh_R_SK`.
   For a textured high-poly source, simplify with a UV/attribute-aware tool
   (`gltf-transform simplify`) rather than Blender Collapse Decimate; Blender
   decimation at low ratios destroys UV islands and turns the texture into
   streaks. Check a textured render before cooking.
3. Materials: reuse vanilla MI_* or cook new ones and pack them beside the
   mesh. Keep new MIs under `M_WeaponsTestPacked`. A glTF/Interchange import
   creates a `MaterialInstanceConstant` whose BaseColor/Normal/ORM/Occlusion
   texture parameters can be null after asset renames; bind them explicitly
   before cooking (see the pipeline checklist). Reused texture assets must also
   be checked by **pixels**, not just names: a `T_*_BaseColor` can accidentally
   hold the ORM/normal image and make the weapon look gold or streaked.
4. Monoco skeletal models: skin to `SK_Monoco_Weapon_Skeleton` (or ship a new
   skeleton + AnimBP) and set the mesh asset's `PostProcessAnimBlueprint`.
   Reusing a vanilla ABP requires its exact bone names; see
   [weapon-modding-feasibility.md](weapon-modding-feasibility.md) for the
   ABP→bone map.
5. Cook, copy `.uasset` / `.uexp` / `.ubulk` into `work/mod`.
6. Clone `BP_WeaponSkin_*`, retarget `FolderName`, point mesh components at
   the new `SM_*` / `SK_*` packages and set `SkeletalMesh` **and**
   `SkinnedAsset` on skeletal components.
7. Clone `DA_WeaponPictos_*`, point `WeaponSkin` at the new skin BP.
8. Clone `DT_WeaponIcons` (and the item/definition rows) for the new id.
9. `retoc list --path` must show unique `/Game/...` paths for DA, skin,
   icon-table copy, and each mesh. Matching `.pak` / `.utoc` / `.ucas` from
   one pack.

Until a cook station exists, new weapons should reuse or retarget vanilla
`SM_*` (clone a skin Blueprint and swap mesh paths to another vanilla blade).
That swap does not need Unreal. A brand-new blade does. For Monoco, a rigid
root-skinned skeletal mesh (no AnimBP) is the lowest-cost new-model fallback;
reusing `Chain_01..06` and the generic ABP is the first moving-model target.

Easiest character for a first **new model**: **Maelle** (one static blade +
optional static handle, no skeletal/cards), then **Lune** (one static staff,
but an empty skeletal mesh is hidden by an `invisible` material override).
Gustave/Verso need 3–4 static pieces; Sciel adds skeletal cards; Monoco is
fully skeletal. Details and donor lists:
[weapon-modding-feasibility.md](weapon-modding-feasibility.md) → *Which
character is easiest for a new model?*

## Do not invent

- Per-weapon level curves. One shared `DT_WeaponScalingTable`.
- Composite-only item rows.
- Shop / drop edits from a future creator.
- New combat graphs from scratch (use `docs/custom-weapon-effects.md`).
