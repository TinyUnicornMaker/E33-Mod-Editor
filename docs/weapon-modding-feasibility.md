# Weapon modding feasibility — data, retextures, new models, and Monoco

**Status:** investigation only, 2026-11-23. No game assets or mod code were
changed. All findings below come from reading the shipped UE 5.4 containers
with the repo's `retoc` + UAssetAPI CLI (`exports`, `dumpcdo`, `dumpasset`,
`kistree`, `names`, `dump`) and from the existing kit code.

See also: [custom-weapons.md](custom-weapons.md) (data pipeline),
[custom-weapon-effects.md](custom-weapon-effects.md) (passives),
[new-weapon-pipeline.md](new-weapon-pipeline.md) (production pipeline for the
50-weapon Expedition Infinity extension),
[localization.md](localization.md) (new item names).

---

## Bottom line

| Goal | Feasible without cooking? | Difficulty | Main blocker |
| --- | --- | --- | --- |
| New weapon that reuses an existing look | **Yes** | Low | Three tables + one DA + one skin reference |
| Recolour / glow / trail retune | **Yes** | Low | Clone the skin BP, edit colour/glow properties |
| Swap in another vanilla texture | **Yes** | Medium | Clone the MI, repoint `AR`/`CAoO`/`NME` |
| Brand-new texture art | No | Medium | `Texture2D` cooking; repo has no texture writer |
| Brand-new static mesh weapon | No | Medium | `StaticMesh` cooking + skin BP clone |
| Brand-new skeletal weapon (non-Monoco) | No | Medium–High | Skeleton + post-process AnimBP cooking |
| Brand-new **Monoco** moving weapon, reusing the vanilla rig | No | High | Skinning to the 47-bone weapon skeleton |
| Brand-new **Monoco** moving weapon, new rig/ABP | No | Very high | Skeleton + AnimDynamics AnimBP authoring |

The data side is already 90% solved by the way pictos are created
(`PictosCreateKit`): clone rows, clone a data asset, point references, add
strings, pack. The art side is not solved in-repo: there is no mesh/texture
importer and no Unreal cook project.

**Monoco is the hard case because every one of his weapons is a skeletal mesh
with a 47-bone secondary-motion rig and a per-mesh post-process AnimBP.** The
movement is not baked animation; it is `AnimDynamics` simulation of chain,
rope and cloth bones. A static-mesh swap cannot produce that look.

---

## 1. What the game actually does at runtime

The appearance chain is:

```
DT_jRPG_Items row                     item identity, owner, icon, Pictos_Data = DA id
  -> DA_WeaponPictos_<Char>_<Id>      one field: WeaponSkin (soft CLASS, not object)
    -> BP_WeaponSkin_<Char>_<Id>      an Actor, not a component
      -> WeaponMesh_R_SK              SkeletalMeshComponent attached to character Mesh socket "weapon_r"
      -> WeaponMesh_L_SK              same for "weapon_l"
      -> Weapon_R_SM_Blade / Handle   static components, children of WeaponMesh_R_SK
      -> OverrideMaterials / mesh material slots -> MI_* -> M_WeaponsTestPacked
      -> mesh PostProcessAnimBlueprint (skeletal weapons only)
```

`BP_jRPG_Character_Battle_Base.SpawnWeaponAndSetSkin`:

1. Gets the equipped weapon item instance.
2. Casts its static data to `BP_DataAsset_Weapon_C`.
3. Checks `WeaponSkin` with `IsValidSoftClassReference`, loads it with
   `LoadClassAsset_Blocking`, casts it to `BP_WeaponSkin_C`.
4. Stores it in `WeaponClass`, spawns the actor, registers it in `Weapons`.
5. Calls `Attach Weapons to Hands`.

`Attach Weapons to Hands` attaches **`Weapons.WeaponMesh_R_SK`** to the
character `Mesh` at `Weapon_R_SocketName` (default `weapon_r`), and
`WeaponMesh_L_SK` at `weapon_l`. **The actor root is not attached.** Any new
visual part must be parented under one of those two skeletal components (or be
one of their static children) to follow the hand.

`GetAllWeaponRParts` returns `[Weapon_R_SM_Blade, Weapon_R_SM_Handle,
WeaponMesh_R_SK]`; `SetWeaponMaterialParameter` calls
`SetVectorParameterValueOnMaterials` / `SetScalarParameterValueOnMaterials` on
those components for `Color`, `EmissiveColor`, `FresnelColor`, `Glow` and
`FresnelPower`. A replacement material must expose those parameters or the
vanilla tint/glow/summon feedback is lost.

