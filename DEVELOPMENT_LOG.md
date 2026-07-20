# Development Log

This is the running implementation record for OBLITERATUS AI V2. Update it whenever code, scenes, packages, project settings, assets, or milestone status changes.

## Status Labels

- **Planned**: agreed work that has not been implemented.
- **Written**: files exist, but Unity has not verified them.
- **Editor verified**: Unity imported and compiled the work without relevant errors.
- **Play tested**: behavior was exercised in Play Mode.
- **Build tested**: behavior was exercised in a standalone player build.

## 2026-07-13 - Fixed Runtime Resource Cap Removed

Status: **Documented**

- Removed the former numeric RAM acceptance gate from the guardrail, scope,
  build plan, performance guidance, technical decisions, and asset notes.
- Visual quality, gameplay readability, development speed, and measured
  performance jointly drive texture, model, character, vehicle, foliage, and
  animation choices.
- Standalone profiling remains required for frame pacing, loading stalls,
  leaks, and measured regressions without imposing a speculative numeric gate.

## 2026-07-11 - Unity Project Baseline

Status: **Editor verified**

Completed:

- Created the Unity project under `OBLITERATUSAIV2/UnityProject`.
- Verified Unity `6000.0.79f1` on Apple Silicon.
- Verified Universal Render Pipeline package `17.0.4`.
- Verified the new Input System package `1.19.0` and active input handler.
- Created the canonical `_Project` folder scaffold.
- Confirmed the template `SampleScene` opens successfully.

Notes:

- Baseline performance must be measured in a standalone macOS build; Editor
  measurements are diagnostic only.

## 2026-07-11 - Milestone 1 Player Sandbox

Status: **Play tested**

Added runtime components:

- `PlayerMotor`: camera-relative walking, sprinting, turning, gravity, and jumping using `CharacterController`.
- `ThirdPersonCamera`: mouse orbit, follow smoothing, pitch limits, and cursor lock control.
- `IInteractable`: minimal gameplay interaction contract.
- `PlayerInteractor`: camera-center focus detection, interaction input, and contextual prompt.
- `PrototypeToggleInteractable`: test light that can be switched on and off without cloning its material.

Added editor tooling:

- `OBLITERATUS AI > Build Player Sandbox` creates the test environment.
- The generator saves `Assets/_Project/Scenes/Test/PlayerSandbox.unity`.
- The generator saves `Assets/_Project/Prefabs/Characters/PrototypePlayer.prefab`.
- The generator creates project-owned URP placeholder materials.
- The generated scene is added to Unity Build Settings.

Controls:

| Input | Action |
| --- | --- |
| `W`, `A`, `S`, `D` | Move |
| Mouse | Orbit camera |
| Left Shift | Sprint |
| Space | Jump |
| `E` | Use focused interaction |
| Escape | Release or recapture cursor |

Known limitations:

- City and interaction props still use placeholder primitives.
- Interaction UI uses prototype immediate-mode UI.
- Movement is local only and has no networking.
- No standalone performance claim has been made.

Verification checklist:

- [x] Unity imported all new scripts.
- [x] Unity compiled both runtime and editor assemblies without C# errors.
- [x] Ran the sandbox generator inside the active Unity Editor.
- [x] Confirmed the sandbox scene and player prefab were generated and imported.
- [x] Confirmed the sandbox scene was added to Unity Build Settings.
- [x] Entered Play Mode and verified the current controls and presentation with the user.
- [x] Confirmed the interaction light and player sandbox look acceptable for the prototype milestone.

Verification notes:

- The first generation attempt exposed an invalid `MaterialPropertyBlock` field initializer in `PrototypeToggleInteractable`.
- The property block is now allocated lazily from `ApplyState`, which Unity accepts during component creation.
- The generator explicitly saves project assets after updating Build Settings.
- A temporary editor auto-run hook was used to invoke the generator and then removed; future regeneration is manual through the documented menu command.

## 2026-07-11 - Old Project Character Migration

Status: **Play tested**

Selected asset:

- `human-casual.glb`, the 428 KB CesiumMan character already used by the old project.
- The model contains one skinned mesh, a 19-joint armature, and one animation clip.
- The old project's source and attribution record is preserved beside the imported model.

Implementation:

- Added Unity glTFast `6.19.0` to import GLB assets in Unity 6.
- Raw third-party content lives under `Assets/ThirdParty/Khronos/CesiumMan`.
- `PlayerSandboxBuilder` loads the model through `AssetDatabase` and places it inside the project-owned player prefab.
- The character is normalized to 1.8 m and aligned to the controller's feet.
- The capsule mesh is hidden when the character imports successfully; `CharacterController` remains responsible for collision and movement.
- The generator falls back to the visible capsule if the model cannot be loaded or has invalid bounds.
- A project-owned Animator Controller wraps the model's imported animation clip.
- `PlayerAnimationDriver` scales clip playback from the controller's horizontal movement speed and disables root motion.

Verification checklist:

- [x] Unity resolved glTFast `6.19.0` and its dependencies.
- [x] Unity imported `human-casual.glb` without relevant errors.
- [x] Regenerated the player sandbox and prefab.
- [x] Confirmed `CharacterVisual` exists under `PrototypePlayer`.
- [x] Confirmed the capsule renderer is disabled when the model is available.
- [x] Normalized the visual to a target height of 1.8 m and aligned its renderer bounds to the controller feet.
- [x] Confirmed imported clip `Clip_0` is assigned through `CesiumMan.controller`.
- [x] User confirmed the transferred character, movement, camera, and animation look acceptable for now.

## 2026-07-11 - Milestone 2 Vehicle Slice

Status: **Editor verified; Play Mode driving test pending**

Implementation scope:

- Actor-aware interactions so world objects know which player initiated an action.
- `VehicleDefinition` data asset separating vehicle tuning and visual prefab from gameplay code.
- `ArcadeVehicleController` with acceleration, reverse, speed limiting, steering, lateral grip, and braking.
- `VehicleSeat` for enter/exit, player control switching, renderer visibility, camera handoff, and safe exit checks.
- Contextual enter prompt and persistent in-vehicle exit prompt.
- Third-person camera sphere-cast collision for player and vehicle follow modes.
- Generated prototype sedan visual, wrapper prefab, and definition asset.

Vehicle controls:

| Input | Action |
| --- | --- |
| `E` | Enter or exit vehicle |
| `W`, `S` | Accelerate or reverse |
| `A`, `D` | Steer |
| Space | Brake |
| Mouse | Orbit vehicle camera |

Verification checklist:

- [x] Unity compiled all runtime and editor scripts without C# errors.
- [x] Regenerated the player sandbox in the active Unity Editor.
- [x] Confirmed `PrototypeSedan.asset`, `PrototypeSedanVisual.prefab`, and `PrototypeSedan.prefab` were generated and imported.
- [x] Confirmed the definition points to the visual prefab.
- [x] Confirmed the wrapper contains one rigidbody, box collider, arcade controller, and vehicle seat.
- [x] Confirmed the controller-definition and seat-controller references are serialized.
- [x] Confirmed the sandbox contains the vehicle wrapper prefab instance.
- [ ] Play-test driving, braking, camera collision, and safe exit behavior.

Interaction correction:

- The initial vehicle prompt required the camera-center ray to hit the car collider, which made proximity alone appear inactive.
- `PlayerInteractor` now prioritizes the aimed target and falls back to the nearest interactable within 3 m without per-frame managed allocations.
- The available seat prompt now reads `E  Sit in vehicle`.

## 2026-07-11 - Milestone 3 Legacy Visual Port

Status: **Editor and render verified; Play Mode exploration pending**

Port strategy:

- Recreated the old React/Three downtown composition in Unity rather than attempting an incompatible scene export.
- Compressed the old approximately 300 m by 700 m downtown into the agreed 300 m by 300 m prototype boundary.
- Preserved the recognizable visual language while retaining the Unity player, interaction, vehicle, and data architecture.

Static city content:

- 4 by 4 city blocks with five north-south and five east-west street lines.
- 11 m asphalt roads, 16 raised sidewalk slabs, lane dashes, and intersection crosswalks.
- 47 deterministic buildings using beige, precast, brick, and blue-glass facade families.
- Four generated repeating facade textures with dark and warm-lit window variation.
- Storefront bands, recessed dark entrances, roof caps, and rooftop AC units.
- One concrete-frame construction site with crane mast and jib.
- 60 streetlights, nine traffic-signal props, four billboards, and perimeter trees.
- Western water strip, green outer terrain, pale distance fog, and procedural daylight sky.

Legacy assets:

- Migrated `lowpoly-cars.glb`, `drivable-sedan.glb`, and `truck.glb` from the old project.
- Normalized `car9` from `lowpoly-cars.glb` into `LegacyCar9Visual.prefab`.
- Updated `PrototypeSedan.asset` to reference the legacy car visual without changing vehicle gameplay code.
- Added eight static parked-car instances using the same visual wrapper.

Performance-oriented implementation:

- Road dashes and crosswalks are one generated mesh rather than hundreds of GameObjects.
- Buildings share four facade materials and four small 128 px procedural textures.
- Static city objects are marked static for later batching and baking.
- Raw third-party files remain isolated under `Assets/ThirdParty/LegacyProject`.

Verification:

- [x] Unity compiled the port builder without C# errors.
- [x] Unity imported all three legacy vehicle GLBs through glTFast.
- [x] Regenerated and saved `PlayerSandbox.unity`.
- [x] Confirmed 47 buildings, 16 blocks, 60 streetlights, nine signals, eight parked cars, four billboards, and one construction site.
- [x] Confirmed the vehicle definition references `LegacyCar9Visual.prefab`.
- [x] Captured and visually inspected elevated and street-level Unity renders.
- [x] Corrected inherited transform scaling found in the first validation render.
- [ ] Explore the city in Play Mode and verify collisions, vehicle entry, and road navigation.
- [ ] Profile the static city in a standalone macOS build before adding crowds.

Deferred from the old project:

- Multiplayer, combat, missions, interiors, and production UI remain deferred.
- Standalone profiling remains required before increasing simulation counts or map density.

## 2026-07-11 - Dynamic City-Life Port

Status: **Automated Play Mode smoke tested; hands-on play test pending**

Runtime systems:

- Added deterministic road routes and 24 lightweight traffic vehicles using four legacy vehicle variants.
- Added a timed traffic-signal network with 100 signal heads across the city intersections.
- Added 28 animated pedestrians with sidewalk routes and project-owned definition data.
- Added moving cloud layers, surrounding terrain, river geometry, hills, rocks, and deterministic forest scattering.
- Added detailed street furniture, emissive billboards, planters, bollards, and seeded parked vehicles.
- Added shared simulation layers and deterministic random/noise helpers.

Editor pipeline:

- Added generators for traffic assets, pedestrian assets, signals, terrain, trees, clouds, and city-life detail.
- Connected `CityLifeDetailBuilder` to `LegacyCityPortBuilder`, which was the missing final handoff step.
- Removed superseded placeholder billboards, parked cars, perimeter trees, and static signals to avoid duplicate content.
- Regenerated `PlayerSandbox.unity` and both legacy-city validation previews.

Verification:

- [x] Unity imported and compiled the new runtime and editor scripts without relevant C# errors.
- [x] Automated Play Mode smoke test found exactly 24 traffic vehicles, 28 pedestrians, 100 signal heads, and one cloud system.
- [x] Captured and visually inspected updated elevated and street-level renders.
- [x] Confirmed generated character, vehicle, signal, tree, and rock assets are present.
- [ ] Play through traffic flow, signal stopping, pedestrian movement, player collision, vehicle handling, and terrain boundaries.
- [ ] Produce and profile a standalone macOS build for frame pacing and stability.

Notes:

- Static validation renders confirm scene composition, but cannot prove movement quality or driving feel.
- Unity Editor performance is not representative of a standalone player.

Addendum (same day, later session):

- Upgraded streetlights with a support arm and a slim pole collider (the legacy collision registry treated poles as solid).
- Added the remaining legacy construction-site detail: crane cable, hanging hook, counterweight, alternating orange/white barrier fence ring, and gate-corner cones.
- Compile-verified both script assemblies (runtime and editor) with Unity 6000.0.79f1's bundled Roslyn compiler: zero errors, zero code warnings. This validated all city-life scripts without closing the open editor.
- [x] Regenerated `PlayerSandbox.unity` with the streetlight and construction upgrades.

## 2026-07-11 - Traffic Consistency Fixes (play-test feedback)

Status: **Scene regenerated and automated Play Mode verified; hands-on feel test pending**

Play-test findings and fixes:

- **Vehicles drove backwards:** long-axis GLB normalization cannot tell nose from tail; the car2/car9/truck models face -Z after it. Their visual prefabs are now flipped 180 degrees at bake (the primitive pod already faced +Z).
- **Traffic clogged permanently:** vehicle sensing treated all static geometry as obstacles, so parked cars (whose legacy curb offset physically overlapped the traffic lane), signal posts, and bollards braked routes to a permanent stop. Sensing now brakes only for living obstacles — anything with a Rigidbody or the player's CharacterController — matching the legacy obstacle kinds; parked cars moved to a true curb-hugging offset clear of the lane.
- **Residual gridlock:** two vehicles blocked in each other's crossing corridors can never resolve; after 3 s at a full stop a vehicle now creeps for 2 s ignoring other traffic (the player and pedestrians are still respected). Route spawn positions are also spread into per-car loop segments so two cars can no longer spawn overlapping.
- **Weak physics feel:** vehicles now pitch under braking/throttle in addition to the existing corner body roll and wheel spin.
- **Pedestrian stalls (same class of bug):** benches/planters near the sidewalk walking line could stall the crowd forever; pedestrians use the same living-obstacle filter, and the furniture lines moved (trees/bins to 0.95 m inset, benches to 2.9 m) to clear the 1.9 m walking loop.
- **Stray objects on roads:** streetlights no longer spawn on cross-street asphalt at intersections; the red prototype interaction cube moved from the central intersection onto a sidewalk slab; the driveable sedan now spawns parked at the east curb instead of mid-road.

