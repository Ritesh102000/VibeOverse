# CodeFactory Asset Audit

Date: 2026-07-19

## Decision

The project has enough 3D art to build the first polished CodeFactory vertical
slice. Stop downloading broad environment packs. Quality work should now move to
curation, project-owned URP materials, normalized prefab wrappers, animation,
lighting, signage, and interaction feedback.

Raw downloads remain under `IncomingAssets/` and are ignored by Git. Only
selected, normalized assets should enter `UnityProject/Assets/ThirdParty`.

## Available Sources

| Source | Local state | Intended use |
| --- | --- | --- |
| Sci-Fi Construction Kit / `SciFi Warehouse Kit` | Imported into Unity; 98 prefabs, 83 FBX files, 32 materials, 84 textures, 10 WAV files | Structural shell, corridors, catwalks, ducts, crates, shelves, ambience |
| Molten Maps SciFi Asset Pack | Staged; CC0; 136 models in FBX, GLB, and OBJ variants | Primary stylized machines, screens, generators, walls, floors, doors, rails |
| Quaternius Modular SciFi MegaKit Standard | Staged ZIP; valid; CC0; 190 models | Platforms, walls, columns, decals, props and modular structure variants |
| Quaternius Ultimate Modular Sci-Fi | Staged ZIP; valid; CC0 | Secondary details, doors, floor tiles, pipes and crates |
| BlenderKit curated set | Staged; 18 verified files with source metadata and checksums | Pipes, cables, ducts, conveyor, panels, generator, fan and ventilation |
| Sketchfab standalone GLBs | Staged; three valid CC Attribution GLB files | Two terminal variants and one modular hero building |
| Warp gate | Staged as Unity package, FBX and OBJ | Portal-ring or cross-unit travel gate candidate |
| Sci-Fi 09 Free | Staged as FBX/OBJ/Blend with PBR textures | Optional hero machine/building candidate after source terms are recorded |

## Renderer Coverage

| CodeFactory form | Selected source |
| --- | --- |
| `city_plate` / `district_platform` | Quaternius platforms plus Molten floors and project-owned trim |
| `gate_arch` / `horizon_gate` | Quaternius frame/column assemblies plus Molten lights |
| `wall_door` | Molten Maps door wall plus a Quaternius frame |
| `portal_ring` | Quaternius curved supports plus BlenderKit cables |
| `tank` | Molten Maps cryo/generator forms |
| `scaffold` | Quaternius platforms, columns, catwalks and rails |
| `supply_depot` | Molten Maps corridor plus Quaternius props and BlenderKit ducts |
| `terminal` | Molten Maps command console and monitor |
| ports | BlenderKit control panels plus project-owned screens |
| edges | BlenderKit 50 mm pipes, ducts and electric cables |
| animated machinery | Unity-authored motion; BlenderKit fan and conveyor deferred |

## Import Rules

- Import only one format per model family. Prefer FBX for authored Unity
  prefabs and GLB where glTFast preserves embedded materials correctly.
- For Molten Maps, use FBX plus the atlas. Do not import its duplicate GLB and
  OBJ trees.
- For Quaternius ZIPs, curate FBX files only. Do not unpack every source format
  into Unity.
- The SciFi Warehouse materials use the Built-in Standard shader. Do not edit
  vendor materials in place; create project-owned URP material and prefab
  wrappers.
- Three curated BlenderKit files are `.blend` files. Blender is not installed,
  so the conveyor, display generator, and ventilation model require conversion
  or substitution before Unity import.
- Preserve source and attribution records for the three Sketchfab GLBs. Do not
  integrate Warp Gate or Sci-Fi 09 into a distributable build until their exact
  source/license records are added.

## Remaining Non-Model Gaps

These do not block the first 3D slice:

- no dedicated keyboard/controller prompt icon pack
- no dedicated UI click, confirm, warning, and error sound set
- no bundled UI font for cross-platform builds
- no project-owned portal/hologram VFX yet; build these with URP materials and
  Unity particle systems

The imported SciFi Warehouse kit already supplies factory ambience, fan,
engine, pressure-release, siren, and footstep clips.

## Attribution Records

- `low-poly_sci-fi_terminal.glb`: "Low-Poly Sci-Fi Terminal" by Steven Miles,
  CC Attribution. Source:
  <https://sketchfab.com/3d-models/low-poly-sci-fi-terminal-be532da6cb7a4f36948056b828bb2488>
- `sci-fi_terminal.glb`: "Sci-fi Terminal" by jellystuff, CC Attribution.
  Source:
  <https://sketchfab.com/3d-models/sci-fi-terminal-04af7eacb07541fe848bc8a258577858>
- `modular_lowpoly_sci-fi_building.glb`: "Modular Lowpoly Sci-Fi Building"
  by pixelgrapher, CC Attribution. Source:
  <https://sketchfab.com/3d-models/modular-lowpoly-sci-fi-building-814cf55baaeb4931b83a74ebdef9e4a2>

The filenames prefixed `uploads-files-2518842` and `uploads-files-5950319`
do not contain reliable source metadata or local license files. Keep them in
staging until their original listing URLs and license terms are recovered.
