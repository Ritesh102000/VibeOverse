# Art Direction

Status: **Fall Guys-inspired stylized direction approved 2026-07-14;
city-wide pass implemented 2026-07-15; dimensional outskirts pass implemented
2026-07-16**

This direction replaces the earlier AA-realistic target approved 2026-07-13.
The nine images under `References/VisualTarget` remain useful for city
composition, density, block scale, and gameplay framing, but they are no
longer the rendering-quality benchmark. Do not steer the project back toward
photorealism based on them.

## Target

Build a bold, saturated toy-city whose strongest quality reference is Fall
Guys: rounded forms, simple color blocking, soft material response, highly
readable silhouettes, and personality in locomotion. This is a reference for clarity,
finish, and energy, not a license to reproduce Fall Guys characters,
costumes, faceplates, obstacle-course branding, or level designs.

The target city should feel like a bright, functioning contemporary coastal
district rendered as a stylized world:

- dense mid-rise mixed-use blocks around a recognizable operations tower
- a civic plaza and visible construction site that communicate project growth
- readable roads, parking, intersections, crosswalks, signals, curbs,
  markings, and oversized street furniture with broad saturated surfaces
- active sidewalks with simplified storefronts, rounded pedestrians,
  stylized trees, seating, and large graphic signage
- toy-like modern vehicles with softened proportions, chunky wheels, and
  simple punchy paint and glass response
- enterable hero buildings with lobbies, elevators, floors, rooms, and tools
- consistent project branding across signs and screens
- bright studio-like daylight, soft readable shadows, and a coherent
  gradient-lit palette

## Character Direction

- Player and hero characters are short, rounded, soft-bodied mascot figures
  with compact limbs, simple faces, broad color areas, and instantly readable
  silhouettes. Preserve enough anatomical structure for a Unity Humanoid rig.
- Walking, jogging, and running may use a restrained vertical bounce,
  side-to-side weight shift, readable lean, and a short settle when stopping.
  Keep the effect subtle enough that navigation and interaction remain precise.
- Idle, conversation, tool use, driving, sitting, and other interactions stay
  planted and controlled. Do not add constant whole-body bobbing, universal
  squash-and-stretch, or automatic stumbling; stumble/recovery belongs only to
  explicit gameplay reactions.
- The designs must be original. Do not use, download, trace, or closely
  imitate Fall Guys beans, their oval faceplates, costumes, proportions, or
  any other licensed mascot. Fan-made models of licensed characters are
  prohibited regardless of source.
- Crowd pedestrians must use the same rounded mascot design system as hero
  characters. Generic anime chibi packs and realistic humans are not the
  target unless substantially redesigned.
- All characters remain Unity Humanoid-rigged so the existing
  `CharacterAnimationBuilder` controllers retarget without new behavior code.

## Rendering Direction

Most of the perceived quality upgrade comes from silhouette, motion, shading,
and color rather than polygon counts:

- soft gradient lighting without comic-book ink outlines
- saturated, art-directed color blocks with restrained material variety
- matte plastic, soft rubber, painted metal, and simplified glass rather than
  realistic weathering or noisy surface detail
- SSAO/contact shadows, ACES tonemapping, restrained bloom, and color grading
  via URP volumes
- clean tiling surfaces and controlled roughness instead of photoreal PBR
- stylized water (toon depth color, foam edges) at the coastal boundary
- rounded bevels and weighted normals on hero assets; low-poly geometry stays
  acceptable when silhouettes and shading carry it

## Landscape Direction

The city must not sit inside an empty, uniformly colored plane. Landscape
quality comes from several coordinated depth layers:

- rolling terrain geometry and low landscaped berms near the city edge
- a readable greenbelt made from grouped groves with open sightline gaps
- trees, shrubs, rocks, grass clumps, flowers, and plants at distinct scales
- biome color variation, exposed-soil patches, slope rock, and river sand
- small shader-normal breakup under the mesh cover, not noisy photoreal detail
- restrained wind on foliage only; trunks, rocks, buildings, and props stay
  planted

Current primary outskirts source: the CC0 Quaternius Ultimate Stylized Nature
pack, curated behind project-owned URP materials and normalized prefab wrappers.
KayKit Forest Nature remains a fallback/support source. Preserve roads,
interactions, and world logic when either visual family is replaced.

