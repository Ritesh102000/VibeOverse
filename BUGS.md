# Bug Log

This file records deferred and closed gameplay defects. Do not mark a runtime
issue fixed from an import or compile result alone; verify it in Play Mode.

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
