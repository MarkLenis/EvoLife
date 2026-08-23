# EvoLife — Final Recommended Ecosystem Scene Plan

## Purpose

This document defines the recommended implementation plan for the main **EvoLife ecosystem presentation scene**.

It combines the strongest ideas from the three scene-design proposals:

- the scientific rigor and experiment-aware geometry of Plan 2,
- the practical presentation structure and growth-oriented demo flow of Plan 1,
- the implementation restraint and clean Unity separation of Plan 3.

This is a **planning document**, not a coding task.

The final scene should feel like a **stylized ecological research diorama** rather than a game arena. It must remain easy for locally sensing agents using direct locomotion, while making ecological behavior visually understandable during a university demonstration.

---

# 1. Design Goals

The scene should make the following behaviors easy to observe:

- herbivores searching for food and water,
- herbivore clustering and gradual dispersal,
- predators approaching and pursuing prey,
- feeding and drinking competition,
- reproduction and multi-generation spread,
- population movement after environmental events,
- drought and resource-scarcity effects,
- recovery after ecological disruption,
- differences between PPO and scripted policies,
- trait-driven population changes over multiple generations.

The environment should be **geographically interesting but mechanically simple**.

The viewer should be able to understand the world from an overview camera without opening debug tools.

---

# 2. World Scale

## Recommended playable area

Use a playable ecosystem approximately:

- **140–150 Unity units across**
- target playable radius: **70–75 units**
- visual/background extent: approximately **90–100 units radius**

This is large enough for meaningful migration and population spread, but still compact enough for a useful overview camera.

## Movement surface

Creature locomotion should remain effectively planar.

Recommended setup:

```text
Creature movement plane:
Y ≈ 0

GroundPhysics
└── one simple BoxCollider
```

Visual terrain should be separate from the collision surface.

Use visual-only:

- shallow ground variation,
- hills,
- berms,
- biome blending,
- pond meshes,
- rocks,
- vegetation,
- outer landscape.

Do **not** require agents to navigate real elevation changes.

## Avoid

Do not use:

- MeshCollider terrain,
- steep slopes,
- cliffs,
- deep rivers,
- bridges,
- terrain holes,
- narrow corridors,
- dense blocking forests,
- mazes,
- caves,
- stairs,
- obstacle layouts requiring NavMesh.

---

# 3. Overall Landscape Composition

Use an **asymmetric natural basin**.

The world should not look like four biome quadrants or four circles.

Recommended macro layout:

```text
                         NORTH

              FOREST / WOODED RIDGE
          ███████████████████████
       ███████              ███████
              \            /
               \          /
                GRASSLAND
          =====================
       ===========================

 WETLAND                            ROCKY / DRY
 ~~~~~~~~~                         △ △ △ △ △
 ~ ponds ~~       grassland       △ dry shelf △
 ~~~~~~~~~                         △ △ △ △

                         SOUTH
```

Actual boundaries should be irregular.

Recommended biome proportions:

- **Grassland:** 50–55%
- **Forest:** 20–22%
- **Wetland:** 13–15%
- **Rocky / dry:** 12–15%

The central grassland should remain the largest and most readable area.

---

# 4. Biome Layout

## 4.1 Grassland

The central grassland is the primary ecological stage.

Purpose:

- feeding,
- herd movement,
- reproduction,
- predator chases,
- crossing between biomes,
- easiest area to observe from the overview camera.

Keep it mostly open.

Use:

- sparse decorative grass,
- occasional shrubs,
- occasional flowers,
- scattered low rocks,
- clearly visible edible plants.

Do not overdecorate.

Decorative grass should have **no collider**.

---

## 4.2 Forest

Place the forest mainly toward the **north / northwest**.

Use several overlapping logical lobes rather than one perfect circle.

The visual forest should form an irregular crescent around part of the grassland.

Purpose:

- higher-resource region,
- forest-edge feeding,
- predator staging area,
- visual refuge,
- migration destination,
- strong biome contrast.

The forest must not become a maze.

Recommended presentation:

- clustered trees,
- visible clearings,
- denser core,
- sparse edge trees,
- open routes through the biome.

Most trees should be decorative and non-colliding.

If tree colliders are needed, use them only on a few major landmarks.

---

## 4.3 Wetland

Place the wetland toward the **southwest / west**.

The wetland should be an irregular floodplain rather than one large lake.

Use approximately:

- 2–3 visible ponds,
- wet ground,
- reeds,
- darker vegetation,
- shallow water visuals,
- open wet-meadow transition areas.

Water should remain mechanically walkable unless the simulation explicitly supports water avoidance.

Do not create a river dividing the world.

---

## 4.4 Rocky / Dry Region

Place the rocky/dry biome toward the **south / southeast**.

Use:

- sparse edible plants,
- dry grass,
- exposed soil,
- small rock clusters,
- 2–3 larger visual rock landmarks,
- slightly warmer/drier palette.

This area should communicate scarcity.

It should still remain fully traversable.

No cliffs or rock mazes.

---

# 5. Transition Zones

Biome edges should blend visually rather than appear as hard rings.

Recommended transition widths:

- **Forest → grassland:** 8–14 m
- **Wetland → grassland:** 8–12 m
- **Rocky → grassland:** 10–15 m

Transitions should use:

- changing vegetation density,
- ground color blending,
- scattered biome-specific props,
- gradually changing food density.

Do **not** introduce additional gameplay biome types unless already supported.

Logical biome representation can remain simple while presentation becomes irregular.

---

# 6. Movement and Ecological Corridors

The world should contain broad open corridors created by **resource placement and sparse decoration**, not walls.

Recommended minimum corridor width:

- never below approximately **12 m**
- major corridors should be around **16–22 m**

Recommended corridors:

## Central Run

A wide route through the main grassland.

Purpose:

- predator pursuit,
- herd movement,
- cross-map travel,
- high camera readability.

## Forest-Edge Lane

Runs along the grassland/forest boundary.

Purpose:

- high-value feeding,
- predator encounters,
- movement between open grass and forest resources.

## Southern Arc

Connects wetland, grassland and rocky terrain.

Purpose:

- drought migration,
- movement toward secondary water,
- pressure between resource-rich and resource-poor regions.

Corridors should remain obvious from the overview camera.

---

# 7. Food Distribution

Target approximately:

- **320–360 edible PlantResource instances**

Do not scatter food uniformly.

Use approximately:

- **15–20 major food patches**
- plus lower-density background plants.

Suggested distribution:

- grassland: highest total plant count,
- forest: high-density glades,
- wetland: moderate plants around margins,
- rocky: sparse food.

Example approximate split:

- Grassland: 50–55%
- Forest: 25–30%
- Wetland: 10–15%
- Rocky: 5–8%

The exact balance should be validated through simulation rather than treated as final biological tuning.

## Important presentation rule

Actual edible plants must be visually distinct from decoration.

Edible plants should be:

- larger,
- brighter,
- more recognizable,
- consistent in silhouette.

Decorative vegetation must not register as food.

---

# 8. Water Distribution

Use **6–8 authored water locations**.

This is preferable to one random wetland cluster.

Recommended layout:

- 2–3 sources in the wetland core,
- 1 wet-meadow connector,
- 1 forest-edge spring,
- 1 central/grassland watering point,
- 1 secondary source near the dry/rocky seam,
- optional additional source if water coverage proves too sparse.

Water should create movement and competition without making thirst purely a navigation lottery.

Water sites should be authored/deterministic so PPO and scripted policies experience the same world.

Visual pond size may be larger than the gameplay interaction trigger.

Use one simple trigger per actual WaterSource.

---

# 9. Founder Population Strategy

For the polished presentation scene, do **not** necessarily begin at maximum population.

Recommended default presentation start:

- **64 herbivores**
- **8 predators**

Recommended presentation caps:

- **80 herbivores**
- **12 predators**

This allows the audience to observe:

```text
founders
   ↓
mating
   ↓
births
   ↓
population growth
   ↓
new generations spreading
```

