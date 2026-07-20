# Multiple Building Props

- Creator: VertaScan (https://sketchfab.com/VertaScan)
- Product: Multiple Building Props
- Source page: https://sketchfab.com/3d-models/multiple-building-props-51ee8fb5c1e8442a9d113858a3a49bde
- License: CC-BY-4.0 (http://creativecommons.org/licenses/by/4.0/)
- Local source: user-provided Sketchfab GLB download
- Source file SHA-256: `f3129c1dc4820a284cf227afcfa1bf9f14782f6ff6ffbf3471554f759ca1ac76`
- Intake date: 2026-07-17

## Retained Content

- One GLB containing 108 untextured, glass-architecture building meshes
  (about 5.4M vertices total) with six shared materials (glaze, mullion,
  moss, slab, water, mesh_1). The source data is Z-up; the file's root node
  matrix converts it to Y-up on import, so no manual rotation is required.

Only the dome-shaped building (glTF nodes `Object_3`, `Object_28`,
`Object_95`–`Object_99`, `Object_103`; about 404k vertices, 10.7 m tall,
28.4 m ground pad) is currently used, as the vacant-plot project building.
The generated scene extracts those nodes at build time; the remaining
buildings stay unreferenced sub-assets and are reserved for the future
workspace/vibecoding feature where linked projects construct buildings.

Performance note: this is dense geometry for the stylized city's budget.
Acceptable as a single landmark during prototyping; needs decimation or
replacement before buildings are spawned per linked project.

## Attribution Requirement

CC-BY-4.0 requires credit. Keep this attribution with the project and
surface it in the game's credits screen:

> "Multiple Building Props" by VertaScan
> (https://sketchfab.com/VertaScan), licensed under CC-BY-4.0.

Do not redistribute the raw model as a standalone asset pack.