## Project Metaphor

The central construction site is the strongest reference for the core game
idea. A software project can begin as a site, gain a structural frame, add
floors as major systems emerge, and become an operating building as the
project stabilizes.

Use this hierarchy:

- city: workspace or organization
- building: project or repository
- floor: major semantic subsystem
- room: feature or module
- workstation or display: file, tool, terminal, or agent task

Do not create one floor per filesystem directory. Floors must remain a
readable summary of the project architecture.

## Visual Priorities

1. Prove the style first: one comparison block with a candidate rounded
   cartoon city kit, an original Humanoid-rigged mascot character, and the
   soft stylized shading pass beside the current Quaternius block.
2. Apply the stylized shader, post-processing, bevel/normal, and palette pass
   globally; judge
   which existing assets (Kenney vehicles, baked trees, Quaternius kit)
   survive the pass before replacing them.
3. Establish coherent scale, clean ground colors, curbs, road markings, and
   building frontage before increasing map size.
4. Build one recognizable project building with an exterior, lobby, elevator,
   and three reusable floor modules in the stylized language.
5. Add believable traffic, pedestrians, parked vehicles, foliage, and
   storefront activity at densities the gameplay systems can support.
6. Use lower-detail shells and simpler materials outside the active block.
7. Validate day, sunset, and night readability before propagating the art
   set across the district.

## Production Boundaries

- The `References/VisualTarget` images are composition and layout references
  only. Do not ship them, and do not treat their photoreal rendering as the
  target.
- Replace any generated or pack-supplied branding, wording, and license
  plates with project-owned identity.
- Do not use licensed characters, recognizable manufacturer logos, or exact
  production vehicle designs.
- Keep third-party art behind project-owned wrappers (`CityVisualSet`,
  visual prefabs, builder assets) so packs can be replaced without rewriting
  traffic, interaction, or building logic.
- Paid assets are eligible. Purchase and import only after a focused
  comparison scene confirms style fit, Unity 6 URP compatibility, modularity,
  and required coverage. Current primary candidates: ITHappy Cartoon City
  (free tier first, full pack after evaluation), Stylized Water 2, rounded
  mascot base meshes made in Blender or generated as original concepts, and
  custom Humanoid rigging. Any generated model requires topology, silhouette,
  rig, and license review before production use.

## City Asset Shortlist

Use packs as editable construction material, not as the final art direction.
Every selected pack still receives project-owned materials, palette, signage,
colliders, prefabs, and Blender adjustments where silhouettes need rounding.