Verification:

- [x] Runtime and editor assemblies recompiled cleanly with the bundled Roslyn compiler (0 errors, 0 code warnings).
- [x] Regenerated the flipped vehicle prefabs, parked cars, furniture, streetlights, and scene.
- [ ] Hands-on play-test forward-facing traffic, free-flowing loops, and collision recovery.
- [ ] If any vehicle model still faces backwards, toggle its `flipForward` argument in `TrafficAssetBuilder.EnsureAssets` and rebuild.

Addendum (player-car facing):

- The driveable sedan's `LegacyCar9Visual` is built by a separate path in `LegacyCityPortBuilder` that was missed in the traffic flip; play testing confirmed W drove the sedan toward its visual tail. Its normalization now also flips 180 degrees, which additionally confirms the traffic flip direction was correct.
- Reminder: facing fixes are baked into prefab assets — they appear only after re-running `OBLITERATUS AI/Build Player Sandbox`, not on Play alone.

## 2026-07-11 - Home Garage, Car Respawn, Sandbox Cleanup

Status: **Scene regenerated and automated Play Mode verified**

Root cause of "still backwards": prefab timestamps show the vehicle visual prefabs were never regenerated after the facing fixes — all backwards reports so far were against the stale 11:14 assets. The facing flips only take effect after the build menu runs.

New features:

- **Home garage** at the east ring road (~x 160, z 14), opening west onto the street: driveway pad bridging the curb, three walls, door header, flat roof. The player's sedan spawns parked inside, nose out.
- **Abandoned-car respawn** (`VehicleGarageReturn` on the sedan): after the player exits away from home, a 30 s timer runs; on expiry the car disappears from where it was left and returns to its garage slot with velocity cleared. Re-entering restarts the timer, and incidental physics movement before the car has been driven cannot arm a return.
- `VehicleSeat` now exposes `IsOccupied` for the respawn logic.
- **Removed the red prototype interaction cube** (and its point light) entirely per feedback; `PrototypeToggleInteractable` stays available for future world objects.
- **Player spawn moved** from mid-road (0, -8) to the garage forecourt (157, 22).

Verification:

- [x] Fetched `origin/unitybuild`; local and remote branch tips were already identical.
- [x] Runtime and editor assemblies recompiled cleanly with no relevant C# errors.
- [x] Regenerated `PlayerSandbox.unity` and the player-vehicle prefab assets.
- [x] Confirmed the generated scene has a garage and no `PrototypeToggleInteractable` or red interaction-light object.
- [x] Automated Play Mode test occupied the sedan, exited it away from home, waited the full 30 s, and confirmed it returned to the garage.
- [x] Confirmed all 24 NPC traffic vehicles remained active during the return test.
- [ ] Hands-on test the garage exit, driving controls, manual vehicle exit, and return presentation.

## 2026-07-11 - Open-World Traffic Feel Pass

Status: **Automated Play Mode verified; hands-on feel test pending**

Design direction:

- Kept the fixed 24-car, route-distance simulation for predictable traffic behavior and frame cost; no per-car NavMesh agents or per-frame route searches were added.
- Used the node/link, road-state, and per-driver-characteristic ideas described in Take-Two's `US20200338450A1` navigation patent as design reference, without claiming this prototype reproduces proprietary GTA implementation details.
- Added four deterministic intersection phase offsets so the entire city no longer stops and launches in lockstep.
- Added seeded driver profiles with small differences in acceleration, braking, following distance, launch reaction, corner speed, and yellow-light commitment.
- Added look-ahead corner braking so vehicles do not take every bend at full cruise speed.
- Reserved a 24 m initial spawn-clear radius around the garage exit. Normal obstacle sensing still makes NPC traffic yield when the player's car enters a lane.

Verification:

- [x] Unity imported and compiled the traffic changes without relevant C# errors.
- [x] Regenerated the signal prefab and `PlayerSandbox.unity`.
- [x] Confirmed 100 signal heads use four serialized offsets: 0, 5.5, 11, and 16.5 seconds.
- [x] Confirmed 24 NPC vehicles spawned and zero spawned within 20 m of the garage exit.
- [x] After 14 seconds, all 24 vehicles had moved more than 8 m and 17 were actively driving; the remainder were queued at signal phases.
- [x] No gameplay exceptions were logged during the traffic test.
- [ ] Hands-on assess merging from the garage, queue spacing, corner speed, collisions, and whether the density feels appropriate.

## 2026-07-11 - Streetlight Direction And Tree Wind

Status: **Scene regenerated and automated render verified; hands-on feel test pending**

Streetlights:

- Corrected the builder so each lamp arm rotates from its authored local axis toward the nearest road centerline.
- Vertical-road lamps now face east or west as required; horizontal-road lamps face north or south.
- Preserved the existing sidewalk placement, slim pole collider, support arm, and static batching.

Vegetation wind:

- Added one directional `WorldWind` object with gentle main force, turbulence, and low-frequency pulses.
- Added `TreeWindController`, which publishes four shared wind values instead of updating every tree from C#.
- Added the project-owned URP `Tree Wind Lit` shader. It performs height-weighted canopy sway, faster small-amplitude flutter, world-position phase variation, and subtle per-tree color variation on the GPU.
- Kept bark static and excluded only foliage from static batching. The shared foliage material enables GPU instancing, avoiding hundreds of Animators or per-tree `Update` methods.
- The implementation follows Unity's Wind Zone model of main force, turbulence, and pulses, adapted for the project's procedural prefab meshes rather than SpeedTree/Terrain trees.

Verification:

- [x] Unity compiled the runtime, editor, and shader changes without relevant errors.
- [x] Regenerated `PlayerSandbox.unity` and all five procedural tree prefabs.
- [x] Confirmed all 40 streetlight arms face their nearest road; zero incorrect headings were found.
- [x] Confirmed 446 foliage renderers use the wind shader, remain non-static, and share the instanced material.
- [x] Confirmed the scene contains exactly one configured wind controller.
- [x] Controlled offscreen render comparison measured 887 foliage-only changed pixels between zero-wind and wind-deformed frames.
- [ ] Hands-on check that normal wind tuning reads as a small rustle rather than excessive whole-tree motion.

## 2026-07-11 - Ambient Pedestrians And Population Recycling

Status: **Automated Play Mode verified; hands-on feel test pending**

Pedestrian behavior:

- Replaced single-state rectangular walking with a deterministic four-state
  controller: walking, idling, waiting at a curb, and crossing.
- Added three inexpensive idle actions: pause, look around, and step aside.
  Step-aside movement shifts toward the block interior so an idle pedestrian
  is less likely to stop an entire sidewalk queue.
- Preserved the analytic block loops, but pedestrians can now continue through
  eligible corners on a marked crosswalk and adopt the adjacent block loop.
- Crosswalk choices are seeded per pooled pedestrian. Boundary blocks turn as
  before, so no path leaves the playable grid.
- Pedestrians start a crossing only on the compatible green signal with enough
  phase time remaining, and only when no moving vehicle is approaching the
  crossing corridor.
- A pedestrian already crossing never freezes for a vehicle. They increase to
  a configured hurry pace until the threat clears.

Vehicle response:

- NPC traffic still uses its staggered forward BoxCast, but now identifies a
  pedestrian explicitly and gives a crossing pedestrian an additional 2.6 m
  safety envelope with a more conservative target speed.
- The anti-gridlock creep rule still ignores only other NPC traffic. Player and
  pedestrian obstacles remain respected during creep recovery.
- The player-controlled car is not auto-braked. Pedestrians wait before entry
  or hurry while crossing; player collision consequences remain a later design
  decision.

Population lifecycle:

- The crowd remains a fixed pool of 28 instantiated objects. Normal play does
  not instantiate or destroy pedestrian GameObjects.
- Agents beyond 110 m are considered for recycling only outside an expanded
  camera viewport. A 145 m hard limit sits beyond the current 95 m fog range.
- Recycled agents reappear on clear sidewalk positions 28-92 m around the
  player and outside the camera view. Work is staggered to six checks and at
  most two moves every 0.4 simulation seconds.
- The population focus remains the player transform while walking or driving,
  because the player object is parented to the occupied car.

Performance and asset notes:

- Physics queries use shared non-alloc buffers and are staggered across agents.
- Routes remain scalar-distance calculations; no pedestrian NavMesh agents or
  runtime path allocations were introduced.
- The current CesiumMan asset exposes one usable locomotion clip. Idle actions
  use procedural root motion and a slow clip pace as a placeholder until real
  idle clips are added through the replaceable character wrapper.

Verification:

- [x] Unity 6000.0.79f1 imported and compiled runtime and editor assemblies
  without C# errors.
- [x] Regenerated `Pedestrian_Casual.asset`, `Pedestrian.prefab`, and
  `PlayerSandbox.unity`; the scene serializes its signal-network reference and
  all population ranges.
- [x] Added the Editor-only `PedestrianSimulationValidator`, available at
  `OBLITERATUS AI/Validation/Run Pedestrian Simulation Smoke Test`.
- [x] Automated Play Mode observed idle, curb-wait, and active-crossing states
  with all 28 pedestrians and all 24 NPC traffic vehicles present.
- [x] After a controlled player teleport, the validator observed 24 existing
  pedestrian instance IDs move to pooled off-screen spawn positions.
- [x] No gameplay exceptions were logged during the smoke test.
- [ ] Hands-on assess idle frequency, curb crowding, crossing pace, traffic
  braking distance, visible spawn popping, and behavior around the driven car.
- [ ] Profile a standalone macOS player before increasing the 28-agent pool.

## 2026-07-12 - Legacy Utility Parity Pass

Status: **Compiled, editor-tested, generated, and automated Play Mode smoke
tested; hands-on input and water-feel checks pending**

Restored development controls:

- Added `DebugTools` on one generated `DeveloperTools` object.
- `F` toggles a collision-free inspection camera. Follow movement and world
  interaction are disabled only while flying; returning adopts the current
  view rotation before resuming the third-person camera.
- `R` returns the on-foot player to the captured scene spawn with the
  CharacterController safely disabled during teleport and vertical movement
  reset.
- WASD and arrow keys now work for walking, driving, and free-fly. Either Shift
  key works for sprint/fast fly. Free-fly accepts E/Q and legacy Space/C for
  vertical motion.

Performance diagnostics:

- Added a hidden-by-default `PerformanceHud`; `F3` toggles it.
- The overlay reports smoothed FPS/frame time, main-thread time when available,
  draw calls, triangles, Unity allocated/reserved memory, active pedestrian and
  traffic counts, player mode, and position.
- `F4` starts or finishes a 10-second baseline. JSON output includes average
  FPS, one-percent-low FPS, p50/p95/p99/worst frame time, peak render counters,
  peak Unity memory, population counts, screen, Unity version, OS, CPU, GPU,
  and the measurement limitation.
- Baselines are written only on request under
  `Application.persistentDataPath/PerformanceBaselines`.

World behavior and rendering:

- Added terrain-aware river wading to `PlayerMotor`. It uses the same analytic
  sample that baked the terrain, so no 1024 m trigger collider was added.
- Wading limits foot depth to 1.1 m below the water surface and applies a 0.55
  movement multiplier. Existing ground, jump, camera, and vehicle behavior are
  unchanged outside the river.
- Added one box-projected downtown Reflection Probe with a 340 x 90 x 340 m
  influence volume, 128 px HDR resolution, and 0.75 intensity.
- The builder bakes the cubemap synchronously, switches the probe to Custom,
  and explicitly assigns the generated texture so no lighting-data asset is
  required at runtime.

Tests and verification:

- Added six edit-mode tests under `Assets/_Project/Code/Tests/Editor` for
  signal phase boundaries, stop-line geometry, legacy Mulberry32 golden values,
  deterministic closed traffic loops, value-noise behavior, and river carving.
- [x] Runtime and editor assemblies compile with zero C# errors.
- [x] Unity Test Runner: 6 tests discovered, 6 passed, 0 failed, 0 skipped.
- [x] Regenerated `PlayerSandbox.unity` and `PrototypePlayer.prefab` with the
  new systems and serialized wading values.
- [x] Baked `DowntownReflectionProbe.exr` at 768 x 128 (six 128 px faces), about
  250 KB; converted validation preview was nonblank and showed downtown in all
  directions.
- [x] The scene's Custom probe holds an explicit cubemap asset reference.
- [x] Existing automated Play Mode smoke test still passed with 28 pedestrians,
  24 traffic vehicles, idle/wait/cross behavior, and 24 pooled recycles.