Fallback: if the equipped weapon has no valid DA/skin, the character spawns
`BaseWeaponSkinIfNoWeaponEquipped`. Monoco's battle BP references
`/Game/Characters/Weapons/BP_WeaponSkin_Monoco_Base` (the likely fallback),
whose mesh is the base staff `SK_Monoco_Weapon_Original`. A data-only Monoco
weapon should point its DA at a real skin rather than rely on this fallback.

Two item-row fields are **not** weapon-retexture hooks:

- `Weapon_SkeletalMesh` — present but unused by the spawn path.
- `Pictos_SkinTexture` — read from the equipped item and applied as `nTex4`
  on the **character mesh** dynamic material, not on the weapon.

---

## 2. Every new weapon needs three table rows, not one

The current `custom-weapons.md` was missing a required table. A weapon id is
keyed in three parallel tables:

| Table | Rows today | Role |
| --- | ---: | --- |
| `DT_WeaponDefinitions` | 135 | stats, multipliers, attribute scaling, elements, `Level1Lumina`…`Level5Lumina` |
| `DT_jRPG_Items` (parent, not Composite) | 135 weapon rows / 483 total | identity, owner (`Item_Subtype`), display name/description, `Pictos_Data` → DA, character icon |
| `DT_WeaponIcons` | 135 | weapon-panel icon, `IconTransform`, background |

`WBP_WeaponIcon.LoadWeaponIcon` does `GetDataTableRowFromName("DT_WeaponIcons",
<item id>)`. A new weapon with no icon row has no weapon icon even if the item
and definition rows exist. Clone a neighbour (e.g. `Grandaro`) and point
`WeaponIcon` at an existing texture if no new icon art is available.

Minimum data clone for a new weapon:

1. `DT_jRPG_Items` parent: clone a same-owner row. Set
   `Item_HardcodedName` = new id, `Item_DisplayName` / `ItemDescription` to
   new `ST_Items` keys, `Item_Subtype` to the owner enum, `Item_Icon` to the
   owner HUD icon, `Pictos_Data` to the new DA id. Leave `Weapon_SkeletalMesh`
   and `Pictos_SkinTexture` empty.
2. `DT_WeaponDefinitions`: clone the same donor, set `DefinitionID`, keep or
   retune `BaseStatsMultipliers` / `AttributeScaling` / `BaseDamageType` /
   `FreeAimDamageType`, assign passives in `Level1Lumina`…`Level5Lumina`.
3. `DT_WeaponIcons`: clone the same donor; set the icon/transform/background.
4. Clone `DA_WeaponPictos_<Char>_<Donor>` to the new id and set
   `WeaponSkin` to the skin BP class (existing or new).
5. Optional look: clone `BP_WeaponSkin_<Char>_<Donor>` to the new id, retarget
   `FolderName`, set mesh/material/colour properties.
6. Add `ST_Items` keys and translations; add to `item_tiers.json`/Tier Editor
   or a chest/shop if it should be obtainable.

`DataTableEditor.CloneRow` (line 844) already clones rows, and `CloneRow` does
**not** rewrite `DefinitionID` or `Item_HardcodedName` — the creator must set
those explicitly. Extra rows written only to `DT_jRPG_Items_Composite` are
wiped on load; write the parent.

---

## 3. Retextures and material changes

There are three levels, cheapest first.

### 3.1 Tint / glow / trails only — no new assets

`BP_WeaponSkin` already exposes per-skin visual properties:

- `Color`, `Emissive Color` (linear colours)
- `Glow`, `Fresnel Power` (doubles)
- `Trail Color`, `Trail Emissive Color`, `Trail Glow`, trail widths
- `WeaponLColorLinkedToSkin` / `WeaponRColorLinkedToSkin`

`SetWeaponMaterialParameter` pushes the first group to every weapon material.
The Monoco skins show this is a real variation axis: `Glow` is 0 on Baguette,
Brumaro, Reacharo 1, Sidaro and both Sirenaro skins, and 20 on the rest; all
use `Fresnel Power 14`; each has its own trail colours. A new skin that clones
`BP_WeaponSkin_Monoco_Grandaro` and changes `Color` / `Emissive Color` /
`Glow` is a genuine retexture with no mesh or texture work.

This is the lowest-risk path and should be the first retexture feature.

### 3.2 Material-instance override — no cooking

Vanilla weapon materials are `MaterialInstanceConstant`s under the shared
master `M_WeaponsTestPacked`:

- `MI_Monoco_Weapon_A` exposes `AR`, `CAoO`, `NME` texture parameters,
  `EmissiveColor` and scalars such as `Glow`, `GlobalOpacityRadius`,
  `CurvatureMultiplier`.
- `MI_WeaponSkin_Duollison` additionally exposes `2ndColor`.

A retexture can clone the MI, repoint `AR`/`CAoO`/`NME` to **another vanilla
texture**, and/or change the vector/scalar values, then set the skin BP's
component `OverrideMaterials` to that MI. Vanilla already does exactly this:
`BP_WeaponSkin_Lune_Sirenim_1` overrides to
`MI_Lune_Weapon_Glissando_2`; `BP_WeaponSkin_Sciel_Base` overrides two slots
to `M_Cards_NoState`; `BP_WeaponSkin_Verso_Base` overrides to
`MI_NoahSwordBase`.

The editing pattern is proven by `MaelleHairKit.Retint` (line 115): walk
`VectorParameterValues` / `ScalarParameterValues`, match by parameter name,
write the value, `asset.Write(path)`. Texture parameter values use the same
structure plus an object property; `StainUiKit` already adds texture imports.
Nothing here needs Unreal.

Notes and limits:

- **Do not edit the shared `MI_Monoco_Weapon_A` in place** unless the change
  should hit every weapon using it. Clone it and override per skin.
- A mesh can have several slots. The `OverrideMaterials` array length must
  match the slots you want to replace; leave `null` entries to inherit.
- The skin BP's `OverrideMaterials` is on the component template
  (`WeaponMesh_R_SK` for skeletal, `Weapon_R_SM_Blade`/`Handle` for static).
- Extra components are not automatically included in the colour/glow loop.
  `GetAllWeaponRParts` only knows the main SK component and the two static
  blade/handle components. The extra `Hair_Ballet_2_skl` component on
  `BP_WeaponSkin_Monoco_Sirenaro_1` is outside that list.

### 3.3 Brand-new texture art — needs a cook

This is the part the repo cannot do today:

- `CUE4Parse` can read `Texture2D`; `TextureExportKit` is a read/PNG exporter
  aimed at UI textures. It has no writer, and a spot check of
  `T_MonocoDefaultStaff_AR` produced no `texture-info` rows and threw
  `IndexOutOfRangeException` in `texture-export`. Treat weapon texture export
  as unproven, not as a supported pipeline.
- The weapon master material uses packed channels: `AR` (albedo + roughness),
  `CAoO` (cavity/AO), `NME` (normal). A flat PNG is not enough; the new art
  must be packed and compressed the same way.
- A new `Texture2D` + `MaterialInstanceConstant` must be cooked in UE 5.4 and
  then packed. Reusing an existing vanilla texture set (3.2) avoids all of
  this and is the recommended first retexture implementation.

`UpdatePermeate` spawns elemental Niagara FX attached to the mesh; it does not
swap the weapon material, so custom MIs and elemental FX coexist.

---

## 4. New models

### 4.1 Static-mesh weapons (Lune, Maelle, Sciel, Gustavo/Verso, most skins)

The component is a `StaticMeshComponent`; the skin BP already has
`Weapon_L_SM_Blade`, `Weapon_R_SM_Blade`, `Weapon_L_SM_Handle`,
`Weapon_R_SM_Handle`. A new model only needs:

1. Cook the `StaticMesh` + materials in UE 5.4.
2. Clone a same-character skin BP, retarget `FolderName`.
3. Set the component's `StaticMesh` (and `OverrideMaterials` if needed).
4. Clone the DA, point `WeaponSkin` at the new skin BP.
5. Add the three table rows, strings, icon.
6. Pack with `retoc to-zen --version UE5_4`.

No skeleton, no AnimBP. This is the easiest new-model path once a cook
station exists. The repo can already do steps 2 and 4 with the
`WeaponEffectsCreateKit.CloneBlueprint` pattern (package copy + name-map
replace + `FolderName` retarget), but that pattern is unproven on a
skin BP with a SimpleConstructionScript.

### 4.2 Skeletal weapons (special Lune / Maelle / Sciel / Noah skins, and all Monoco)

The component is `SkeletalMeshComponent`. A new model must be skinned, and
the mesh asset must carry a compatible `PostProcessAnimBlueprint` if the
weapon is supposed to move. This is not Monoco-only: Lune has 7 skeletal-only
specials, Sciel 7, Maelle 3, Noah/Gustave 4. Monoco is simply the only
character where **100%** of the weapon skins are skeletal.