A separate full-load benchmark should start directly at 80/12 for performance testing.

---

# 10. Herbivore Spawn Clusters

Use **5–6 herbivore founder clusters** rather than one spawn disc.

Recommended total default founders:

- 64 herbivores

Possible distribution:

- central grassland: 16
- east grassland: 12
- forest-edge meadow: 12
- wet meadow: 10
- southern grassland: 8
- northern/eastern transition: 6

Cluster radii should generally be around:

- **8–12 m**

Spawn spacing should avoid overlapping colliders while still allowing several animals to begin within reproduction range.

Benefits:

- reproduction becomes possible,
- the population starts as several subgroups,
- groups can spread differently,
- one local failure does not immediately collapse the species,
- later genetic divergence becomes easier to visualize.

---

# 11. Predator Spawn Strategy

Use **3–4 predator groups**.

Recommended default:

- 8 predators

Full-load benchmark:

- 12 predators

Place predator groups around:

- forest edge,
- rocky fringe,
- wetland/grassland seam,
- outer grassland approach.

Predators should **not** spawn inside herbivore clusters.

Recommended nearest initial predator-to-herd distance:

- approximately **20–30 m**

The goal is:

- no immediate first-second slaughter,
- hunting begins soon,
- predators still need to search/approach.

---

# 12. Reproduction and Population Spread

Founder clusters should be dense enough that early reproduction is possible.

Offspring should then naturally spread through:

- forage patches,
- water sites,
- grassland corridors,
- forest edges.

Do not make starting population equal to the cap in the default presentation scene.

The presentation should visibly demonstrate population growth.

Any change to biological parameters such as:

- mate range,
- reproduction threshold,
- reproduction cost

must remain an explicit experiment/configuration change and must **not** be silently altered to fit the scene.

---

# 13. World Boundary

Use a three-layer boundary approach.

## 13.1 Ecological boundary

Near the outer rim:

- plant density falls,
- water disappears,
- landscape becomes less attractive.

This naturally encourages animals to remain in the active ecosystem.

## 13.2 Visual boundary

Outside the playable area use:

- low hills,
- sparse vegetation,
- distant ground,
- background rocks,
- subtle terrain continuation.

This prevents the world from looking like an arena.

## 13.3 Hard simulation boundary

Use one deterministic planar world-bounds rule applied equally to every creature.

Do not depend on physical perimeter walls.

The bounds system must:

- apply identically to PPO and scripted policies,
- not modify observation schema,
- not provide hidden information to one policy,
- prevent creatures permanently leaving the ecosystem.

---

# 14. Creature Physics and Layers

Use simple creature physics.

Recommended creature root:

```text
CreatureRoot
├── CreatureIdentity
├── CreatureVitals
├── CreatureGenome
├── CreatureBrain
├── Movement / interaction components
├── CapsuleCollider
├── kinematic Rigidbody
└── Visual
    ├── Body
    ├── Head
    ├── Tail
    └── other visual-only children
```

Recommended Rigidbody configuration:

- `isKinematic = true`
- `useGravity = false`
- movement constrained to planar simulation
- simple collision mode
- interpolation if useful

Use explicit Unity layers such as:

```text
Creature
ResourceNode
WorldStatic
Decor
```

Creature proximity sensing should query only the relevant creature layer.

Decorative objects should not pollute AI physics queries.

---

# 15. Presentation Prefab Rules

Keep simulation and presentation separated.

Base creature prefab:

- simulation,
- AI,
- collider,
- Rigidbody,
- world-bounds behavior.

Demo/presentation variant:

- visual mesh,
- materials,
- phenotype visuals,
- presentation-only components.

The same principle applies to plants and water.

Do not duplicate gameplay logic in presentation variants.

---

# 16. Creature Visual Readability

Herbivores and predators must be distinguishable by silhouette.

## Herbivore

Suggested visual characteristics:

- compact/taller body,
- clear ears/head,
- shorter tail,
- warm tan / light brown.

## Predator

Suggested visual characteristics:

- lower/longer body,
- pointed head,
- longer tail,
- darker brown / rust / charcoal.

Do not rely only on color.

Facing direction must be visually obvious.

---

# 17. Genetics Visualization

The `body_size` trait may influence presentation scale, but only through a visual child.

Recommended visual scale range:

- approximately **0.80x–1.25x**

Avoid scaling the simulation root unless collider/physics effects are intentionally part of the biological model.

Visual evolution should never silently alter sensing fairness.

---

# 18. Scene Hierarchy

Recommended hierarchy:

```text
EvoLifeEcosystem
│
├── SimulationSystems
│   ├── SimulationClock
│   ├── SimulationRunner
│   ├── PopulationTracker
│   ├── CreatureLifecycleHub
│   ├── CreatureSpawner
│   ├── ReproductionSystem
│   ├── EcosystemManager
│   └── ExperimentOrchestrator
│
├── Environment
│   ├── ResourceRegistry
│   ├── ResourceManager
│   ├── DayNightManager
│   ├── EnvironmentalEventManager
│   └── RuntimeResources
│
├── RuntimeCreatures
│   ├── Herbivores
│   └── Predators
│
├── WorldPhysics
│   └── GroundCollider
│
├── Presentation
│   ├── BiomeGround
│   ├── ForestDecor
│   ├── WetlandDecor
│   ├── RockyDecor
│   ├── GrasslandDecor
│   ├── Landmarks
│   ├── Background
│   ├── Lighting
│   └── EventVisuals
│
├── PresentationAnchors
│   ├── CameraAnchor_Ecology
│   ├── CameraAnchor_WorldLayout
│   ├── CameraAnchor_Forest
│   ├── CameraAnchor_Wetland
│   └── CameraAnchor_Rocky
│
└── IntegrationHooks
    └── Agent10_UI_Hook
```

Exact object names may follow the existing architecture.

Do not move simulation ownership merely for visual organization.

---

# 19. Camera Plan

Use at least two important camera anchors.

## Ecology View

Default presentation view.

Purpose:

- individual creatures still readable,
- predator/herbivore silhouettes visible,
- majority of active ecosystem in frame.

## World Layout View

Higher overview.

Purpose:

- show full biome geography,
- resource distribution,
- population distribution,
- event effects.

Do not force one camera altitude to solve both jobs.

Agent 10 remains responsible for actual camera controls.

Agent 11 should only provide good anchor Transforms and scene composition.

---

# 20. Rendering and Performance Rules

The AI simulation has priority over visual complexity.

Use:

- one directional light,
- shared materials,
- GPU instancing where appropriate,
- `MaterialPropertyBlock` instead of unique runtime materials,
- no decorative rigidbodies,
- no decorative MeshColliders,
- shadows only on important objects,
- no per-object Update for static decoration,
- limited particles,
- no expensive realtime reflections,
- restrained transparency.

Suggested rough visual counts:

- ~320–360 plants,
- ~80–90 active creatures at high load,
- ~6–8 water sources,
- moderate tree clusters,
- moderate rock clusters.

Profile before doing major simulation compromises.

---

# 21. Training Scene Separation

The polished ecosystem scene must **not** be the default ML-Agents training environment.

Maintain a lightweight training scene.

Training should reuse:

- same action schema,
- same observation schema,
- same creature behavior,
- same biology,
- same genetics,
- same interactions,
- same reproduction path,
- same logical environment concepts.

Training should remove:

- decorative terrain,
- trees/rocks,
- event VFX,
- presentation lighting,
- UI,
- unnecessary cameras.

Where practical, training and demo should share the same **logical world layout/configuration** while presentation is removed.

---

# 22. Determinism

Use separate deterministic seed streams for:

- founder genomes,
- founder positions,
- plant placement,
- reproduction,
- resource placement,
- environmental systems,
- scripted wandering.

Changing one system should not unintentionally reshuffle another.

Authored water positions should remain identical between PPO and scripted evaluation runs.

Same experiment seed should produce the same relevant starting world for both policies.

---