- [x] No gameplay exceptions were logged during the smoke test.
- [ ] Hands-on verify F/R/F3/F4, fly-camera transition, river entry/exit, and
  whether 55 percent wading speed feels correct.
- [ ] Record the first standalone macOS frame-time baseline before expanding
  simulation complexity.

Parity detail and intentionally deferred old content are recorded in
`LEGACY_FEATURE_PARITY.md`.

## 2026-07-12 - Quaternius Downtown Art Integration

Status: **Imported, generated, render verified, and automated Play Mode
verified; hands-on exploration and standalone profiling pending**

Asset intake:

- Added the free Standard edition of Quaternius' Downtown City MegaKit under
  `Assets/ThirdParty/Quaternius/DowntownCityMegaKitStandard`.
- Preserved its CC0 license and a project-specific `SOURCE.md` record.
- Retained all 153 Unity-oriented FBX files so later art passes can select
  different modules. Omitted duplicate Unreal/Godot exports and optional HDR
  interior cubemaps.
- Resized source textures larger than 1024 px before import. The project copy
  is approximately 36 MB instead of the original 244 MB download.
- Added an import processor that disables animation, cameras, lights,
  colliders, mesh readability, and other unused model data; textures are
  compressed and capped at 1024 px. Eleven modular pieces with invalid source
  normals are explicitly recalculated during import.

Safe integration:

- Added a replaceable `CityVisualSet` data asset rather than hard-coding model
  references into traffic or world logic.
- Added project-owned URP materials and prefab wrappers for the three complete
  Standard-edition buildings. Imported FBX files remain unmodified.
- The Small and Medium complete models are recorded as one-frontage infill
  buildings. They remain available for later authored rows but are excluded
  from automatic corner-lot placement because their side walls are blank.
- The Large model has two street facades and is used on five eligible lots in
  the three inner blocks surrounding the construction site. It is uniformly
  fitted to each lot footprint, rotated so detailed sides face the nearest
  roads, and given one simple generated BoxCollider based on final bounds.
- Every imported placement has a procedural fallback. Existing roads,
  sidewalks, road paint, signals, traffic routes, pedestrian paths, terrain,
  garage, water, and interaction coordinates were not changed.
- Quaternius road and sidewalk models are imported but intentionally inactive;
  they require a future adapter matching the canonical 11 m road width and
  current lane/crossing coordinates.

Verification:

- [x] Fresh Unity 6000.0.79f1 import and scene generation completed with no C#
  errors, code warnings, or remaining FBX import errors.
- [x] Generated three building prefabs, 14 project-owned URP materials, one
  visual catalog, five downtown instances, and a refreshed reflection cubemap.
- [x] Elevated and road-level renders were inspected. The road-level validator
  now explicitly opens `PlayerSandbox` and places its camera on a canonical
  road so lot art cannot enclose it.
- [x] Unity Test Runner: 6 tests discovered, 6 passed, 0 failed, 0 skipped.
- [x] Automated Play Mode smoke retained 24 traffic vehicles and 28
  pedestrians and observed idle, curb wait, crossing, and 24 pooled recycles.
- [x] No gameplay exceptions were logged during the smoke test.
- [ ] Reload the externally updated `PlayerSandbox` in the already-open Unity
  Editor and perform a hands-on collision, camera, traffic, and driving pass.
- [ ] Measure the first standalone macOS FPS/frame-pacing baseline before expanding
  Quaternius coverage or activating its modular roads.

## 2026-07-12 - Whole-Map Quaternius Art Replacement

Status: **Written and Roslyn compile verified; Unity regeneration, render
inspection, and Play Mode verification pending**

Direction change (user): the earlier fixed resource assumption no longer
controls asset quality, and the entire map should use Downtown City MegaKit
art instead of the three-block pilot while retaining balanced profiling.

Asset intake:

- Replaced the 1024 px downsized kit textures with the original
  full-resolution files (up to 2048 px) from the source download; `.meta`
  files were preserved so every existing material reference is intact. All
  153 FBX models were checksum-verified identical to the source download.
- Import processor v2 (`GetVersion` bump forces reimport): readable meshes,
  mesh compression off, and a 2048 px texture cap.

Modular building system:

- Measured every kit module offline from the pack's glTF export: wall tiles
  are 2 m x 3 m (some 4 m) with the facade plane at local z = 0 facing +Z and
  the base at y = 0; cornices are 2 m x 1 m; corner columns protrude past the
  two facade planes.
- New `QuaterniusModularBuildingBaker` assembles ten building designs from
  the Brick, Metal, and Trim module families (4-24 floor rows, 22-34 m
  footprints, including two glass towers and a pale-brick palette variant),
  each with four detailed facades, per-family corner treatments, door tiles,
  cornice ring, roof tiles, kit AC units, and a dark interior occluder box.
- Every design is baked into one multi-submesh mesh asset plus prefab, so a
  detailed building costs a handful of draw calls instead of hundreds of
  module objects. Brick corner yaw is derived from measured mesh bounds, so
  the bake is import-orientation proof.
- `CityVisualSet` gained footprint-aware variant selection plus bollard,
  planter, manhole, and AC-unit prop references; the previous height-only
  API remains for compatibility.

City-wide placement:

- `LegacyCityPortBuilder` now tries kit buildings on every lot in all 16
  blocks, towers included (the tower path previously always used procedural
  boxes; the three-block pilot restriction is removed). The procedural
  facades remain only as a fallback when the kit is not imported.
- Roads, sidewalk blocks, and the city foundation are now UV-mapped slab
  meshes using the kit asphalt and concrete textures with meter-scale UVs.
  Every footprint, surface height, collider, and paint coordinate is
  unchanged, so traffic routes, pedestrian loops, signals, and the road
  paint overlay are unaffected.
- Kit manhole covers are seeded along road lanes away from intersections.
- Sidewalk bollards and street-tree planters use the kit props at the same
  tuned positions and collider sizes; benches, bins, and umbrellas remain
  procedural (no kit equivalent).
- Streets keep the canonical 11 m width; the kit's 12/18 m street modules
  remain intentionally inactive.

Verification:

- [x] All 153 kit FBX files checksum-match the source download; textures
  re-copied at full resolution with GUIDs preserved.
- [x] Runtime and editor assemblies compile with Unity 6000.0.79f1's bundled
  Roslyn: zero errors, zero code warnings (new baker file included in the
  compilation set).
- [ ] Run `OBLITERATUS AI/Build Player Sandbox` in the Unity Editor to
  reimport the kit (v2 importer), bake the modular building set, and
  regenerate `PlayerSandbox.unity`.
- [ ] Inspect elevated and road-level validation renders for module seams,
  corner alignment, door placement, and ground-texture tiling.
- [ ] Re-run the automated Play Mode smoke test (24 traffic vehicles, 28
  pedestrians, pooled recycling) and hands-on drive the new city.

## 2026-07-12 - Kenney Car Kit Vehicle Replacement

Status: **Written and Roslyn compile verified; Unity regeneration and
hands-on driving pass pending**

Asset intake:

- Added Kenney Car Kit 3.1 (CC0) under `Assets/ThirdParty/Kenney/CarKit`
  with its license and a `SOURCE.md` record: all 50 GLB models with embedded
  palette textures, imported through the existing glTFast pipeline.
- Offline GLB inspection confirmed the authored convention: forward = +Z
  (front wheels at +Z), named `wheel-front-left`-style nodes, ~2.0 m wide
  toy proportions.

Vehicle wiring (visual swap only; no gameplay/physics code changed):

- Traffic: Car2 -> Kenney `suv`, Car9 -> Kenney `hatchback-sports`,
  Truck -> Kenney `delivery`. The shuttle pod remains the ported legacy
  concept. Parked cars reuse the Car2/Car9 wrappers automatically.
- Player sedan: Kenney `sedan` replaces the legacy car9 extraction in
  `LegacyCityPortBuilder`; the same `LegacyCar9Visual.prefab` path is
  reused so `PrototypeSedan.asset` keeps its reference.
- Kenney visuals are normalized to the definitions' collision width
  (cars 2.04 m, truck 2.5 m) instead of the legacy target length, because
  length-normalizing the kit's near-square proportions would produce 3.4 m
  wide cars that visually clip oncoming lanes. Truck spacing length reduced
  8.8 -> 6.5 m to suit the stubbier model.
- Kenney models use no forward flip (+Z authored); the legacy GLBs remain a
  fallback build path with their documented 180-degree flip.
- Kenney `wheel-*` nodes match the existing wheel-pivot regex, so traffic
  wheel spin keeps working; the truck gains spinning wheels (the legacy
  truck had none).
- The player vehicle's box-collider footprint now follows the measured
  visual bounds (the vertical center/size stay at the tuned ride-height
  values); the old hardcoded 4.15 m length left an invisible bumper around
  the much shorter Kenney sedan.

Verification:

- [x] Runtime and editor assemblies compile with the bundled Roslyn: zero
  errors, zero code warnings.
- [ ] Run `OBLITERATUS AI/Build Player Sandbox` (imports the kit, rebuilds
  vehicle wrappers/definitions, regenerates the scene).
- [ ] Verify all vehicles drive nose-first, wheels spin, parked cars sit at
  curbs, and the sedan fits its garage slot.

## 2026-07-13 - Quaternius Animated Characters (Player And Crowd)

Status: **Written and Roslyn compile verified; Unity regeneration and
hands-on look pass pending**

Asset intake:

- Added 13 characters from Quaternius' Ultimate Animated Character Pack
  (Nov 2019 free edition, CC0) under
  `Assets/ThirdParty/Quaternius/UltimateAnimatedCharacters` with license and
  `SOURCE.md`. Each glTF is self-contained (embedded buffers, no textures)
  and carries the full clip set (Idle, Walk, Run, SitDown, ...).

Character assignment:

- **Player**: `Suit_Male`, reserved exclusively for the player (absent from
  the crowd roster). CesiumMan remains the fallback when the pack is
  missing.
- **Pedestrians**: twelve civilians (Casual family x7, Worker x2, OldClassy
  x2, Suit_Female). `PedestrianDefinition` gained a prefab-variant array;
  the pool cycles variants deterministically by slot index. The hi-vis
  full-body tint hack is disabled when variants exist — the Worker models
  carry real vests.

Animation upgrade:

- New `CharacterAnimationBuilder` bakes per-character Idle/Walk animator
  controllers (a `Walking` bool with short crossfades; clips forced to
  loop).
- `PlayerAnimationDriver` and `PedestrianAgent` detect the `Walking`
  parameter at configure time: with it, idling plays the real idle clip at
  authored pace and walking scales `Animator.speed` to movement; without
  it, the legacy behavior (frozen pose / slow-motion walk) is preserved.
- No behavior, pooling, crossing, or recycling logic changed.

Verification:

- [x] Runtime and editor assemblies compile with the bundled Roslyn: zero
  errors, zero code warnings.
- [ ] Run `OBLITERATUS AI/Build Player Sandbox`; confirm the suit player,
  varied crowd, idle animations at rest, and no foot sliding at walk speed
  (tune `clipNaturalSpeed` on `Pedestrian_Casual.asset` and
  `authoredWalkSpeed` on the player if pacing looks off).
- [ ] Confirm the characters face their travel direction; if a model walks
  backwards, add a 180-degree yaw in the visual attach step.

## 2026-07-13 - Run Animation And Sittable Benches

Status: **Written and Roslyn compile verified; Unity regeneration and
hands-on pass pending**

Run gait:

- `CharacterAnimationBuilder` controllers gained a Run state ("Running"
  bool): Idle/Walk/Run with short crossfades, run clip loop-forced.
- `PlayerAnimationDriver`: sprinting past 6 m/s (walk 5, sprint 8) flips to
  the run clip and scales playback against a serialized authored run pace
  (4.4 m/s default).
- `PedestrianAgent`: movement above 2.05 m/s (crossing 2.35, hurry 3.17,
  walk max 1.7) plays the run clip at a 3.1 m/s natural pace, so crossings
  read as a jog. Legacy single-clip controllers keep the old behavior.

Sittable benches (Phase 4 content interaction + one interaction animation):

- Controllers add SitDown/StandUp states on a "Sitting" bool. SitDown is
  not looped, so its final frame holds the seated pose; StandUp plays
  through back to Idle on exit time.
- New `BenchSeat` (`IInteractable`, VehicleSeat occupancy pattern): "E  Sit
  on bench" prompt through the existing interactor; sitting disables the
  motor/interactor/animation driver, parks the player on a serialized seat
  anchor, and raises Sitting. E stands up: StandUp plays for its timed
  duration, then control returns at the captured pre-sit position. Players
  whose active rig lacks seat clips (CesiumMan fallback) are refused
  gracefully.
- `CityLifeDetailBuilder` adds `BenchSeat` to every generated bench.

Verification:

- [x] Runtime and editor assemblies compile with the bundled Roslyn: zero
  errors, zero code warnings.
- [ ] Regenerate the sandbox; verify sprint switches to the run gait,
  crossing pedestrians jog, and bench sit/stand aligns with the seat (tune
  `seatLocalPosition` on `BenchSeat` if the pose floats or clips).

Addendum (bench sit fixes, play-test feedback):

- The sit animation replayed forever and the character swung through the
  bench: glTFast imports every clip with looping enabled, and the first
  pass only forced looping ON for locomotion clips. SitDown/StandUp are now
  explicitly forced non-looping, so SitDown holds its final seated pose.