The general rules:

- The mesh's `Skeleton` determines the bones; the component does not need a
  new skeleton reference.
- The mesh's `PostProcessAnimBlueprint` is the secondary-motion driver. It is
  a property of the **mesh asset**, not the skin BP.
- Reusing a vanilla ABP requires exact bone names. Different proportions may
  need retuned `BoxExtents`, angular limits and joint offsets.
- A rigid skeletal mesh skinned only to the root bone works and follows the
  hand, but has no secondary motion. That is the cheap fallback for Monoco.

### 4.3 Which character is easiest for a new model?

Ranked by skin-BP complexity, not by art difficulty. All of these still need
the same UE 5.4 cook + clone + pack steps.

| Rank | Character | Static skins | Why | Clone from |
| ---: | --- | ---: | --- | --- |
| 1 | **Maelle** | 23 / 27 | Conventional rapier: one static blade + optional static handle, one material slot each, no skeletal mesh or cards. Some skins use the blade only. Right hand (`weapon_r`). | `BP_WeaponSkin_Maelle_Chaliso` (blade only) or `..._Battlum` (blade + handle) |
| 2 | **Lune** | 19 / 27 | One static staff mesh, one material slot. Fewer parts than Maelle, but the static children hide an empty `SK_Lune_EmptyWeapon` with an `invisible` material override. Left hand (`weapon_l`). | `BP_WeaponSkin_Lune_Angerim`, `..._Benisim` or `..._Painerim` |
| 3 | **Gustave / Verso** | 27 / 30 | Still static for most skins, but 3–4 pieces (blade, handle, gun, dagger) across both hands; more alignment work. | A simple Noah-family skin; `Noah_Lanceram` shows the full part set |
| 4 | **Sciel** | 18 / 27 | One static scythe plus the always-present skeletal `Sciel_Cards`; more components and trails. | A static scythe skin; hide the cards if the new model does not need them |
| 5 | **Monoco** | 0 / 15 | All skeletal; 47-bone rig + per-mesh AnimDynamics ABP. | No easy static donor; see 4.4 |

**Recommendation:** start with **Maelle**. Her weapon is the closest to a
normal one-piece/two-piece static prop, and 23 of her 27 skins are static
donors. If the model is a single staff, **Lune** is equally simple and has
only one visible mesh, at the cost of the invisible empty-skeletal quirk.

Skel donors to avoid when cloning a static weapon:

- Maelle: `Maelle_Esquie`, `Maelle_Melarum`, `Maelle_Sekarum`.
- Lune: `Lune_Betelim`, `Lune_Candy`, `Lune_Deminerim`, `Lune_Esquie`,
  `Lune_Sirenim_1`, `Lune_Sirenim_2`, `Lune_Trebuchim`.
- Gustave/Verso: `Noah_Confuso`, `Noah_Demonam`, `Noah_Esquie`,
  `Noah_Sireso_1`.
- Sciel: `Sciel_Bourgelon`, `Sciel_Duollison`, `Sciel_Esquie`,
  `Sciel_Hevason`, `Sciel_Ramasson`, `Sciel_Rangeson`, `Sciel_Sirenon_1`.

### 4.4 Monoco deep dive — why the weapons move

**Counts (confirmed by asset inspection):**

- 15 Monoco weapon items, 15 DAs.
- 14 child skin BPs (Debug included) + `BP_WeaponSkin_Monoco_Base`.
- 15 weapon skeletal meshes (14 weapon-specific + `SK_Monoco_Weapon_Original`).
- All 15 meshes use the **same skeleton**,
  `/Game/Characters/Heros/Monoco/Weapon/SK_Monoco_Weapon_Skeleton`.
- That skeleton has **47 bones**: one root plus a union of every weapon's
  chain/rope/cloth bones.
- 9 post-process AnimBPs: one generic, one Original, and seven per-weapon
  variants.

**The motion is `AnimDynamics`, one node per bone.** Every node in every
Monoco ABP uses `bChain=False`, `SimulationSpace=Component`, gravity 1,
angular limits (typically -40…40), small box extents (~10–15), and
`LODThreshold=4`. The mesh CDO we inspected references no physics asset and
no baked animation sequence; the motion is the AnimDynamics graph. The main
body is skinned to the root/grip; the chain, rope and cloth bones are
simulated.

**Confirmed ABP → bone map:**

