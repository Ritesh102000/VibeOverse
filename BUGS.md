# Bug Log

This file records deferred and closed gameplay defects. Do not mark a runtime
issue fixed from an import or compile result alone. Use Play Mode for player-
facing behavior or a deterministic Unity physics/scene validator when editor
automation cannot advance the full scene reliably.

## BUG-005: CodeFactory links float overhead and labels lose contrast

- **Status:** Closed in runtime generation on 2026-07-19; visual review pending
- **Severity:** Medium
- **Scene:** `Assets/_Project/Scenes/Test/CodeFactorySlice.unity`

### Root cause

Every dependency used a vertical Bezier rise clamped between `2.5` and `7 m`,
which made links look like unrelated rods suspended above the new industrial
prefabs. Labels were bare, mostly white `TextMesh` objects with fixed heights,
so they disappeared against the white assets and bright sky and could intersect
models whose imported dimensions differed from primitive placeholders.

### Resolution

- Routed dependencies at a fixed `0.2 m` service-floor height with endpoints
  offset from the actual visual bounds.
- Added deterministic branch offsets for ambiguous candidate routes and
  grounded the confirmation gate.
- Added dark billboard plates, role-colored accent strips, and readable text to
  entity and confidence labels.
- Derived entity-label clearance from renderer bounds instead of only using a
  fixed prefab value.
- Added focused tests proving all route vertices remain at ground height and
  every generated entity label has its contrast plate, accent, and text.
- All 13 focused CodeFactory EditMode tests pass, and an 8-second log-only Play
  Mode smoke run produced no CodeFactory or runtime exceptions. A user-facing
  visual review remains because image testing was intentionally not performed.

## BUG-001: Creative Character visuals disappear in Play Mode

- **Status:** Closed by asset rollback on 2026-07-15
- **Severity:** High
- **Scene:** `Assets/_Project/Scenes/Test/StylizedCitySandbox.unity`
- **Decision:** Do not restore ITHappy Creative Characters Free without a new,
  isolated character evaluation

### Reproduction

The Creative player and NPC meshes were visible before Play Mode, then vanished
when their Animators evaluated. The camera and gameplay transforms continued to
move and Unity emitted no relevant runtime exception.

### Root cause

The Creative FBX had a valid target Humanoid Avatar but no usable embedded
motions. Its first controller was retargeted from a Quaternius skeleton that is
not a valid Humanoid motion source: the legs and pelvis are siblings and the rig
lacks a conventional foot chain. Forcing that source through a custom Humanoid
mapping produced a destructive retargeted pose.

A diagnostic controller using valid Unity Timeline Humanoid motions kept the
Creative player and nearby NPCs visible while idle and moving. That proved the
renderer, camera, scene references, and Creative target Avatar were not the
primary failure. The replacement source still lacked the project's required
sit/stand set and its supplied stance was a T-pose, so keeping this integration
would have required a separate production animation pack and another full
interaction pass.

### Tried fixes that did not solve it

1. Set the Animator to `AlwaysAnimate` and enabled `updateWhenOffscreen` on all
   skinned renderers.
2. Widened and reframed the third-person camera.
3. Seeded pedestrians closer to the player.
4. Rebuilt the Creative prefabs, material remaps, Avatar, and shared controller.
5. Filtered new Play Mode logs for exceptions, missing references, Animator
   errors, and Avatar errors; none explained the disappearing meshes.

The culling, camera, and crowd experiments were reverted because they changed
runtime behavior without correcting the rig failure.

### Resolution

- Restored Quaternius `Suit_Male` as the stylized player.
- Restored the 18-variant Quaternius stylized pedestrian definition.
- Removed the Creative source FBX/texture, generated prefabs, materials,
  controller, data asset, import/build tooling, and temporary retarget motions.
- Rebuilt `StylizedCitySandbox.unity` without changing its ITHappy/KayKit city,
  vehicle, tree, or outskirts assets.
- Verified in Play Mode that the player and nearby NPCs are visible and the new
  curved city buildings and traffic remain present. The new runtime log section
  contained no gameplay exception, missing-reference error, Animator error, or
  Avatar error.

## BUG-002: Colored facade objects float beside stylized buildings

- **Status:** Closed on 2026-07-15
- **Severity:** Medium
- **Scene:** `Assets/_Project/Scenes/Test/StylizedCitySandbox.unity`

### Root cause

The first city-wide polish pass placed generic awnings and vertical banners at
the axis-aligned combined renderer bounds of each imported building. Curved
ITHappy silhouettes, rotated KayKit models, and rooftop vegetation expand those
bounds beyond the actual facade, so some generated accents appeared as random
floating slabs.

