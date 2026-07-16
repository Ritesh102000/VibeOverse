# Build Plan

Current milestone: **Dynamic city-life hands-on validation and performance gate**

Progress is tracked with four states: planned, written, editor verified, and play tested. Detailed evidence lives in `DEVELOPMENT_LOG.md`.

## Phase 1: Unity Project Setup

Status: **Editor verified**

- Create Unity 6 LTS project.
- Choose 3D URP template.
- Set target platform to macOS.
- Use Mono scripting backend.
- Add Git-friendly Unity settings.
- Add initial empty scene.

## Phase 2: Controller And World Blockout

Status: **Editor verified; player and character play-tested; full-world hands-on test pending**

- Add third-person camera.
- Add capsule player controller.
- Build a 300 m x 300 m graybox city district.
- Add basic collision.
- Add simple lighting and fog.

## Phase 3: Multiplayer Prototype

Status: **Planned after the performance gate**

- Add Netcode for GameObjects.
- Spawn two players.
- Sync position, rotation, and simple animation state.
- Test host and client locally.

## Phase 4: Interactions

Status: **Core interaction play-tested; content interactions planned**

- Add interactable interface.
- Add prompt UI.
- Add 5 test objects.
- Add one simple interaction animation or emote.

## Phase 5: Vehicle Prototype

Status: **Editor verified and deterministic physics-tested; hands-on driving feel test pending**

- Add one low-poly car.
- Add enter and exit.
- Add simple arcade driving.
- Add chase camera.
- Prevent unsafe exit inside walls.
- Keep the visual wheel plane and chassis contact plane aligned.
- Make `S` brake before selecting reverse; animate wheel spin and front steering.

## Phase 6: Art Pass

Status: **First legacy-inspired pass editor verified**

- Replace graybox with modular low-poly city kit.
- Add roads, sidewalks, buildings, props, signs, and trees.
- Keep the art direction coherent and all imported visuals replaceable.

## Phase 6B: Stylized Cartoon Visual Vertical Slice

Status: **Fall Guys-inspired stylized direction approved 2026-07-14; stylized
city sandbox generated and Play Mode smoke-tested (ITHappy Cartoon City Free +
Quaternius Ultimate Stylized Nature + KayKit support + interim Quaternius
characters)**

- Use `ART_DIRECTION.md` as the visual benchmark: a saturated rounded toy-city
  with original mascot characters, soft materials, stable interactions, and a
  restrained bounce confined to walking, jogging, and running;
  Fall Guys is a quality reference, not a source for copied designs. The
  `References/VisualTarget` images inform layout and density only.
- Prove the style in one comparison block: candidate cartoon city kit,
  original Humanoid-rigged rounded mascot, and the soft stylized shading pass
  beside the current Quaternius block.
- Apply the stylized shader, post-processing, bevel/normal, and palette pass
  globally before deciding which existing assets to replace.
- Use dimensional landscape layers outside the city: rolling terrain geometry,
  a composed greenbelt, clustered trees/shrubs/rocks, and culled instanced
  grass/flowers. Do not rely on a flat green texture as the landscape solution.
- Run the no-cost comparison with ITHappy Cartoon City Free and KayKit City
  Builder Bits before purchasing a primary city family. Evaluate Synty POLYGON
  City next; add POLYGON Construction or Heist only when their required world
  coverage is scheduled.
- Keep the proven Quaternius stylized player and 18-variant crowd for the current
  prototype. ITHappy Creative Characters Free was rejected and removed after its
  animation-source requirements caused a blocking retargeting failure. Evaluate
  any future replacement in an isolated rig scene before changing the sandbox.
- Upgrade one complete block before replacing the entire district.
- Build one enterable project building with a lobby, elevator, and three reusable
  floor modules.
- Keep the existing layout, traffic, and interaction systems independent from
  the selected final art pack.

## Phase 7: Performance Review

Status: **Pending**

- Build macOS player.
- Measure frame rate, frame pacing, and loading behavior.
- Profile representative streets, traffic, crowds, and interactions.
- Profile the 76,000-placement instanced ground-cover pass, 1,650-tree/
  1,400-shrub/260-rock broad scatter, and authored east-gateway nature before
  increasing density or draw distance.
- Optimize measured bottlenecks before adding more simulation complexity.