1. [ITHappy Cartoon City Free](https://ithappystudios.com/free/cartoon-city-free)
   is the first style test. It provides modern curved buildings, roads,
   vehicles, vegetation, and street props at no cost. The full ITHappy pack is
   deferred because it is expensive and its buildings currently lack interiors.
2. [KayKit City Builder Bits](https://kaylousberg.itch.io/city-builder-bits)
   is the second free comparison source. Use it for background buildings,
   parks, and rapid Blender modification; its optional source tier includes
   `.blend` files.
3. [Synty POLYGON City](https://syntystore.com/products/polygon-city-pack) is
   the preferred low-cost modular foundation if its office, apartment, road,
   storefront, park, vehicle, and prop coverage passes the comparison. Its
   angular geometry needs a rounded bevel, weighted-normal, and material pass.
4. [Synty POLYGON Construction](https://syntystore.com/products/polygon-construction-pack)
   is the preferred expansion for the central project-growth site because it
   includes modular structures, tools, and construction vehicles in the same
   visual family as POLYGON City.
5. [Synty POLYGON Heist](https://syntystore.com/products/polygon-heist-pack/)
   is an optional interior donor for modular offices, an atrium, walls, doors,
   furniture, and multiple floors. Exclude its weapons and crime theming from
   the project identity.
6. [Synty POLYGON Palm City](https://syntystore.com/products/polygon-palm-city)
   has the closest complete coastal-city coverage, but it is a later purchase
   only. Its scale, cost, and unproven project-specific performance make it
   inappropriate for the first style proof.

Do not combine all of these packs. Test the two free sources first, then choose
one primary visual family. Mixing packs is allowed only after shared materials,
proportions, bevel language, and signage make the result read as one world.

## Character Asset Shortlist

The current city comparison scene uses ITHappy Cartoon City Free with KayKit
supporting assets. Character selection must preserve the approved rounded
mascot direction while remaining compatible with the existing Humanoid
animation and interaction systems.

1. [ITHappy Funny Characters](https://ithappystudios.com/characters/funny-characters/)
   is the preferred paid prototype set. It is from the city pack's publisher,
   supports Unity 6 and URP, uses Humanoid rigs, includes ready-made variants,
   and offers one shared atlas workflow. Use restrained urban outfits and
   project-owned colors; exclude novelty food costumes and any silhouette that
   resembles another game's mascot.
2. ITHappy Creative Characters Free was tested and rejected on 2026-07-15. Its
   target Avatar required an external production-quality motion set, and the
   initial retarget source caused the player and NPC visuals to disappear. The
   package and generated integration assets were removed; do not use it as the
   next character baseline.
3. [ITHappy Cute Characters](https://ithappystudios.com/characters/cute-characters/)
   is not the preferred primary set. It is polished and compatible but its
   oversized human heads push the project toward generic chibi styling.
4. [ITHappy City Characters](https://ithappystudios.com/characters/city-characters/)
   is the closest literal match to the full Cartoon City package and provides
   strong urban animation coverage, but its conventional human proportions do
   not match the approved mascot direction. Reconsider it only if the project
   deliberately returns to human pedestrians.

For the vertical slice, build one clean hero variant and 12-20 NPC variants
from the same base family. Give NPCs role-readable outfits such as developer,
designer, operator, courier, maintenance worker, shop staff, and security.
The final hero should receive original Blender silhouette, face, outfit, and
branding changes so the product owns its recognizable character identity.

Humanoid compatibility does not make this a path-only asset swap. The current
builders expect animation clips embedded in each Quaternius model. After the
selected pack is imported, add a project-owned character catalog and shared
retargeted Animator controllers rather than editing third-party prefabs or
hardcoding another vendor folder into gameplay code.

Current interim implementation: the stylized sandbox uses project-owned
wrappers around 19 retained Quaternius character sources (one player source and
18 NPC variants), with separate prefabs/controllers and matte URP materials.
This proves spawning, locomotion, interaction scale, and crowd variety only. It
does not replace the rounded mascot requirement or approve Quaternius as the
final character family.

## Reference Index

Layout, density, and framing use only — not rendering style:

| Reference | Primary use |
| --- | --- |
| [01 - City district aerial](References/VisualTarget/01_city_district_aerial.jpg) | Overall density, district hierarchy, coastline, skyline, and construction site |
| [02 - City district plan](References/VisualTarget/02_city_district_plan.jpg) | Block scale, intersections, plaza circulation, parking, and active-site footprint |
| [03 - Operations tower street](References/VisualTarget/03_operations_tower_street.jpg) | Gameplay-scale road width, tower landmark, traffic, crossings, and pedestrian density |
| [04 - Plaza construction](References/VisualTarget/04_plaza_construction.jpg) | Project growth metaphor, civic plaza, service access, and visual storytelling |
| [05 - Vehicle material quality](References/VisualTarget/05_vehicle_material_quality.jpg) | Vehicle proportion and road composition only; material response is superseded by the stylized direction |
| [06 - Storefront street detail](References/VisualTarget/06_storefront_street_detail.jpg) | Human-scale facade rhythm, entrance readability, props, and signage placement |
| [07 - Retail interior](References/VisualTarget/07_retail_interior.jpg) | Enterable interior layout, fixture rhythm, and street connection |
| [08 - Mixed-use residential](References/VisualTarget/08_mixed_use_residential.jpg) | Repeated floor language, balconies, ground-floor activity, and facade variation |
| [09 - Gameplay street view](References/VisualTarget/09_gameplay_street_view.jpg) | Third-person camera composition, interaction prompt, objective UI, minimap, and scene density |

## Acceptance Test

The first art vertical slice is successful when a third-person screenshot
from the prototype communicates the same hierarchy as reference 09 in the
stylized language: a readable rounded player mascot, an obvious enterable
destination, clean saturated ground and curb surfaces, coherent toy-like
traffic and pedestrians, a landmark project building, soft gradient shading
and contact shadows, and restrained gameplay UI. Model detail stays low-poly;
motion, shading, palette, and silhouettes carry the quality.