### Resolution

- Removed bounds-derived `AwningX`, `AwningZ`, and `FacadeBanner` generation.
- Kept only deterministic ground-bound or parent-anchored polish objects:
  mobility lanes, block markers, plaza furniture/planting, and streetlight
  banners.
- Rebuilt the scene and confirmed through serialized scene data that all three
  detached-object name families and the `BuildingAccents` root have zero
  instances.
- Ran a 15-second log-only Play Mode smoke test with no runtime or missing-
  reference exceptions. A screenshot review was intentionally not run.

## BUG-003: Outskirts grass and vegetation float above uneven terrain

- **Status:** Closed on 2026-07-16
- **Severity:** High
- **Scene:** `Assets/_Project/Scenes/Test/StylizedCitySandbox.unity`

### Reproduction

Scattered grass, bushes, rocks, and occasional trees appeared detached from the
rolling outskirts. The error varied by position and was most obvious on slopes
and around the east city approach.

### Root cause

Placement sampled the analytic terrain function while the visible terrain is a
two-metre vertex grid. Between vertices, the rendered mesh uses interpolation,
so the analytic result and visible surface could disagree. Several generated
objects also remained world-up instead of following the local slope.

### Tried fixes that were insufficient

1. Increased global vegetation density. This filled empty areas but did not fix
   the height mismatch.
2. Added fixed vertical offsets. One offset could hide the problem on flat
   ground but caused sinking or floating elsewhere.
3. Relied only on broad GPU-instanced cover. Important near-field approaches
   still needed authored, individually verifiable clumps.

### Resolution

- Added `TerrainSampler.SurfaceHeightAt` to reproduce the rendered two-metre
  terrain grid and bilinear interpolation exactly, plus `SurfaceNormalAt` for
  slope alignment.
- Routed broad vegetation, the authored east-gateway nature, and all instanced
  cover placement through the rendered-surface sampler with asset-specific sink.
- Rebuilt the scene with 1,650 broad-scatter trees, 1,400 bushes, 260 rocks,
  76,000 instanced cover placements, and 1,200 visible near-field cover objects.
- The static validator found zero vegetation roots above its 0.04 m tolerance;
  near-field cover had a maximum grounding error of `0.000 m`.

## BUG-004: Player car floats and has incomplete arcade driving behavior

- **Status:** Closed on 2026-07-16
- **Severity:** High
- **Scene:** `Assets/_Project/Scenes/Test/StylizedCitySandbox.unity`

### Reproduction

The garage car appeared above the floor, `S` did not provide a usable brake-to-
reverse transition, movement lacked stable arcade grip, and the visible wheels
did not spin or steer.

### Root cause

The chassis collider extended `0.475 m` below the visual wheel plane, so physics
correctly rested an invisible box on the ground while the visible car floated.
The old controller treated reverse as a simple signed force without explicit
direction-change braking or speed-aware grip. The imported car visual also had
no component connecting Rigidbody velocity and steering input to its wheel
pivots. Finally, default collider friction duplicated the controller's explicit
grip and could pin the box chassis at low speed.

### Tried fixes that were insufficient

1. Lowering only the parked transform hid the gap initially, but physics raised
   the car again because the collider still extended below the wheels.
2. Applying controller forces with default collider friction produced no useful
   deterministic travel at low speed.
3. The first automated Play Mode harness stalled after two editor frames during
   the large scene transition, so it could not provide a reliable pass/fail
   signal for this defect.
4. The first scripted-physics attempt did not call `Physics.SyncTransforms`
   while Auto Sync Transforms was disabled, leaving newly moved colliders at
   stale simulation transforms.

### Resolution

- Moved the chassis collider so its bottom is exactly the visible wheel contact
  plane, parked the vehicle at `y=0.052`, and kept the garage-return position in
  sync.
- Added a project-owned zero-friction arcade physics material; longitudinal
  drive, braking, lateral grip, rolling resistance, drag, and downforce are now
  controlled explicitly.
- Reworked input so holding `S` brakes a forward-moving car and selects reverse
  below `0.35 m/s`; reverse speed and high-speed steering are limited separately.
- Added four-wheel spin, front-wheel steering, and restrained acceleration/
  cornering body lean without replacing the stable box-collider chassis.
- Added a deterministic Unity physics validator plus a composite scene smoke
  suite. Final result: `0.000 m` contact offset, `10.5 m/s` forward,
  `-7.3 m/s` reverse, four spinning wheels, and front-wheel steering.