# 23. Required Correctness Checks Before PPO Training

Before final PPO training, verify the following.

## Creature sensing

Dense plant/resource triggers must not fill creature-sensing buffers and hide predators/prey.

Use appropriate LayerMask filtering.

## Rigidbody movement

Moving creatures should use the intended Rigidbody/movement path rather than repeatedly moving collider-only objects as static colliders.

## Water distribution

Water placement must not accidentally put all sources in the same wetland zone.

## World bounds

Creatures must not be able to permanently walk out of the playable ecosystem.

## Plant placement

Overlapping biome lobes must not unintentionally multiply plant density.

One final plant position should correspond to its resolved logical biome/resource rules.

---

# 24. Validation

## EditMode / deterministic tests

Verify:

- same seed → same founder positions,
- same seed → same plant layout,
- same seed → same water layout,
- changing one seed stream does not alter unrelated systems,
- biome proportions are within reasonable tolerance,
- spawn clusters sum to expected populations,
- predators do not start inside herbivore groups,
- all founders/resources remain inside bounds,
- no duplicate plant placement from overlapping biome zones,
- observation schema remains 31,
- action contract remains 3 continuous + discrete branch size 6.

## PlayMode checks

Verify:

- default presentation starts around 64/8,
- population can grow through reproduction,
- benchmark configuration can spawn 80/12,
- no obvious collider overlap explosion,
- creatures can move through every biome,
- predators still sense prey near dense plant patches,
- no decorative object traps creatures,
- world bounds work under sustained sprint,
- no duplicate managers/cameras/resources.

## Manual visual checks

From overview:

- all four biomes are readable,
- no biome looks like a perfect circle,
- world does not look like four quadrants,
- forest is visually forested but mechanically open,
- wetland looks like a wetland,
- rocky zone looks intentionally dry/scarce,
- food patches are visible,
- water sites are visible,
- herbivore/predator silhouettes are distinguishable,
- central grassland remains readable,
- outer boundary does not look like an arena wall.

---

# 25. Performance Validation

Profile locally at full presentation load:

- 80 herbivores,
- 12 predators,
- full plant population,
- normal resource systems,
- presentation visuals enabled,
- debug overlays disabled.

Record:

- CPU frame time,
- physics time,
- rendering time,
- GC allocations,
- fixed timestep behavior,
- memory usage.

Do not claim a performance target until measured.

Optimize:

1. decorative rendering,
2. shadows,
3. material usage,
4. unnecessary allocations,
5. query filtering,

before reducing scientific population/resource scale.

---

# 26. Recommended Implementation Order

Implement in this order:

1. Finalize canonical playable world size and bounds.
2. Create irregular logical biome lobes.
3. Create clean biome visual mesh/presentation.
4. Implement authored deterministic water locations.
5. Implement deterministic food patches.
6. Add founder spawn clusters.
7. Verify creature LayerMask sensing.
8. Verify Rigidbody/movement setup.
9. Create world-bounds handling.
10. Build forest/wetland/rocky/grassland decor.
11. Add creature presentation variants.
12. Add camera anchors.
13. Integrate Agent 10 UI/camera.
14. Add day/night and event visuals.
15. Run 64/8 presentation smoke test.
16. Run 80/12 full-load benchmark.
17. Fix correctness/performance issues.
18. Only then begin serious PPO training/evaluation.

---

# 27. Final Scene Identity

The intended result is:

> A large, asymmetric, stylized ecological basin with an open central grassland, a wooded northern ridge, a shallow southwest wetland and a dry southeast shelf. Food exists in visible patches, water exists at several deterministic sites, herbivores begin in several founder herds, and predators begin around the ecosystem edges rather than inside prey groups. The physical movement surface remains simple and planar while presentation creates the illusion of natural terrain. The geography itself creates feeding, drinking, hunting, reproduction and migration pressures without requiring NavMesh or giving the agents hidden global information.

If a design decision makes the world prettier but makes AI behavior harder to interpret, debug, reproduce or compare scientifically, choose the more readable and reproducible design.
