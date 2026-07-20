# CodeFactory Prefab Catalog

## Ownership

The catalog separates repository meaning from presentation. Project contracts
continue to emit semantic `form` values; the catalog maps those forms to
replaceable Unity prefabs.

- Molten Maps is the primary visual family for machines, consoles, doors,
  corridors, floors, lights and screens.
- Quaternius provides structural platforms, frames, columns, rails and crates.
- BlenderKit provides infrastructure: pipes, ducts, cables and control
  panels.
- `Assets/_Project` owns all wrapper prefabs, URP materials, scales, colliders,
  accent surfaces and label heights.

Vendor files are never edited in place. Raw downloads stay in ignored
`IncomingAssets/`; only the selected source files required by the catalog live
under `Assets/ThirdParty`.

BlenderKit downloads use Draco geometry and, in most cases, required WebP
textures. The selected Unity copies are decoded and stripped of vendor material
payloads because wrappers always assign the project-owned infrastructure
material. `scripts/strip-gltf-materials.cjs` documents the stripping step.

## Build

1. Let Unity finish importing the curated FBX and GLB source files.
2. Run `OBLITERATUS AI > Code Factory > Build Curated Prefab Catalog`.
3. Run `OBLITERATUS AI > Code Factory > Validate Curated Prefab Catalog`.
4. Rebuild the slice with `OBLITERATUS AI > Code Factory > Build Vertical Slice Scene`.

Generated project assets:

- `Assets/_Project/Settings/CodeFactory/CodeFactoryPrefabCatalog.asset`
- `Assets/_Project/Prefabs/CodeFactory/Buildings/Curated/`
- `Assets/_Project/Art/CodeFactory/Materials/Catalog/`

## Runtime Contract

`CodeFactoryWorldBuilder` asks `CodeFactoryPrefabCatalog` for a prefab by form.
Ports use a dedicated control-panel prefab. A missing catalog, missing form, or
missing prefab falls back to the existing primitive renderer, so contract and
layout work remain testable while art is being imported.

Each wrapper has `CodeFactoryPrefabVisual`. It identifies the renderer that may
receive role, classification, diff, and agent-activity color. Material changes
use `MaterialPropertyBlock`, preventing one entity from changing shared vendor
or project materials used by another.

## Current Mapping

| Wrapper | Forms |
| --- | --- |
| city plate | `city_plate` |
| district platform | `district_platform` |
| framed gates | `gate_arch`, `horizon_gate` |
| door wall | `wall_door` |
| infrastructure gate | `portal_ring` |
| generator machine | `substation`, `utility_conduit` |
| cryo tank | `tank` |
| gantry scaffold | `gantry`, `scaffold` |
| corridor depot | `glass_hall`, `workshop`, `filing_block`, `shed`, `supply_depot` |
| command terminal | `guard_post`, `work_cell`, `terminal` |
| generic structure | `generic_structure` |
| control-panel port | every emitted child port |

Aliasing forms to the same first-pass wrapper is deliberate. New visual variants
can be assigned later without changing parsing, policy, layout, interactions,
or saved identity.