- Measured the SitDown end pose from the source glTF: pelvis lands 0.31 m
  behind and 0.52 m above the planted feet, matching the 0.505 m bench
  seat height. The seat anchor moved to put the feet 0.30 m ahead of the
  seat center so the seated pelvis lands on the seat.
- Both assemblies recompiled cleanly; regenerate the sandbox to rebuild
  the controllers with the corrected clip settings.

Addendum (crossing-corner geometry fix, play-test feedback):

- Pedestrians appeared to get stuck on the corner bollards ("railings")
  when entering crosswalks. Crosswalk corridors enter the sidewalk exactly
  1.9 m from the perpendicular block edge; the bollard rows started at
  2.0 m with a 0.55 m inset, so every crossing pedestrian intersected the
  first bollard almost dead-center (they move kinematically, so they waded
  through it rather than being blocked, and waiting pedestrians stood
  inside the cluster). Bollard rows moved to start at 3.0 m, clearing all
  crossing lines by more than the capsule + bollard radii.
- The kit tree planter (scaled 1.7 m) intruded 0.24 m into the 1.9 m
  walking loop's clearance; restored the legacy 1.3 m footprint (scale
  0.65) and matching collider.
- Editor assembly recompiled cleanly; regenerate the sandbox to apply.

## 2026-07-13 - Approved AA City Visual References

Status: **Documented; implementation pending**

- Added the nine user-provided city concepts under `References/VisualTarget` as
  optimized JPEG reference copies outside the Unity asset database.
- Added `ART_DIRECTION.md` as the authoritative interpretation of their city
  density, project-construction metaphor, street detail, interiors, vehicle
  finish, and third-person gameplay framing.
- Updated the README and build plan: the target is now AA-inspired grounded
  urban quality with balanced runtime behavior, not a permanently low-poly
  presentation.
- Recorded that generated logos, wording, vehicle branding, and malformed image
  details are not production assets and must be replaced with project-owned
  content.
- No runtime code, scene, prefab, package, or imported Unity asset changed.

## 2026-07-14 - Art Direction Pivot To Stylized Cartoon

Status: **Documented; implementation pending**

- Replaced the 2026-07-13 AA-realistic visual target with a stylized cartoon
  direction: slightly cartoony, saturated, toy-like city with chunky,
  expressive minion-type characters (original designs only; no licensed
  mascots such as the Despicable Me Minions).
- `ART_DIRECTION.md` rewritten. The `References/VisualTarget` images are
  demoted to composition, density, and layout references; their photoreal
  rendering is explicitly no longer the quality bar.
- Perceived-quality strategy: gradient toon shading, soft outlines, SSAO,
  ACES tonemapping, saturated palette, and clean stylized surfaces carry the
  upgrade; existing low-poly geometry (Quaternius kit, Kenney vehicles,
  baked trees) is re-judged after the shading pass instead of being replaced
  wholesale.
- Primary asset candidates recorded for the Phase 6B comparison block:
  ITHappy Cartoon City (free tier first, full pack after evaluation),
  Stylized Water 2 for the coastal edge, chibi character packs for crowds,
  and AI-generated original hero mascots (Meshy or Tripo, auto-rigged, on a
  commercial license tier).
- `README.md` style target and `BUILD_PLAN.md` Phase 6B updated to match;
  Phase 6B renamed to "Stylized Cartoon Visual Vertical Slice" with a
  style-proof comparison block as its first step.
- Characters stay Unity Humanoid-rigged so `CharacterAnimationBuilder`
  controllers retarget without behavior changes.
- No runtime code, scene, prefab, package, or imported Unity asset changed.

## 2026-07-14 - Art Direction Narrowed Toward Fall Guys

Status: **Documented; implementation pending**

- Narrowed the broad cartoon/minion/chibi/Astro Bot mixture to one primary
  quality reference: Fall Guys' readability, rounded toy finish, and bold color
  blocking, without copying its protected character or level designs.
- The project will use original Humanoid-rigged mascot characters. Fall Guys'
  bean silhouette, oval faceplate, costumes, branding, and level designs must
  not be copied or traced.
- Bounce is restricted to restrained walk, jog, and run cycles. Idle,
  conversation, tool use, driving, sitting, and other interactions remain
  planted; stumbling occurs only as an explicit gameplay reaction.
- Rendering prioritizes soft gradient lighting, contact shadows, matte
  plastic/rubber materials, rounded bevels, weighted normals, and broad clean
  color areas. Comic outlines, realistic weathering, generic anime chibi
  crowds, and photoreal humans are outside the target.
- Recorded the city-pack evaluation order: ITHappy Cartoon City Free and
  KayKit City Builder Bits first; Synty POLYGON City as the likely low-cost
  modular base; POLYGON Construction and Heist as focused expansions; Palm City
  and the full ITHappy collection deferred until a comparison proves value.
- Updated `ART_DIRECTION.md`, `README.md`, and `BUILD_PLAN.md`. No runtime code,
  scene, prefab, package, or imported asset was changed.

## 2026-07-14 - Stylized City Sandbox Scene (Second Scene From New Packs)

Status: **Unity generated and Play Mode smoke-tested**

Asset intake (three user-provided packs, kept outside `_Project`):

- `Assets/ThirdParty/ITHappy/CartoonCityFree` - 58 per-asset FBX/PNG files
  from the free Cartoon City pack (buildings, cars, van, futuristic car,
  palm, bushes, fountain, props). The combined scene FBXs are omitted.
- `Assets/ThirdParty/KayLousberg/CityBuilderBits` - 42 Unity-oriented FBX
  files + `citybits_texture.png` atlas (8 buildings with/without base,
  5 cars, roads, props). CC0.
- `Assets/ThirdParty/KayLousberg/ForestNaturePack` - 106 Unity-oriented FBX
  files + `forest_texture.png` atlas (trees, bare trees, bushes, grass,
  rocks). CC0.
- Each folder carries a SOURCE.md with origin, license, and import notes;
  `StylizedCityImportProcessor` applies the same static-scenery import
  settings the Quaternius kit uses.

New generation path (previous scene untouched, same base systems):

- `StylizedCityAssetBuilder` bakes project-owned wrappers: 12 building
  variants (4 ITHappy + 8 KayKit `withoutBase`) with matte URP materials
  remapped from the imported ones (pack atlas as fallback when the importer
  links no texture), 7 normalized street trees (6 KayKit + ITHappy palm)
  published through the new `CityVisualSet.TreePrefabs`, a stylized traffic
  fleet (ITHappy Car_06/Van/Futuristic_Car + KayKit taxi) on separate
  `Stylized_Traffic_*.asset` definitions, and the KayKit sedan as player
  car.
- `CityVisualSet` gained optional street-tree and surround-nature arrays;
  `CityLifeDetailBuilder` prefers it over the baked procedural trees and
  accepts an optional traffic fleet for the parked-car pass. The stylized
  catalog now supplies 12 forest-tree, 6 bush, and 6 rock wrappers to the
  outskirts scatter while the legacy catalog retains procedural fallbacks.
- `LegacyCityPortBuilder.Build(...)` overload accepts an alternate visual
  set, traffic fleet, player car, and a stylized-presentation flag: flat
  saturated road/sidewalk colors, brighter low-fog trilight ambient, and a
  dedicated `M_StylizedSky`.
- `PlayerSandboxBuilder` orchestration is parameterized through a
  `SandboxOptions` struct (scene path, art catalog, fleet, per-scene
  vehicle/probe/post asset paths). The original menu behavior is unchanged.
  Stylized scenes get a global URP volume (ACES tonemapping, bloom 0.35,
  saturation +16, vignette 0.12) and FXAA + post processing on the camera.
- New menu `OBLITERATUS AI/Build Stylized City Sandbox` writes
  `Assets/_Project/Scenes/Test/StylizedCitySandbox.unity` with its own
  vehicle prefab/definition, reflection probe, and post profile assets so
  the two sandboxes never overwrite each other. Signals, benches, billboards,
  and the terrain mesh stay from the base scene; characters and surround
  vegetation now use stylized-scene-specific generated assets.

Verification:

- [x] Runtime and editor assemblies compile with the bundled Roslyn: zero
  errors, zero code warnings (new sources added to the generated csproj
  lists by hand; Unity will regenerate them on focus).
- [x] Imported the three ThirdParty folders and ran
  `OBLITERATUS AI/Build Stylized City Sandbox`; checked building
  variety/rotation against the street grid, tree scale in planters, traffic
  cars driving nose-first, textures on KayKit models (atlas fallback covers
  unlinked materials), and the post-processing grade.
- [ ] Known limits: manholes are skipped (no kit prefab; procedural
  bollards/planters remain), wheel spin on the new fleet depends on the FBX wheel
  node names matching the existing wheel pattern, and vehicle materials are
  the FBX-imported ones (a gray vehicle means the importer did not link its
  texture - report it and it gets a remap like the buildings).

## 2026-07-14 - Matching Player And NPC Asset Review

Status: **Final asset recommendation documented; interim Quaternius integration
completed below**

- Confirmed the new stylized sandbox uses ITHappy Cartoon City Free as its
  primary building/vehicle family, supported by KayKit city and nature assets.
- Selected ITHappy Funny Characters as the preferred paid prototype family for
  both player and crowds: same publisher, Unity 6/URP support, Humanoid rigs,
  ready-made variants, shared atlas workflow, and sufficient modular coverage.
- Selected ITHappy Creative Characters Free as the no-cost technical test for
  scale, retargeting, seating, vehicle entry, and pedestrian spawning before a
  purchase.
- Cute Characters is not preferred because its oversized human heads move the
  art toward generic chibi styling. City Characters matches the full Cartoon
  City package literally but uses conventional humans rather than the approved
  rounded mascot direction.
- The final hero still requires project-owned Blender changes to silhouette,
  face, outfit, palette, and branding. Crowd variants should use restrained
  urban roles rather than novelty costumes.
- Integration will require a project-owned character catalog and shared
  retargeted controllers. The current builders assume animation clips are
  embedded in each Quaternius model, so a vendor-folder path replacement would
  be brittle and incomplete.
- No character asset was purchased, downloaded, imported, or modified during
  this review. No runtime code, scene, or prefab was changed.

## 2026-07-14 - Stylized Characters And KayKit Outskirts Integration

Status: **Implemented, regenerated, and Play Mode smoke-tested**

Character integration:

- Confirmed the only complete character package in Downloads was the CC0
  Quaternius Ultimate Animated Character Pack. It remains an interim prototype
  roster, not approval of the final hero/crowd art family.
- Added six urban-role glTFs from that package (Chef male/female and Doctor
  male/female, young/old), bringing retained source characters from 13 to 19.
- The stylized scene now generates its own player prefab, 18 pedestrian
  prefabs, pedestrian definition, and animator controllers under dedicated
  `Stylized` paths. Rebuilding it no longer overwrites the original sandbox's
  character outputs.
- Added project-owned matte URP character materials. They preserve glTF
  `baseColorFactor`, embedded textures when present, and double-sided rendering,
  then apply the restrained saturation/matte response used by the cartoon city.

Outskirts integration:

- Added separate surround tree/bush/rock slots to `CityVisualSet`, leaving the
  existing street-tree override intact.
- The stylized catalog publishes 12 KayKit forest trees, 6 bushes, and 6 rocks.
  `LegacySurroundBuilder` scatters them deterministically outside the city and
  falls back to the original procedural vegetation for catalogs without them.
- The generated scene contains 299 named outskirts tree instances, 103 bushes,
  and 55 rocks for seed `20260702`.

Verification:

- [x] Unity 6 imported all six added glTFs and regenerated their `.meta` files.
- [x] `StylizedCitySandbox.unity` rebuilt successfully; the editor log reports
  an 18-variant crowd and no generation exceptions or C# compiler errors.
- [x] Fifteen-second Play Mode smoke test produced no gameplay exceptions;
  player and pedestrian colors rendered correctly in the Game view.
- [ ] The final rounded mascot family is still unselected. Evaluate the
  shortlisted ITHappy options before replacing the interim Quaternius roster.

## 2026-07-14 - Creative Character Free Technical Integration

Status: **Historical experiment; rolled back and removed on 2026-07-15**

- Imported the user-provided ITHappy Creative Characters Free combined FBX and
  texture atlas under `Assets/ThirdParty/ITHappy/CreativeCharactersFree`.
- Added a project-owned builder that selects coherent wardrobe pieces from the
  modular FBX and generates one player visual plus ten urban NPC variants.
- The Creative source imports with a valid Humanoid Avatar but contains no usable
  animation clips. Retained `Quaternius/BaseCharacter.fbx` as a motion-only
  source and generated shared Idle, Walk, Run, SitDown, and StandUp states.
- Added explicit source-avatar mapping and embedded-clip name normalization so
  Unity reports every retained source clip as Humanoid motion.
- Rebuilt `StylizedCitySandbox.unity` against `CreativePlayerVisual.prefab` and
  `CreativePedestrians.asset`; the generated pedestrian definition references all
  ten variants.
- Play Mode exposed a blocking presentation defect: the Creative player and NPC
  meshes disappear when the Animator evaluates even though the gameplay objects
  continue moving and Unity emits no relevant exception or Avatar error.
- Animator/skinned-mesh culling overrides, camera reframing, and nearer initial
  crowd spawning did not correct the failure and were reverted.
