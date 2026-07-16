# OBLITERATUS AI V2

Unity prototype for a small open-world multiplayer city experience.

Current prototype version: **0.2.0** (stylized city vertical slice).

## Direction

- Build in Unity, not Three.js, for V2.
- Target macOS first because development and testing are on Mac.
- Use Unity Personal while the project qualifies for the free tier.
- Keep the prototype small, playable, and measurable before expanding.

## First Prototype Goal

Create a compact city district where a few players can walk around, see each other, enter a simple vehicle, and interact with world objects.

## Current Vehicle Controls

- `E`: enter or exit the player car when the interaction prompt is visible
- `W` / Up Arrow: accelerate forward
- `S` / Down Arrow: brake, then transition into reverse once nearly stopped
- `A` / `D` or Left / Right Arrow: steer
- `Space`: handbrake

## Style Target

The approved direction is recorded in `ART_DIRECTION.md`: a saturated,
rounded toy-city with the readability, finish, and playful motion associated
with Fall Guys, using completely original mascot characters and branding.
Character bounce is limited to a restrained walk/jog/run treatment; idle and
interaction poses remain stable.
The images under
`References/VisualTarget` are composition and layout references only, not a
rendering-quality benchmark.

The art direction should be:

- rounded and chunky in proportion, saturated in color, readable in motion
- carried by readable walk-cycle personality, soft gradient shading, clean matte surfaces,
  and post-processing
  rather than polygon detail or photoreal PBR
- modular enough to support buildings that grow floor by floor
- rich at street level, with coherent roads, curbs, storefronts, and props
- dense around the active block while using simpler background city shells
- consistent across buildings, vehicles, people, foliage, signage, and interiors

## Unity Structure

After creating the Unity project in Unity Hub, use the canonical folder structure in `UNITY_FOLDER_STRUCTURE.md`.

Run:

```bash
./scripts/scaffold-unity-folders.sh ./UnityProject
```

## Project Guardrail

Before major design, code, asset, or architecture decisions, read `GUARDRAIL.md`.

## Project Records

- `DEVELOPMENT_LOG.md` records completed work, controls, verification state, and known limitations.
- `BUGS.md` records reproduced defects, root causes, attempted fixes, and resolutions.
- `BUILD_PLAN.md` defines milestone order and current progress.
- `TECHNICAL_DECISIONS.md` records agreed technology choices.
- `ART_DIRECTION.md` defines the approved visual target and reference set.
- `PERFORMANCE_GUIDELINES.md` defines the profiling and optimization approach.
- `INITIAL_GAMEPLAY_REVIEW.md` compares the current city with GTA-style open-world design and ranks the next gameplay improvements.
- `LEGACY_FEATURE_PARITY.md` tracks which old-project capabilities were restored, replaced, or deliberately deferred.

## Third-Party City Art

The central-downtown visual test uses the free CC0 Standard edition of
[Quaternius' Downtown City MegaKit](https://quaternius.com/packs/downtowncitymegakit.html).
The exact intake, optimization, placement constraints, and verification state
are recorded in `DEVELOPMENT_LOG.md` and beside the imported files in
`Assets/ThirdParty/Quaternius/DowntownCityMegaKitStandard/SOURCE.md`.

The stylized sandbox uses ITHappy Cartoon City Free and KayKit city assets for
the downtown family. Its outskirts use a curated 9.9 MB intake of the CC0
[Quaternius Ultimate Stylized Nature pack](https://quaternius.com/packs/ultimatestylizednature.html):
20 tree variants, 6 bushes, 5 rocks, 3 grass clumps, and 8 flower/plant accents.
Raw sources stay under `Assets/ThirdParty`; project code references only the
normalized wrappers, URP materials, and `CityVisualSet` catalog under
`Assets/_Project`.