| ABP | Bound bones |
| --- | --- |
| `ABP_PostProcess_MonocoWeapons` (generic) | `Chain_01..06`, `Rope_Chapelim_01`, `Rope_Chromaro_01..02`, `Rope_Original_01..02` |
| `..._Baguette` | `Baguette_01..05` |
| `..._Brumaro` | `Chain_01..04`, `Chain_07`, `Rope_Original_01..03` |
| `..._Candy` | `Candy_01..04`, `Candy_RopeA_01`, `Candy_RopeB_01..02` |
| `..._Esquie` | `Esquie_01..04`, `Esquie_ClothA_01..04`, `Esquie_ClothB_01..04` |
| `..._Joyaro` | `Chain_01..06` |
| `..._Reacharo` | `Reacharo_01..03` |
| `..._Sirenaro1` | `Sirenaro_01..06` |
| `..._Original` | `Chain_01..05`, `Rope_Original_01..02` |

Meshes use subsets of the 47-bone skeleton and point at one of these ABPs
(e.g. Grandaro/Chapelim/Chromaro/Sidaro/Sirenaro-2 use the generic ABP;
Baguette/Brumaro/Candy/Esquie/Joyaro/Reacharo/Sirenaro-1/Original use their
specific ABP). `BP_WeaponSkin_Monoco_Sirenaro_1` is a multi-mesh skin: the
main mesh is `SK_Monoco_Weapon_Sirenaro_1_01`, and a second
`SkeletalMeshComponent` (`Hair_Ballet_2_skl`) is parented to
`WeaponMesh_R_SK` and attached to bone `Monoco_Weapon_Sirenaro_06`.

**What this means for a new Monoco weapon:**

- You cannot assign a `StaticMesh` to `WeaponMesh_R_SK`. You must either use a
  skeletal mesh or use one of the inherited static components (see below).
- **Recommended: reuse the vanilla skeleton and an existing ABP.** Model the
  new weapon around one of the existing bone sets (`Chain_01..06` is the most
  reusable), skin to those exact bones, import the vanilla
  `SK_Monoco_Weapon_Skeleton` into the UE project so the cooked mesh references
  the game path, and set the mesh's `PostProcessAnimBlueprint` to the
  matching vanilla ABP. No new AnimBP is needed if the bone names and
  proportions match.
- **New chain/rope layout: new skeleton + new ABP.** You need a new skeleton
  (or a cloned skeleton with added bones) and a post-process AnimBP with one
  `AnimDynamics` node per simulated bone, with appropriate bounds/limits.
  This is real animation-graph authoring, not a data edit. UAssetAPI should be
  able to retarget names/constants on a cloned ABP, but authoring a new graph
  from scratch is not a good fit for UAssetAPI.
- **Rigid fallback:** skin the mesh to the root bone only and omit the
  post-process ABP. It will render and follow the hand, but it will not sway.
- **Multi-part fallback:** clone `BP_WeaponSkin_Monoco_Sirenaro_1` and repoint
  both meshes; that gives one extra component already parented to
  `WeaponMesh_R_SK` and attached to a weapon bone. Adding new components from
  scratch needs a cooked BP or SCS surgery.
- **Transform:** `BP_WeaponSkin_Monoco_Base` sets `WeaponMesh_R_SK`
  `RelativeRotation=(pitch 90, yaw 0, roll 90)`. Keep it for a
  vanilla-skeleton mesh; adjust for a new root orientation.
- **Scale/proportions:** the ABP's box extents and limits are tuned per
  weapon. A new mesh at a different scale can jitter or clip; retune the
  cloned ABP constants or match the vanilla scale.
- **Materials:** Monoco meshes use the shared `MI_Monoco_Weapon_A` plus a few
  specific MIs; the skin BP can override slots. The skin's
  `Color`/`Emissive`/`Glow`/`Fresnel` values are applied to the main mesh,
  static blade and handle. Keep new MIs under `M_WeaponsTestPacked` and make
  sure the parameters exist.
- **Trails:** Monoco skins have no `Trail_R` components (unlike
  `BP_WeaponSkin_Maelle_Base`). A new Monoco weapon that wants trail ribbons
  needs those components added, which is another reason to clone a skin that
  already has the desired FX or to cook a full skin BP.

**Static components on a Monoco skin:** the parent `BP_WeaponSkin` has
`Weapon_R_SM_Blade`/`Handle` components, but the Monoco base skin does not
override them. To use a static model you would either add an
`InheritableComponentHandler` override (UAssetAPI surgery; not implemented),
clone the root `BP_WeaponSkin` and set its static components + Monoco
rotation, or — simplest — skin a rigid mesh to the Monoco skeleton root. The
rigid skeletal path avoids the component-override work and keeps the correct
attach transform, so it is the recommended no-motion fallback.