- Full reproduction evidence and attempted fixes are tracked in `BUGS.md` as
  **BUG-001**. The later rollback entry records the final disposition.

## 2026-07-15 - Creative Character Rollback

Status: **Completed, regenerated, and Play Mode verified**

- Confirmed the disappearing meshes were caused by the forced Quaternius-to-
  Creative Humanoid motion source, not by the city scene, camera, renderer
  references, or pedestrian spawning. Valid Unity Timeline Humanoid motions kept
  the Creative meshes visible, but did not provide the required finished idle,
  sit, and stand animation set.
- Per project direction, restored Quaternius `Suit_Male` as the stylized player
  and `StylizedPedestrians.asset` as the 18-variant crowd.
- Removed the Creative source package, generated Creative prefabs/materials/
  controller/data, Creative editor tooling, raw download copy, and temporary
  Timeline retarget source.
- Kept the ITHappy Cartoon City Free and KayKit city/forest packs. Rebuilding the
  stylized sandbox still uses all 12 configured building variants plus the
  stylized traffic, street trees, and outskirts vegetation.
- Rebuilt `Assets/_Project/Scenes/Test/StylizedCitySandbox.unity`. Play Mode
  visually confirmed the old player, nearby animated NPCs, traffic, and curved
  ITHappy buildings together. The new log section contained no gameplay
  exception, missing-reference error, Animator error, or Avatar error.

## 2026-07-15 - City-Wide Stylized Polish And Floating Object Cleanup

Status: **Implemented, regenerated, and log-only Play Mode smoke-tested**

Presentation pass:

- Added `StylizedDistrictPolishBuilder` as a stylized-scene-only presentation
  layer. It generates a civic plaza with the ITHappy fountain, four benches,
  four tree planters, eight KayKit shrubs, garden beds, authored wayfinding,
  central mobility lanes, grounded block markers, pole-mounted street banners,
  warm lamp materials, and matching furniture/construction colors.
- Added deterministic building rotation to the stylized `CityVisualSet`, so
  the ITHappy and KayKit building catalog no longer resolves to the same few
  closest-size models across most blocks. The original Quaternius catalog keeps
  its existing closest-fit behavior.
- Rebalanced stylized asphalt, sidewalk, block paving, terrain greens, ambient
  light, procedural sky, post processing, and material smoothness. The old
  Quaternius player remains in use but now has a project-owned teal, coral, and
  yellow outfit palette.
- Restyled the player garage with isolated stylized materials, reduced the
  cloud layer to 14 slower billboards, regenerated the cloud texture with a
  multi-lobed silhouette, and restored matching `-90` player/camera alignment.
- Added ITHappy fountain/sign wrapper slots to `CityVisualSet`; the current
  plaza uses the fountain wrapper and a project-authored wayfinding pylon.

Floating-object correction:

- The first pass generated two awnings per building plus periodic facade
  banners from combined renderer bounds. Irregular curved buildings and rooftop
  vegetation made those axis-aligned bounds unsuitable attachment points,
  producing detached colored slabs around the map.
- Removed that entire bounds-derived building-accent system rather than adding
  per-model offsets. The rebuilt scene contains zero `AwningX`, `AwningZ`,
  `FacadeBanner`, or `BuildingAccents` objects. Color now comes from source
  building variants and reliably anchored street/plaza elements.

Verification:

- [x] Rebuilt `Assets/_Project/Scenes/Test/StylizedCitySandbox.unity` after the
  final Unity domain reload; the editor reported successful scene generation.
- [x] Scene-data checks found one civic plaza/fountain/wayfinding sign, eight
  shrub prefab overrides, 20 pole-mounted banners, 14 grounded block markers,
  and one mobility-lane root; all detached building-accent counts are zero.
- [x] Fifteen-second Play Mode smoke test produced no compiler, gameplay,
  missing-reference, null-reference, or index exceptions; Play Mode was stopped.
- [x] `git diff --check` passes for the changed polish/runtime source files.
- [ ] No final screenshot review was performed after cleanup, per the user's
  request to pause screenshots. Resume visual review only when requested.

## 2026-07-15 - Version 0.2.0 Release Scope

Status: **Prepared for GitHub release tag `v0.2.0`**

- Bumped Unity `bundleVersion` from `0.1.0` to `0.2.0` for the first complete
  stylized-city vertical-slice checkpoint.
- Included the stylized ITHappy/KayKit city and nature intake, 18-variant
  Quaternius crowd, stylized traffic fleet, city-life systems, civic plaza,
  presentation polish, floating-object cleanup, documentation, and generated
  Unity scene/prefab/data assets required to clone and open the project.
- Verified the three root download/import folders against the curated
  `Assets/ThirdParty` copies before cleanup: 58 ITHappy files, 42 KayKit city
  files, 106 KayKit forest files, and both KayKit licenses matched byte-for-byte.
- Moved those 42 MB of redundant local staging folders to the macOS Trash and
  added repository ignore guards so future imports cannot accidentally commit
  duplicate source-pack layouts.
- Kept the unrelated Caterpillar operator PDF outside the release scope and
  did not delete it.

## 2026-07-16 - Dimensional Stylized Outskirts And Nature Intake

Status: **Implemented, regenerated, and automated Play Mode validated**

Asset intake and ownership boundary:

- Verified the user-provided Ultimate Stylized Nature source against the
  identical copy in Downloads, then curated 42 FBX models and 12 compressed
  source textures into
  `Assets/ThirdParty/Quaternius/UltimateStylizedNature` (9.9 MB). Retained
  coverage is 20 trees, 6 bushes, 5 rocks, 3 grass clumps, and 8 flower/plant
  accents. Duplicate Blender, OBJ, and glTF model formats plus unused oversized
  texture maps were omitted.
- Retained the original CC0 license and added `SOURCE.md` with origin,
  retrieval date, curation notes, and the upstream license-file title mismatch.
- Added `StylizedNatureAssetBuilder`, which produces normalized project-owned
  wrappers and URP materials under `_Project`. Material slots are resolved
  deterministically by source model, so Unity's generic imported `Lit` label
  cannot collapse bark, leaves, flowers, grass, and rocks into one fallback.
- Moved the redundant 467 MB root staging folder to the macOS Trash after the
  curated intake became self-contained. The identical original source remains
  in Downloads, and `.gitignore` prevents future root staging copies from being
  committed.

Landscape implementation:

- Reworked `TerrainSampler` so broad land stays above the floor clamp and
  retains rolling elevation. The city blend was tightened, a low greenbelt
  berm was added around the foundation, and geometry-scale undulation now
  supports the biome color, soil, slope-rock, and river-sand layers.
- Increased each of the 60 generated terrain chunks from 33x33 to 65x65
  vertices (2 m spacing). Added a 1024 biome color map, repeatable detail map,
  and `StylizedTerrainLit` shader with soft URP lighting and subtle normal
  breakup. Ground appearance no longer depends on a single flat color plane.
- Composed 14 grove zones around city approaches and outer biomes. Seed
  `20260702` now generates 1,120 trees, 860 shrubs, and 210 rocks with slope,
  river, water, city, spacing, and world-edge exclusions.
- Added `GroundCoverRenderer`: deterministic grass/flower/plant placement
  rendered in distance- and frustum-culled GPU-instanced cells. The generated
  scene prepares 56,000 placements in 2,698 spatial draw batches with a 215 m
  maximum draw distance; no grass GameObjects are added to the hierarchy.
- Added `NatureWindLit` for restrained trunk-relative foliage sway and leaf
  flutter. The static-scene pass explicitly excludes both nature wind shader
  families so batching does not freeze or distort vegetation.

Verification:

- [x] Unity 6 imported and compiled all runtime, editor, and shader changes
  without C# or shader errors.
- [x] `StylizedCitySandbox.unity` rebuilt with exactly 1,120 named tree, 860
  bush, 210 rock, and one configured ground-cover object. Terrain chunk assets
  report 4,225 vertices each, and the obsolete fallback nature material has
  zero references and was removed.
- [x] Added the domain-reload-safe
  `OBLITERATUS AI/Validation/Run Stylized City Smoke Test`. It passed with one
  player, 24 traffic vehicles, 28 pedestrians, 56,000 ground-cover placements,
  supported surround shaders/materials, and 70.9 m measured terrain relief.
  The isolated runtime error scan was empty.
- [x] No screenshot or automated visual capture was performed, following the
  user's instruction. Final visual density and color judgment remains a manual
  Game-view check.
- [ ] Phase 7 must profile the denser foliage pass on the target Mac before
  draw distance or vegetation counts are increased again.

## 2026-07-16 - Grounding And Player Vehicle Feel Correction

Status: **Implemented, regenerated, and deterministic smoke suite passed**

Terrain and nature grounding:

- Added rendered-surface sampling to `TerrainSampler`. `SurfaceHeightAt`
  reproduces the generated terrain's two-metre vertex grid and interpolation;
  `SurfaceNormalAt` supplies the local slope.
- Routed trees, bushes, rocks, authored east-gateway cover, and GPU-instanced
  grass/accents through the same surface contract. Vegetation now uses a small
  asset-specific sink and restrained slope alignment instead of a global offset.
- Expanded the broad scatter to 1,650 trees, 1,400 bushes, and 260 rocks. The
  authored east gateway adds 30 trees, 180 bushes, 36 rocks, and 1,200 near-field
  cover clumps; the culled instanced pass prepares 76,000 placements.

Player vehicle correction:

- Found the visible float at the chassis contract: the old box collider reached
  `0.475 m` below the wheel plane. The generated chassis now starts at the wheel
  contact plane, the garage slot is `y=0.052`, and the 30-second garage-return
  destination uses the same position.
- Added `PM_ArcadeVehicle`, a zero-friction project physics material. The arcade
  controller is now the single owner of drive force, braking, lateral grip,
  rolling resistance, drag, and downforce instead of competing with default box
  friction.
- Reworked `ArcadeVehicleController`: `W` accelerates; `S` first brakes and then
  transitions into reverse below `0.35 m/s`; reverse speed, steering response,
  high-speed steering authority, handbrake, grip, and center of mass are tuned.
- Added `VehicleWheelAnimator`. It derives spin from Rigidbody forward speed,
  steers the front pivots, and applies restrained body pitch/roll for acceleration
  and cornering while collision remains on the stable arcade chassis.

Validation:

- Added `StylizedCityStaticValidator` for required systems, configured traffic
  and pedestrian populations, vegetation hierarchy/counts, exact terrain-root
  grounding, instanced cover, terrain relief, and player-car contact geometry.
- Added `PlayerVehiclePhysicsValidator`, which runs production controller code
  against real scripted Unity physics in a temporary editor scene, then restores
  the original scene setup. This replaced the unreliable automated Play Mode
  transition, which repeatedly stalled after two frames in the large city scene.
- The combined `OBLITERATUS AI/Validation/Run Stylized City Smoke Test` passed:
  24 configured traffic cars, 28 pedestrians, 1,650 trees, 1,400 bushes,
  260 rocks, 1,200 near-field cover objects, 76,000 instanced placements,
  `70.9 m` terrain relief, and `0.000 m` maximum near-field grounding error.
- Vehicle physics passed with `0.000 m` chassis contact offset, `10.5 m/s`
  forward speed, `-7.3 m/s` reverse speed, four spinning wheels, and front-wheel
  steering. Unity completed the final C# build without compiler errors.
- Verification was code- and log-based; no screenshots or image tests were run.

## 2026-07-17 - AFRC Player Car With Prometeo WheelCollider Physics

Status: **Generated, validated, and deterministic smoke suite passed**

Asset intake (documented in `Assets/ThirdParty/Mena/*/SOURCE.md`):

- Imported Mena's ARCADE: Free Racing Car FBX, five color atlases, and the
  emission atlas into `Assets/ThirdParty/Mena/ArcadeFreeRacingCar`. Demo
  scenes, road mesh, skyboxes, and built-in-pipeline materials were not
  retained.
- Retained Mena's original `PrometeoCarController.cs`, `PrometeoTouchInput.cs`,
  and the 31-page documentation as attributed reference source only. The
  original scripts read the legacy Input Manager directly, so they are never
  attached to the player car.

Player car replacement:

- `AfrcPlayerCarAssetBuilder` converts the raw FBX into the project-owned
  `AFRC_PlayerCarVisual` prefab: URP body and emission materials, 2.05 m
  normalized width, ground-plane alignment, and four `WheelPivot_*` transforms
  extracted from the model's independent wheel meshes.
- `StylizedCityAssetBuilder.EnsurePlayerCarVisual` now prefers the AFRC build
  and keeps the KayKit sedan as fallback when the source FBX is missing.
- `PrometeoWheelVehiclePhysics` is the project-owned WheelCollider backend
  following Prometeo's architecture: front steering with slew-limited angle,
  speed-scaled motor torque, service and coast braking, handbrake with reduced
  rear grip, and grounded downforce. `ArcadeVehicleController` keeps input,
  enter/exit, and the deterministic test hooks, and delegates drive to the
  wheel backend when configured.
- The sandbox builder raises the chassis box above the wheel contact plane
  (bottom at 0.26 m) so the four WheelColliders own road contact, and rebuilds
  the vehicle definition for the heavier WheelCollider drive (22 m/s top
  speed, 11.5 m/s^2 acceleration).

Fix during validation:

- `PrometeoWheelVehiclePhysics.ConfiguredWheelCount` and `WheelColliders` now
  lazily initialize from the serialized wheel references. The static validator
  reads them in Edit Mode before `Awake` runs, so the first smoke run reported
  zero configured wheels on a correctly built prefab.

Verification:

- [x] `Build Stylized City Sandbox` ran headless (batch mode,
  `-executeMethod`) and compiled all assemblies without C# errors while
  generating `AFRC_PlayerCarVisual.prefab` and both AFRC materials.
- [x] `Run Stylized City Smoke Test` passed headless: 24 configured traffic
  cars, 28 pedestrians, 1,650 trees, 1,400 bushes, 260 rocks, 76,000 instanced
  cover placements, 70.9 m terrain relief, and the parked AFRC player car at
  `y=0.052` with four wheel pivots and zero wheel-contact error.
- [x] The scripted vehicle physics test passed on the generated prefab:
  4/4 wheels grounded after settling, 6.3 m/s forward after 1.4 s, -4.9 m/s
  reverse with visible front steer, and wheel spin over 90 degrees in both
  directions.
- [ ] Hands-on play test of the AFRC car's feel (steering weight, handbrake
  drift, collision response against traffic) remains a manual editor check.

## 2026-07-17 - Vibecoding Plot, Terminal, Dome, And Traffic Fleet Swap

Status: **Implemented and compile-checked; scene regeneration pending in the
open editor**

Vibecoding plot (former construction site, block 10):

- Removed the generated construction site from `LegacyCityPortBuilder` and
  the stylized restyle pass. The block is now the reserved vibecoding plot:
  the dome building extracted from VertaScan's "Multiple Building Props"
  (CC-BY-4.0, eight glTF nodes, about 404k vertices) stands at the plot
  center, with Vaportrash's "Industrial Terminal" (CC-BY-4.0, 10.8k
  vertices, normalized to 1.55 m) 19 m west as the single access point.
- `VacantLotInteractable` (new, Runtime/Interactions) shows
  "E  Access plot terminal" through the standard `PlayerInteractor` flow;
  `Interact` is a deliberate no-op until the workspace-link feature lands.
  Interaction evolved across iterations: block-wide trigger, then inset
  trigger, then device-anchored discovery.
- Collision hugs the visible geometry: non-convex static MeshColliders per
  dome chunk, convex hulls on the terminal (ClosestPoint-compatible for
  the interactor). No primitive approximations remain on the plot.
- `VIBECODING_FEATURE.md` (repo docs) specs the full feature this plot
  serves: workspace folder linking, in-world reading, agent dispatch.

NPC traffic fleet:

- Replaced the ITHappy/KayKit traffic visuals with four cars extracted by
  node name from NextLevelModels' "Different Cars Pack" (CC-BY-4.0):
  Audi_2022, Fortuner_2023, Police_Car_1_1, and Mustang_Gt (7.5k-25.2k
  vertices each; the pack's 45k-91k models were deliberately skipped).
  Definitions are non-tintable to preserve the real paint textures.
- `TrafficAssetBuilder` gained a pack-node entry point and a rewritten
  wheel-pivot pass: renderer-bearing wheel meshes are clustered by
  position (tyre + alloy share a pivot), grouping containers are ignored,
  and steering wheels are excluded by name.
- Cleanup with reference verification: deleted the orphaned construction
  materials, the Van/Pod stylized prefabs and definitions, and the four
  retired car FBXs (`Car_06`, `Van`, `Futuristic_Car_1`, `car_taxi`);
  updated both vendor SOURCE.md retention lists. `car_sedan.fbx` stays as
  the player-car fallback.

Verification:

- [x] Both assemblies compiled cleanly via Unity's bundled Roslyn after
  every step (editor held the project lock all session).
- [ ] `Build Stylized City Sandbox` regeneration and the smoke suite must
  run after the editor imports the three new GLB packs; until then the
  saved scene references the deleted Van/Pod assets and shows missing
  references.
- [x] Play test confirmed the pack cars are authored facing -Z (traffic
  drove backwards); `BuildPackVehicleVisual` now passes `flipForward` and
  the next rebuild orients them correctly.
- [ ] Manual checks after rebuild: dome and terminal placement/scale on
  the plot, forward driving after the flip, wheel spin on all four new
  cars, and the CC-BY credits obligations (three Sketchfab attributions
  recorded in the SOURCE.md files).

## 2026-07-17 - Plot Terminal Workspace Screen Shell

Status: **Implemented and compile-checked; manual play check pending**

- Added the workspace screen (Runtime/UI, the folder's first modules) and,
  after a first flat draft read as cheap, redesigned it as a modular
  agentic-IDE layout in three files: `WorkspaceTheme` (deep neutral canvas,
  one indigo accent, monospace code font via OS Menlo/Monaco, bordered
  card helper), `WorkspacePanels` (`IWorkspacePanel` + Explorer with
  stubbed "Link Folder…", a code editor pane with a syntax-tinted welcome
  buffer and line-number gutter, an Agent side panel with a task input and
  Dispatch stub, and a Terminal/Tasks console with working tab switching),
  and `ProjectWorkspaceScreen` (icon rail, command-palette pill, status
  bar with notice API, layout composition). New features land as new
  panel implementations. It is the visual shell for the planned
  VS Code-like flow (open a project/directory, create, view, and edit
  files in-game) from `VIBECODING_FEATURE.md`.
- `VacantLotInteractable.Interact` is no longer a no-op: pressing E at the
  plot terminal opens the screen. Get-or-add keeps previously generated
  scenes working without a rebuild; the builder now also wires the
  component explicitly.
- While open, the screen disables `PlayerMotor`, `PlayerInteractor`, and
  `ThirdPersonCamera` (which also parks the camera's Escape cursor toggle,
  avoiding a double-handling conflict), unlocks the cursor, and restores
  everything on close (Escape or the ✕ button).
- The project runs the new Input System only (`activeInputHandler: 1`),
  where IMGUI gets no mouse events, so button clicks are resolved manually
  from `Mouse.current` positions converted into GUI space.
- [x] Both assemblies compiled via Unity's bundled Roslyn.
- [ ] Manual check: E at the terminal opens the screen, movement/camera
  freeze, Open Folder shows the status hint, Escape and ✕ both close and
  restore control.

## 2026-07-17 - Workspace Editor: Real Folder Linking, Browsing, Editing

Status: **Implemented and compile-checked; manual play check pending**

The workspace screen's Explorer and editor panels are now functional —
the P1 "workspace mirror" slice of `VIBECODING_FEATURE.md`, delivered
through the terminal screen instead of world buildings first:

- `WorkspaceLink` (Runtime/Save): persists the linked folder to
  `workspace.json` in `Application.persistentDataPath`; restored on the
  next screen open, invalidated when the folder disappears.
- `WorkspaceIO` (Runtime/Workspace): all file-system access behind the
  spec's security rules — native macOS folder picker via osascript,
  every path confined to the linked root, no delete operation exists,
  256 KB / 6,000-line caps, and binary files refused via null-byte sniff.
- `WorkspaceSession` + `OpenDocument` (Runtime/Workspace): open-buffer
  model with caret/edit operations (insert, newline, backspace, delete,
  arrows, home/end, click-to-caret) and dirty tracking.
- Explorer panel: lazy directory tree with expand/collapse, noise-dir
  filtering (node_modules, Library, .git, …), scroll, refresh, and
  "+ File" / "+ Folder" creation via an inline name prompt (Enter
  confirms, Escape cancels before it closes the screen).
- Editor panel: up to 8 tabs with dirty dots and confirm-to-discard
  close, monospace rendering with line numbers, blinking caret,
  caret-following scroll, Cmd/Ctrl+S save, and Cmd/Ctrl+V paste. File
  content renders without rich text so markup-like source displays
  literally.
- Input plumbing: typed text via `Keyboard.onTextInput`, manual key
  auto-repeat for editing keys, chord detection, and scroll routing —
  required because IMGUI receives no input under Input System-only mode.
- [x] Both assemblies compiled via Unity's bundled Roslyn.
- [ ] Manual play check: link a folder at the terminal, browse, open,
  type, save, create files/folders; verify Escape ordering (prompt →
  screen) and that the osascript dialog appears above a windowed game.

## 2026-07-17 - Workspace Editor Feel Pass: Backspace Fix, Fullscreen, Undo

Status: **Implemented and compile-checked; manual play check pending**

- Root-caused the reported "backspace doesn't delete" bug: on macOS the
  backspace key also arrives through `Keyboard.onTextInput` as DEL
  (0x7F), which passed the `>= ' '` printable filter and re-inserted an
  invisible glyph right where the key handler had deleted — the line
  never got shorter. `IsPrintable` now excludes DEL in both the editor
  buffer and the explorer's name prompt.
- The screen is now true fullscreen, and while it is open the world
  camera is disabled and `Time.timeScale` is zeroed (both restored on
  close) — nothing renders or simulates behind the editor, keeping it
  smooth. All editor UI timing already used unscaled time.
- Editor feel: grouped snapshot undo/redo (Cmd/Ctrl+Z, Shift+Z or Y,
  120 steps, typing bursts undo as one), auto-indent on Enter,
  current-line highlight in text and gutter, horizontal caret-follow
  scrolling for long lines (gutter masks scrolled text), PageUp/Down,
  and Cmd/Ctrl+W tab close with the same discard confirmation.
- Prompt safety: the create-name prompt is accent-bordered and any click
  outside it cancels it, so it can no longer silently swallow editor
  input.
- [x] Both assemblies compiled via Unity's bundled Roslyn.
- [ ] Manual play check: backspace visibly deletes, undo/redo, indent
  carry, long-line horizontal follow, fullscreen pause/restore on close.

## 2026-07-17 - Run Support (R1) Plus Editor Completeness Pass

Status: **Implemented and compile-checked; manual play check pending**

Run support, per `WORKSPACE_RUN_PLAN.md` R1:

- `WorkspaceProcessRunner` (Runtime/Workspace): the single child-process
  owner — argument-array commands (never shell strings), UTF-8
  stdout/stderr streamed through a concurrent queue into a 2,000-line
  ring buffer, exit code + duration reporting, Kill, 20-run history, and
  Shutdown on destroy so play-mode exit and domain reloads never orphan
  children. Deliberately generic so agent dispatch (`claude -p`) reuses
  it in R4.
- `RunnerRegistry`: extension → runner for python3/python, node,
  /bin/zsh, and `go run`; executables resolve once through a login shell
  (`zsh -l -c "command -v …"`) because Finder-launched builds get a
  minimal PATH; missing runtimes produce a clear install hint.
- Editor gained ▶ Run (tab bar) and Cmd/Ctrl+R: auto-saves, resolves the
  runner, starts the process with the linked root as cwd, focuses the
  terminal. ConsolePanel became a live terminal: severity-tinted lines
  (stderr red, system muted), auto-scroll that disengages while
  scrolled up, Kill/Clear buttons, and a TASKS tab run history.

Editor completeness (the previously logged gaps):

- Selection: shift+arrows/Home/End/PageUp/Down extend, mouse drag
  selects, Cmd/Ctrl+A selects all; typing/paste replace the selection,
  backspace/delete remove it; Cmd/Ctrl+C copies (whole line when
  nothing is selected, VS Code style) and Cmd/Ctrl+X cuts.
- Find-in-file: Cmd/Ctrl+F opens a find bar (prefilled from a
  single-line selection), Enter/Shift+Enter jump next/previous with
  wrap-around and select the match, live occurrence count, Esc or ✕ or
  clicking the text closes it. Escape now cascades find bar → name
  prompt → screen close.
- Syntax highlighting on real files: a line-local tokenizer
  (`SyntaxHighlighter`) for C#, JS/TS, Python, Go, C/C++, shell, Rust,
  Java, and JSON draws keywords/strings/comments/numbers/calls as
  separately positioned monospace labels — no rich text, so file
  content can never be misparsed as markup. Tokens cache per line
  string. Block comments are approximated line-locally (documented
  trade-off).
- Panels were split into per-module files (`CodeEditorPanel`,
  `ConsolePanel`) as they grew.
- [x] Both assemblies compiled via Unity's bundled Roslyn.
- [ ] Manual play check: run a .py/.js/.sh/.go file and watch live
  output, Kill an infinite loop, drag-select/copy/cut/paste, find with
  wrap, highlighting on a real source file, and PATH resolution from a
  Finder-launched standalone build.

## 2026-07-17 - Workspace HiDPI Scaling

Status: **Implemented and compile-checked**

- Play-test screenshot showed the workspace text unreadably small on the
  Retina display: IMGUI draws in physical pixels, so 12 px fonts render
  at half their intended visual size on a 2x panel.
- The whole screen now renders through a `GUI.matrix` scale derived from
  `Screen.dpi` (about 2x on Retina, clamped 1-2.75, height-based
  fallback when dpi reports 0). Pointer input converts into the same
  logical space, so all existing rect-based hit testing works unchanged.
- Cmd/Ctrl+= and Cmd/Ctrl+- zoom the UI in 0.1 steps like a real
  editor; the chosen scale persists via PlayerPrefs
  (`workspace.uiScale`).
- [x] Both assemblies compiled via Unity's bundled Roslyn.

## 2026-07-17 - Workspace Menu Bar

Status: **Implemented and compile-checked**

- Added a VS Code-style menu bar to the workspace header: File, Edit,
  Selection, View, Go, Run, Terminal, Window, Help — every item wired to
  existing functionality. Menu items that mirror keyboard chords fire
  the same chord flags through the input pipeline, so behavior (save
  notices, close-tab confirmation, find prefill) is identical either
  way; the rest call panel methods directly (create file/folder, link,
  refresh, focus terminal/tasks, kill, clear, zoom, tab cycling, go to
  start/end, select line).
- Dropdown interaction resolves in the Update input phase before panels
  handle clicks, so menu clicks can never fall through to widgets
  underneath; hovering another title while a menu is open switches
  menus, and any click closes the dropdown.
- Help > Keyboard Shortcuts opens a reference overlay; Escape now
  cascades overlay → menu → find → prompt → editor close. The header
  pill shows the linked workspace name.
- [x] Both assemblies compiled via Unity's bundled Roslyn.

## 2026-07-17 - Editor Review Execution: Correctness, Feel, Flexibility

Status: **Passes 1-3 of WORKSPACE_EDITOR_REVIEW.md implemented and
compile-checked; passes 4-5 (navigation, thesis) remain**

Pass 1 — correctness (review C1-C4):

- Files keep their own line-ending style: CRLF is detected on load and
  reproduced on save, so opening a CRLF repo file no longer rewrites
  every line ending. Trailing-newline presence was already preserved by
  the split/join representation.
- External-change guard: the active document polls its mtime every 2 s.
  Clean buffers silently reload with a notice; dirty buffers warn once;
  saving over an externally changed file refuses once and overwrites
  only on a repeated save within 5 s. Built explicitly for the future
  agent-edits-while-open scenario.
- Tab-aware rendering: tabs expand to 4-column stops at display time
  with buffer↔display column maps, so caret, click, and selection stay
  aligned in files that contain tabs (Makefiles, Go). Wide CJK glyph
  drift remains a documented approximation.
- Vertical caret movement now remembers the desired column.

Pass 2 — feel:

- Word ops (⌥←/→, ⌥⌫), double-click word select, triple-click line
  select; ⌘/ comment toggle driven by the highlighter's language data;
  line ops (⌥↑/↓ move, ⌘⇧K delete, ⌘Enter insert below with indent);
  ⌃G go-to-line popover; ⌘H find-and-replace (Tab switches fields,
  Replace/All buttons, case-insensitive) on top of the existing find;
  bracket/quote auto-close with skip-over typing; draggable scrollbars
  on the editor, explorer tree, and terminal.

Pass 3 — flexibility:

- Panel splitters: dragging the gaps resizes explorer/agent/console
  within clamps; sizes persist (PlayerPrefs).
- Collapsible panels: ⌘B explorer, ⌘J console, rail icons are now live
  visibility toggles (explorer/agent/console; ⚙ reserved), View menu
  gained the same toggles; layout reflows around hidden panels.
- Session restore: open tabs and the active tab persist in
  workspace.json and reopen with the workspace.
- Tab strip shrinks tabs to fit (88-152 px) and the document cap rose
  to 12.

Deferred from the review (honest): settings card (autosave, tab width),
inactive-tab close buttons and drag reorder, bracket-match highlight.
Passes 4-5 (Quick Open, global search, context menus with rename;
interactive terminal, git badges + diff viewer, agent dispatch) are the
next work.

- [x] Both assemblies compiled via Unity's bundled Roslyn after each
  pass.
- [ ] Manual play check across all three passes: CRLF round-trip,
  external edit reload/overwrite guard, tabs in a Makefile, word/line
  ops, replace-all, splitter drag + persistence, ⌘B/⌘J, session
  restore of open tabs.

## 2026-07-18 - Workspace Run R2: Compiled Languages

Status: **Implemented and compile-checked; validator run pending in the
open editor**

- `WorkspaceProcessRunner` now runs multi-stage jobs: a `ProcessStage[]`
  chains under one job, each stage starting only when the previous one
  exited 0; a failed stage prints "stage failed — remaining stages
  skipped" and finishes the job with that exit code. Kill clears queued
  stages. The old single-stage `Start` remains as a wrapper, so the
  shell console and agent runner call sites are untouched.
- `RunnerRegistry` gained compiled languages — C (clang), C++ (clang++,
  C++17), Rust (rustc), Java (javac then `java -cp` from the cache
  directory) — plus Ruby/Lua/PHP interpreters. `TryCreateStages` builds
  the stages with token substitution ({file}/{out}/{outdir}/{stem});
  artifacts live in `Application.temporaryCachePath/WorkspaceRuns`,
  never in the workspace. Missing toolchains produce actionable hints
  ("xcode-select --install", rustup, brew openjdk).
- `TriggerRun` uses the staged path and reports "Compiling …" for
  two-stage runs.
- Added `WorkspaceRunValidator` (edit mode, menu `OBLITERATUS AI/
  Validation/Run Workspace Process Test`): asserts streaming and exit
  codes with /bin/echo, two-stage chaining, fail-skip ordering, and
  kill-clears-queue using only system binaries — no language toolchains
  required, per the plan's R1/R2 validation strategy.
- [x] Both assemblies compiled via Unity's bundled Roslyn.
- [ ] Run the process validator from the editor menu; then a hands-on
  check: run a .c file (compile error → fix → run) and a .java file.

## 2026-07-18 - Source Control Panel And Venv Support

Status: **Implemented and compile-checked; manual play check pending**

- Run path now honors Python virtual environments: `RunnerRegistry`
  checks the linked folder for `.venv`/`venv` interpreter binaries
  before falling back to the global one (running the venv's python IS
  activation for import resolution). The persistent TERMINAL shell
  already supported manual `source .venv/bin/activate`.
- VS Code-style SOURCE CONTROL view in the left slot: the rail's new ⎇
  icon switches between Explorer and Source Control (clicking the
  active view collapses the slot; choice persists). The panel shows the
  branch, a commit-message box, Commit and Stage All, and the change
  list split into STAGED CHANGES / CHANGES with per-file +/− and
  click-to-open. Status bar shows `⎇ branch • N` change count.
- `WorkspaceGit` gained the player-initiated verbs — stage, unstage,
  stage-all, commit (sanitized single-line message) — plus branch and
  detailed porcelain entries, and now surfaces git's stderr so commit
  failures (e.g. missing identity) show real messages. Deliberately
  absent: discard, checkout, reset, push — nothing destructive exists.
- Fixed a latent input bug found during integration: the editor never
  checked the terminal/agent focus flags, so typing into those inputs
  also typed into the open document. The screen now clears typed text
  and editing keys for the editor whenever any input row has focus.
- [x] Both assemblies compiled via Unity's bundled Roslyn.
- [ ] Manual play check: stage/unstage/commit on a test repo, branch in
  status bar, focus routing (terminal typing must not edit the file).

## 2026-07-18 - Terminal Hardening Pass (Review Fixes)

Status: **Implemented and compile-checked; validator + play check pending**

Fixes from the terminal review, all confirmed valid:

- Process runner streams rewritten: character-wise background readers
  replace BeginOutputReadLine, so partial lines (prompts with no
  newline) appear while the process runs, carriage returns overwrite
  the current line (progress bars update live), ANSI/OSC escapes and
  BEL are stripped, and tabs render as spaces.
- Kill now signals the whole descendant tree (pgrep -P walk, deepest
  first) so `npm run dev`-style wrappers cannot orphan children. Added
  Interrupt (SIGINT to the tree, job continues) and CloseInput (EOF).
- OUTPUT jobs can receive stdin: the input row appears on the OUTPUT
  tab while a run is live and writes to the job (fixes interactive
  Python/C/Java runs hanging invisibly).
- Terminal input row: caret editing (arrows/Home/End/Delete), command
  history (Up/Down with draft preservation), terminal-style multiline
  paste (complete lines submit, fragment stays), Ctrl+C interrupt,
  Ctrl+D EOF, Ctrl+L clear.
- Shell starts as a login shell (-l -s) so TERMINAL sees the same PATH
  as the runner probe (Homebrew tools now work in both).
- Trust gate: the terminal — the one surface not confined to the linked
  folder — requires an explicit per-workspace "Trust Workspace &
  Enable" before executing anything; consent persists per root. This is
  the boundary agent-driven commands will also respect.
- Fixed the tab mix-up: FocusOutput (runs) vs FocusShell (terminal);
  the Show Terminal menu now opens TERMINAL, ▶ Run opens OUTPUT.
  Added a "⟳ New" session restart button.
- Validator extended: stdin round-trip via /bin/cat + EOF exit,
  partial-line visibility while running, and descendant reaping after
  kill (unique sleep marker + pgrep) alongside the existing chain/kill
  checks.

Still open (documented, not silently ignored): no PTY — so no tab
completion, no shell prompt, no vim/top/ssh, no signals beyond
INT/KILL, no terminal resize; no ANSI color rendering (stripped, not
mapped); pipe-order between stdout/stderr is approximate; single shell
session (no splits/profiles); no output selection/copy or clickable
links. A real PTY needs native openpty + a VT parser — its own project.

## 2026-07-18 - Codex In The Editor (Multi-Agent Provider)

Status: **Implemented and compile-checked; needs a CLI installed to run**

- Added `AgentRegistry` (Runtime/Workspace): a provider table for coding
  agent CLIs — Codex (`codex exec "<prompt>"`, default) and Claude Code
  (`claude -p "<prompt>" --output-format text`) — each resolved through
  the login shell like RunnerRegistry, with install hints. Adding a new
  agent is one table entry.
- AGENT panel now has a provider dropdown in its header; the choice
  persists (PlayerPrefs). Dispatch builds the command from the selected
  provider instead of the hardcoded `claude`, and the confirm prompt
  names the provider and warns it can modify files. The existing
  two-click confirmation and single-job guard are unchanged.
- The agent still runs on the shared `WorkspaceProcessRunner`, so it
  inherits this session's terminal hardening (descendant-tree kill,
  partial-line streaming, ANSI stripping) for free.
- [x] Both assemblies compiled via Unity's bundled Roslyn.
- [ ] To actually run: install a provider CLI (`npm i -g @openai/codex`
  or `@anthropic-ai/claude-code`) and authenticate it in a normal
  terminal first; neither is on this machine yet. Then: pick provider,
  type a task, Dispatch twice, watch the transcript, and confirm tree
  badges/diffs update via the existing onJobFinished refresh.

## 2026-07-18 - In-Game Agent Sign-In And Settings Panel

Status: **Implemented and compile-checked; needs an installed CLI to
exercise end-to-end**

- The ⚙ rail icon now opens a real SETTINGS view in the left slot
  (third leftMode alongside Explorer and Source Control). Its AGENT
  SIGN-IN section shows install and auth state per provider with a
  6-second probe cadence.
- Sign In button runs the provider's browser OAuth flow (`codex login`
  opens the browser and waits on a localhost callback — works from
  redirected pipes) with output streaming into OUTPUT. Claude Code's
  login wizard is TTY-only, so its in-game path is the API key.
- API Key… opens a masked inline field (paste-friendly); Enter stores
  the key in the macOS Keychain via /usr/bin/security under
  `obliteratus.agent.<id>.apikey`. Keys never touch project files,
  saves, PlayerPrefs, or logs; Clear Key deletes from the Keychain.
  Known prototype limitation (commented in code): the secret transits
  the `security` argv briefly, visible to local `ps`; a native Keychain
  binding replaces this before any release.
- `WorkspaceProcessRunner` stages accept environment overlays; agent
  dispatch loads the stored key and injects it as OPENAI_API_KEY /
  ANTHROPIC_API_KEY. No key stored → the CLI's own browser auth is
  used. Auth state detection also checks the CLIs' own marker files
  (~/.codex/auth.json, ~/.claude/.credentials.json).
- [x] Both assemblies compiled via Unity's bundled Roslyn.
- [ ] End-to-end check needs a CLI installed: Settings → Sign In (or
  paste key) → AGENT dispatch works without any terminal setup.

## 2026-07-18 - Seamless Agent Resolution (VS Code-Style)

Status: **Implemented and compile-checked; this Mac should now show
Codex installed + signed in with zero setup**

- Root cause of "codex not found": VS Code is seamless because its
  Codex extension bundles the CLI binary inside the extension folder —
  there is no system install. The game now does the same discovery:
  agent binaries resolve in three tiers — (1) the game's own
  npm-managed install under persistentDataPath/agents, (2) binaries
  bundled by editor extensions (globs over ~/.vscode, ~/.vscode-
  insiders, and ~/.cursor for openai.chatgpt-*/bin/macos-aarch64/codex,
  newest version first), (3) the login-shell PATH.
- On this machine tier 2 hits: the installed VS Code Codex extension's
  bundled binary, and ~/.codex/auth.json already exists from extension
  sign-in — the CLI shares that auth, so dispatch should work with no
  setup at all.
- Settings gained a one-click Install for machines with nothing: `npm
  install --prefix <managed> <package>` streamed into OUTPUT, no sudo,
  no global pollution; needs Node.js and says so otherwise.
- [x] Both assemblies compiled via Unity's bundled Roslyn.
- [ ] Play check: Settings should show Codex installed/signed-in via
  the extension binary; dispatch a small task end-to-end. Caveat noted:
  the bundled-binary path assumes the extension's CLI behaves like the
  standalone one (it is the same binary upstream); the managed npm
  install is the fallback if it ever diverges.