---

## 4.5 Do you need Unreal Engine 5.4?

**Yes for genuinely new cooked assets; no for data, recolours and material
swaps.** The exact split:

| Work | UE 5.4 needed? | Why |
| --- | --- | --- |
| New weapon reusing an existing skin/mesh | **No** | Rows + DA + existing skin |
| Recolour / glow / trail retune | **No** | Skin BP properties |
| MI parameter change or texture swap using vanilla textures | **No** | UAssetAPI edits the MI |
| New `Texture2D` | **Yes** | UAssetAPI cannot author a cooked texture (replacing an existing texture's bulk data is not supported here) |
| New `StaticMesh` | **Yes** | UAssetAPI cannot author mesh/vertex data |
| New `SkeletalMesh` | **Yes** | Skinning, skeleton, bone data |
| New `AnimBlueprint` / new `AnimDynamics` graph | **Yes** | Graph authoring |
| Clone/retarget an existing mesh and ABP | **No**, usually | UAssetAPI can repoint references if bone names/paths match |

Version must be **UE 5.4.x**, matching the game (the repo reads/writes with
`VER_UE5_4`). Do not use 5.3 or 5.5+; cooked asset serialization and shader
data can differ.

Platform caveat: the installed game is a **Windows** build
(`pakchunk*-Windows.utoc`). The proven cook target is UE 5.4 on Windows. A
Linux UE 5.4 install may be able to cook content-only assets, but Windows
cooking from Linux is not a proven path here and material/shader data is
platform-sensitive. Use a Windows machine or VM for the cook; it does not
need a powerful GPU for asset cooking.

You do not have to install UE on this Linux box. The alternatives are:

1. Reuse/retarget vanilla meshes and retexture them (no cook).
2. Use a Windows machine/VM with UE 5.4 to cook only the new assets.
3. Borrow/commission already-cooked assets (with permission) and repoint
   them with UAssetAPI.

Even with UE, the cooked assets still need to be packed with
`retoc to-zen --version UE5_4` and launch-tested. UE is necessary for new art,
but not sufficient on its own.

---

## 5. What is missing in the repo today

| Capability | Status |
| --- | --- |
| Clone `DT_jRPG_Items` / `DT_WeaponDefinitions` rows | `DataTableEditor.CloneRow` exists; no weapon creator uses it yet |
| Clone `DT_WeaponIcons` row | Same; table is not copied by any current kit |
| Clone a DA and set `WeaponSkin` | `CloneBlueprint` pattern exists; no weapon-specific helper |
| Clone a skin BP and retarget `FolderName` | `WeaponEffectsCreateKit.CloneBlueprint` does package copy + name/folder replace; unproven on SCS skin BPs |
| Edit colour/glow on a skin BP | UAssetAPI can edit `LinearColorPropertyData` / `DoublePropertyData`; no helper yet |
| Clone/edit a material instance | `MaelleHairKit.Retint` proves the MI editing pattern; no weapon/material UI |
| Repoint MI texture params | Same structure; no helper yet |
| Import a new Texture2D/StaticMesh/SkeletalMesh | **No** — UAssetAPI cannot author these from FBX/PNG |
| Import a new AnimBlueprint | **No** — cook in UE |
| Cook project / Unreal install | **No** Unreal or Blender in this environment |
| Texture export | Read-only; UI-focused; weapon texture spot check failed |
| Localization for new item keys | `LocalizationKit` / `loc-catalog` / `loc-apply` already exist |
| Save-editor grant of a new weapon | `SaveGameEditor` / `SaveGameEdits` already work by item id |
| Pack cooked assets | `retoc to-zen` / `to-legacy` / `pack-raw` exist; cooked BP re-index risk needs a test |

### Proposed modules

1. **`WeaponsCreateKit`** — clone item/definition/icon rows, clone DA, set
   `WeaponSkin`, write strings. Reuse `PictosCreateKit.CopyCreateTables` for
   table staging and `DataTableEditor.CloneRow`.
2. **`WeaponSkinKit`** — clone a skin BP, retarget `FolderName`, set
   `SkeletalMesh`/`StaticMesh`/`SkinnedAsset`, set `OverrideMaterials`,
   `Color`/`Emissive`/`Glow`/`Fresnel`/trail values, and optionally point the
   mesh at a cooked ABP.
3. **`WeaponMaterialKit`** — clone an MI, edit
   `VectorParameterValues`/`ScalarParameterValues`/`TextureParameterValues`
   by parameter name, and assign it to the skin BP.
4. **Cooked asset drop** — a folder importer that copies `.uasset`/`.uexp`/
   `.ubulk`, validates `/Game/...` paths, and refuses duplicate `FolderName`s.
5. **UI/JSON spec** — a weapon spec file (id, owner, donor, stats, skin
   reuse/clone, colour/glow, material overrides, icon, tier) so the creator
   is data-driven like `weapon_effects.json`.
6. **Smoke tests** — `weapon-create-smoke` (rows, DA, skin, icon, strings),
   `weapon-material-smoke` (MI params), `weapon-skin-smoke` (component refs,
   FolderName), and an in-game checklist.

---

## 6. Recommended order

1. **Validate the clone/pack path (1–2 days).** Clone
   `BP_WeaponSkin_Monoco_Grandaro`, clone its DA, clone the three rows, point
   the new item at the cloned skin. Pack. Grant it with the save editor and
   equip it. This proves skin-BP + DA cloning, `FolderName` retargeting, row
   cloning, icon lookup and locres before any art work.
2. **Data-only creator (low).** No new art; reuse an existing skin. This is
   the v1 that `custom-weapons.md` already describes, plus `DT_WeaponIcons`
   and localization.
3. **Recolour/glow creator (low–medium).** Clone the skin BP, edit
   `Color`/`Emissive`/`Glow`/trail values. No cook. This is the best
   cost/benefit retexture feature.
4. **Material override creator (medium).** Clone an MI, repoint
   `AR`/`CAoO`/`NME` to vanilla textures and/or change vectors/scalars;
   assign via `OverrideMaterials`. No cook.
5. **Cooked-asset import (medium).** Static meshes, textures, materials,
   skeletal meshes. Requires UE 5.4; then clone the skin BP and repoint.
6. **Monoco moving-weapon pipeline (high).** Start with a rigid root-skinned
   mesh (no ABP) to prove attachment/scale/materials. Then a mesh skinned to
   `Chain_01..06` reusing the generic ABP. Only then consider a new
   skeleton/ABP for an original chain layout.

---

## 7. Risks / unknowns

- **Skin-BP cloning with SCS/InheritableComponentHandler** is not proven.
  `CloneBlueprint` is a package copy + name/folder replace; it may need extra
  fixups for `ClassGeneratedBy`, component templates and inherited records.
  Test this first.
- **`to-zen` on cooked BPs** — `Retoc.PackToZen` already carries a warning
  that re-indexed third-party blueprints can crash at launch. A freshly cooked
  BP should be fine, but pack and launch-test one early. `pack-raw` is the
  fallback for assets that must keep their original zen header.
- **`DT_WeaponIcons`** — easy to forget; a missing row means no icon.
- **Locres** — new `ST_Items` keys must be baked into the selected culture's
  `Game.locres`; otherwise the name/description is blank in game.
- **Menu preview / cinematics** — `BP_Monoco_Battle` has a
  `ChildActor_PreviewWeapon` and Monoco has a separate
  `Cinematics/Simon/SimonOutro/Animation/BP_WeaponSkin_Monoco_Base`. New
  weapons may not show in the menu preview or that cinematic. Test both.
- **Material parameter contract** — new MIs must expose `Color`,
  `EmissiveColor`, `FresnelColor`, `Glow`, `FresnelPower`, or the game's tint,
  glow and summon feedback silently disappear.
- **Extra components** — `GetAllWeaponRParts` does not include them, so a
  second mesh may not receive the glow/colour updates. `Sirenaro_1`'s extra
  mask is the current example.
- **Texture packing** — `AR`/`CAoO`/`NME` are packed channels, not simple
  albedo/normal maps. Reusing vanilla textures is much safer than authoring
  new ones.
- **Animation fidelity** — a new Monoco mesh with different bone proportions
  can jitter, explode or clip with the vanilla AnimDynamics constants.
  Budget tuning time.
- **Performance** — each skeletal weapon adds bones + AnimDynamics nodes;
  fine for a few weapons, but test with the full party.
- **No Unreal/Blender here** — new art cannot be produced in this
  environment. The repo can stage and pack cooked assets, but not cook them.

---

## 8. In-game verification checklist

- [ ] `DT_WeaponDefinitions`, `DT_jRPG_Items` (parent), `DT_WeaponIcons` all
      contain the new id; `DefinitionID` and `Item_HardcodedName` match the
      row name.
- [ ] `Pictos_Data` on the item row resolves to the new DA; the DA
      `WeaponSkin` resolves to the new/existing skin class.
- [ ] `retoc list --path` shows unique `/Game/...` paths for the DA, skin BP,
      meshes, materials and texture assets.
- [ ] Skin BP `FolderName` is unique; no two assets collapse.
- [ ] Item name/description display in game (locres keys present).
- [ ] Weapon icon appears in the weapon panel (icon row present).
- [ ] Save editor can grant and equip the weapon; stats/passives/elements
      apply; no crash.
- [ ] Model attaches at `weapon_r`; orientation/scale correct; no hand
      clipping.
- [ ] Monoco: chain/rope/cloth bones move; no jitter/explosion; LOD switch
      does not pop; extra components follow.
- [ ] Weapon summon/dismiss, trail, elemental permeate FX work.
- [ ] Menu preview and the Simon outro cinematic show the expected weapon.
- [ ] Pack verifies (`retoc verify`), `fx-smoke`/`loot-audit` green; game
      fully quit so IoStore reloads `~mods`.

---

## 9. Evidence / assets inspected

Game install:
`/home/rapunzel/Games/PC/Expedition 33/Clair Obscur. Expedition 33 (2025)/Expedition 33/Sandfall/Content/Paks`

Monoco appearance assets:

- `/Game/Characters/Weapons/BP_WeaponSkin` (parent Actor; static + skeletal
  components, timelines, FX)
- `/Game/Characters/Weapons/BP_WeaponSkin_Monoco_Base` (SK mesh
  `SK_Monoco_Weapon_Original`, `RelativeRotation=(90,0,90)`)
- `/Game/Characters/Weapons/Monoco/BP_WeaponSkin_Monoco_*` (14 child skins)
- `/Game/Characters/Heros/Monoco/Weapon/SK_Monoco_Weapon_*` (15 meshes)
- `/Game/Characters/Heros/Monoco/Weapon/SK_Monoco_Weapon_Skeleton`
  (47 bones)
- `/Game/Characters/Heros/Monoco/Weapon/ABP_PostProcess_MonocoWeapon*`
  (9 AnimBPs, AnimDynamics)
- `/Game/Characters/Heros/Monoco/Weapon/MI_Monoco_Weapon_A` (shared MI with
  `AR`/`CAoO`/`NME` texture params and `EmissiveColor`)
- `/Game/Gameplay/Pictos/Gear/Weapons/Monoco/DA_WeaponPictos_Monoco_*`
  (15 DAs; `WeaponSkin` soft class)
- `/Game/Gameplay/Pictos/Gear/Weapons/DT_WeaponDefinitions`
- `/Game/jRPGTemplate/Datatables/DT_jRPG_Items` (+ Composite)
- `/Game/UI/Resources/DataTables/WeaponIcons/DT_WeaponIcons`
- `/Game/jRPGTemplate/Blueprints/Basics/BP_jRPG_Character_Battle_Base`
- `/Game/Characters/Heros/BP_Monoco_Battle`
- `/Game/Cinematics/Simon/SimonOutro/Animation/BP_WeaponSkin_Monoco_Base`

Key functions decoded:

- `SpawnWeaponAndSetSkin`, `Attach Weapons to Hands`, `GetWeaponActor`
  (`BP_jRPG_Character_Battle_Base`)
- `SetWeaponMaterialParameter`, `UpdatePermeate`,
  `GetAllWeaponRParts`, `GetAllWeaponLParts` (`BP_WeaponSkin`)
- `LoadWeaponIcon` (`WBP_WeaponIcon`)

Repo code that already does adjacent work:

- `src/E33ModEditor.Core/DataTableEditor.cs` — `CloneRow`, table editing
- `src/E33ModEditor.Core/PictosCreateKit.cs` — row/table creation pattern
- `src/E33ModEditor.Core/WeaponEffectsCreateKit.cs` — BP clone +
  `FolderName` retarget
- `src/E33ModEditor.Core/MaelleHairKit.cs` — MI parameter editing
- `src/E33ModEditor.Core/TextureExportKit.cs` — read-only texture export
- `src/E33ModEditor.Core/Retoc.cs` — legacy/zen packing
- `src/E33ModEditor.Core/SaveGame/*` — grant/equip new item ids
- `docs/custom-weapons.md`, `docs/custom-weapon-effects.md`,
  `docs/localization.md`

No Unreal Engine or Blender binary was found in the environment; new art
currently requires external tooling.