## 2026-07-18 - Live Codex Verification, Stdin Hang Fix, Dispatch Options

Status: **Verified live outside Unity; two fixes shipped from findings**

- End-to-end shell verification of the exact machinery the game invokes:
  the VS Code extension's bundled `codex` binary runs (codex-cli
  0.144.5), auth carries over ("Logged in using ChatGPT" — no in-game
  sign-in needed on this machine), and `codex exec` completed a real
  file-creation task in a scratch folder. Two findings became fixes:
- Finding 1 (user hit it live in-game): dispatch hung at "Reading
  additional input from stdin…". codex treats a piped-open stdin as
  pending extra instructions and blocks until EOF; the shell test
  worked only because bash closes stdin. Fix: the agent panel closes
  the process's stdin immediately after dispatch.
- Finding 2: codex's default sandbox is read-only and rejected the file
  write. Dispatch access is now a player option instead of a hardcoded
  flag.
- Added per-dispatch options to the AGENT panel (persisted per
  provider): model (codex: gpt-5.2-codex/5.1/5.1-mini; claude:
  opus/sonnet/haiku; "default" sends no flag), reasoning effort
  (codex `-c model_reasoning_effort`), and access — read-only /
  workspace (default; codex `--sandbox workspace-write`, claude
  `--permission-mode acceptEdits`) / full access (codex
  `danger-full-access`, claude `--dangerously-skip-permissions`, with
  a warning notice when selected). Also fixed the AGENT header status
  label overlapping the card title.
- [x] Both assemblies compiled; live CLI behavior verified from shell.
- [ ] In-game recheck after recompile: kill the stuck job, re-enter
  play, dispatch again — should stream and finish; options row visible
  above the task input.

## 2026-07-18 - Embedded Codex Deprecated-Model And Memory Fix

Status: **Implemented and compile-checked; in-game verification pending**

- Root-caused the first completed in-game dispatch failure from its live
  transcript: the panel explicitly selected `gpt-5.2-codex`, which is
  deprecated for ChatGPT-authenticated Codex, and the inherited memory
  generation hook then failed with an HTTP 400 after the turn.
- Replaced the stale Codex model choices with `gpt-5.6-sol`,
  `gpt-5.6-terra`, and `gpt-5.6-luna`; `default` still sends no model
  override and follows the player's shared Codex configuration. Existing
  saved model index 1 now maps to Sol instead of the retired model.
- Embedded Codex jobs now use `--ephemeral` and disable only memory
  generation for that one process. They still inherit normal Codex auth,
  instructions, MCP configuration, and existing memory context.
- Added a per-stage stdin redirection policy to `WorkspaceProcessRunner`.
  Agent dispatch starts with stdin unredirected, removing the race where
  Codex first saw an open pipe and printed "Reading additional input from
  stdin…" before the panel closed it. Terminal and Run File stages retain
  redirected stdin by default.
- [x] Unity 6000.0.79f1's bundled Roslyn compiled the runtime assembly with
  zero errors.
- [x] Live read-only smoke test against the same VS Code-bundled Codex CLI
  completed on `gpt-5.6-sol`, returned `EMBEDDED_CODEX_OK`, exited 0, and
  produced no memory-write failure.
- [ ] Exit and re-enter Play Mode so Unity reloads the changed scripts, then
  dispatch once from the AGENT panel against a disposable task.

## 2026-07-18 - Workspace Scrolling Usability Pass

Status: **Implemented and compile-checked; hands-on trackpad check pending**

- Replaced six duplicated raw-scroll multipliers with one normalized scroll
  path shared by Explorer, source control, editor text, Finder results,
  terminal/output, and Agent transcript. It distinguishes conventional
  120-unit mouse-wheel notches from the smaller continuous deltas produced by
  macOS trackpads, caps pathological one-frame jumps, and consumes scroll at
  the topmost hovered surface so overlays do not move content underneath.
- Enlarged every scrollbar's interactive width to 14 logical pixels while
  retaining a restrained 6-pixel visual thumb. Track clicks still move one
  page; dragging now has a substantially easier target on Retina displays.
- Agent and terminal live output now use sticky-bottom behavior: scrolling up
  pauses following, reaching the bottom resumes it, and a `Latest` control
  appears while detached. Page Up/Page Down work when the pointer is over the
  transcript and are consumed before the code editor sees them.
- Clicking the Agent transcript now releases the task-input focus instead of
  leaving typing accidentally attached to the prompt.
- Fixed stale hidden-panel routing: collapsed Agent and Terminal panels were
  still receiving input against their last drawn rectangles despite the
  surrounding comment claiming otherwise. Hidden panels now release focus and
  cannot consume scroll or keyboard events; source-control/settings focus is
  also visibility-scoped.
- [x] Unity 6000.0.79f1's bundled Roslyn compiled the runtime assembly with
  zero errors after the pass.
- [ ] Exit and re-enter Play Mode, then check slow two-finger movement, a fast
  trackpad flick, mouse-wheel notches if available, scrollbar dragging, and
  `Latest` recovery during a live Codex response.

## 2026-07-18 - Central Repository Factory Campus Expansion

Status: **Implemented, regenerated, and static-validated**

- Preserved the existing city and expanded only its central cross-axis. The
  factory plot stays centered at `(37.5, 37.5)` and grows from roughly
  `64 x 64 m` to `94 x 94 m`; standard corner blocks remain `64 x 64 m`.
- Increased the complete road-grid footprint from `300 x 300 m` to a compact
  `330 x 330 m` and the foundation to `340 x 340 m`. This creates usable room
  for one repository's structures, screens, and dependency pipes without
  turning routine traversal into an open-world commute.
- Moved all dependent edge content through shared layout values: road slabs,
  paint, manholes, streetlights, transit stops, traffic routes/signals,
  pedestrian paths, player spawn, garage, parked car, traffic garage-clearance
  zone, terrain plateau, east trail, and authored gateway vegetation.
- Added a deterministic layout regression test and extended the static scene
  validator to require the expanded plot and generated foundation dimensions.
- Regenerated `StylizedCitySandbox.unity` through Unity's existing city builder.
- [x] Unity runtime and editor assemblies recompiled with zero C# errors.
- [x] Stylized City Static Test passed: 24 traffic vehicles, 28 pedestrians,
  all authored and instanced vegetation counts, 70.9 m terrain relief, zero
  reported cover grounding error, and grounded AFRC player-car wheel physics.
- [x] Stylized City Smoke Test passed: zero wheel-contact error, all four
  WheelColliders grounded, AFRC wheels spinning with front steering, forward
  speed `6.3 m/s`, and reverse speed `-4.9 m/s`.
- Follow-up visual correction: enlarged blocks were still sharing the original
  `64 x 64 m` render mesh, leaving light-colored exposed bands around the
  `94 x 94 m` factory plot. Added reusable slab variants for `64 x 94`,
  `94 x 64`, and `94 x 94 m` blocks plus matching widened sidewalk meshes, so
  paver color and tile density now cover every block's real dimensions.
- Moved the cyan mobility strips from the obsolete world-zero centerline to
  the factory approach road at `-15 m`. Static validation now checks both the
  rendered factory mesh dimensions and every mobility-lane offset.
- [ ] Hands-on Play Mode traversal and visual composition review remain; no
  screenshot or Play Mode test was run in this pass.

## 2026-07-19 - Isolated CodeFactory Vertical Slice

Status: **Implemented, scene-generated, and focused-test verified**

- Added CodeFactory as an additive subsystem under new `_Project/Code/*/CodeFactory`
  paths. No existing city builder, city scene, player, traffic, workspace, or
  agent-panel source file was changed.
- Added the four schema-version-0 example contracts under
  `Assets/StreamingAssets/codefactory` and vendored the official YamlDotNet
  18.1.0 `netstandard2.1` binary for Unity/Mono deserialization.
- Implemented typed project, policy, theme, and identity data contracts plus
  validation for schemas, ontology compatibility, workspace identity,
  references, summaries, registry coverage, paths, and tombstones.
- Implemented policy-driven collapse, render resolution, traversable-candidate
  filtering, and first-match traversal. Formula execution is limited to the two
  schema-version-0 expressions and fails loudly on unknown formulas.
- Implemented a data-derived API slice manifest. It resolves to 17 entities and
  6 edges without hardcoding that list. Edge selection uses an immutable active
  set so context discovered by one edge cannot pull in unrelated later edges.
- Implemented deterministic ring layout sorted by stable opaque IDs. Collapsed
  emitted children become attached ports; mixed containers remain expanded;
  required web/shared context renders at horizon distance.
- Added a runtime primitive renderer with a futuristic white, graphite, cyan,
  and amber palette; continuous and dashed Bezier links; candidate confidence
  labels; packet motion; an interactive route-confirmation gate; in-memory
  unknown-file classification; and the provider-neutral `IAgentActivitySink`.
- Added `OBLITERATUS AI > Code Factory` menu commands to validate the contracts
  and generate the isolated `CodeFactorySlice.unity` scene. The scene reuses the
  existing stylized player and third-person camera and does not alter the city.
- Added `CODE_FACTORY_SLICE.md` with build/run instructions, proven behavior,
  and explicit boundaries for later prefab catalog, write-back, repository
  scanning, and agent-event integration work.
- [x] Unity compiled runtime and editor assemblies with zero C# errors.
- [x] All 9 focused CodeFactory EditMode tests passed, including mutation,
  determinism, 17/6 manifest, world build, and teardown checks.
- [x] Full EditMode run: 15 of 16 tests passed. The only failure is unrelated
  existing work: `CityLayout_ReturnsNextNorthboundAndEastboundStopLines`
  expects the old `12.9 m` stop distance while the widened street layout now
  returns `102.9 m`. It was not changed in this pass.
- [ ] Replace primitive forms with unified prefab variants after the semantic
  slice is reviewed in Play Mode.
- [ ] Connect real agent completion/file-change events to
  `CodeFactoryAgentActivityController`; the sink and path mapping are ready but
  existing workspace internals were deliberately left untouched.

## 2026-07-19 - Curated CodeFactory Prefab Catalog

Status: **Implemented, generated, scene-integrated, and focused-test verified**

- Curated 10 Molten Maps FBX models as the primary machine, console, door,
  corridor, floor, light, and screen family; 9 Quaternius FBX models as
  structural support; and 9 BlenderKit GLBs as pipes, ducts, cables, and
  control-panel infrastructure. The selected set is about 11 MB instead of
  importing the complete multi-format downloads.
- Preserved source ownership and license records under `Assets/ThirdParty`.
  Unknown-license staged models and duplicate OBJ/GLB/FBX variants were not
  imported.
- Decoded the BlenderKit copies from required Draco compression and stripped
  required WebP materials before Unity import. The wrappers use a project-owned
  URP material, so this reduced unsupported dependencies without changing the
  displayed result. All nine portable GLBs pass glTF-Transform validation and
  import through glTFast; an unused fan candidate remains staged after its
  portable copy still failed Unity import.
- Added `CodeFactoryPrefabCatalog`, exact form resolution, a dedicated port
  prefab, `CodeFactoryPrefabVisual` accent bindings, and primitive fallback for
  missing catalogs or mappings.
- Added a deterministic editor builder for composite wrapper prefabs,
  project-owned URP materials, normalized scales, colliders, label heights, and
  all 20 current entity-form aliases.
- Changed entity recoloring from shared-material mutation to
  `MaterialPropertyBlock`, preventing role or agent activity on one entity from
  recoloring every prefab that shares its material.
- Added `CODE_FACTORY_PREFAB_CATALOG.md`, updated slice/audit documentation, and
  added focused catalog-resolution coverage.
- [x] Unity imported all selected FBX files and all nine portable BlenderKit
  GLBs without errors.
- [x] Catalog generation produced 13 composite wrapper prefabs, 4 URP
  materials, 20 form mappings, and a dedicated port prefab.
- [x] Catalog validation passed and `CodeFactorySlice.unity` was rebuilt with
  the generated catalog assigned.
- [x] All 11 focused CodeFactory EditMode tests passed, including real catalog
  asset integration across all 17 visible slice entities with no primitive
  fallback.

## 2026-07-19 - CodeFactory Route and Label Readability Pass

Status: **Implemented and focused-test verified**

- Replaced the high Bezier dependency arches, which rose as much as seven
  metres and read as floating rods, with deterministic ground-level service
  routes.
- Route endpoints now use imported-model renderer bounds, keeping lines out of
  the middle of machines and buildings. Ambiguous candidates receive small,
  consistent lateral branch offsets instead of overlapping paths.
- Grounded the route-confirmation gate and raised only its confidence label,
  while keeping moving packets on the service line.
- Replaced bare world text with compact navy billboard plates, readable light
  text, and role-colored strips. Label height is now derived from each actual
  imported visual so signs clear differently sized catalog models.
- Changed entity placement to builder-local coordinates so a later city plot
  anchor can move the complete factory without entities returning to world
  origin.
- [x] Unity recompiled with zero C# errors.
- [x] All 13 focused CodeFactory EditMode tests passed, including new route
  height and label contrast-plate assertions.
- [x] An 8-second log-only Play Mode smoke run produced no CodeFactory,
  missing-reference, or runtime exceptions.
- [ ] Hands-on visual composition review remains; no screenshot or image test
  was run in accordance with the current testing constraint.
