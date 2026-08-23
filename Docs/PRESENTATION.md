# Presentation

Stylized desktop demo visuals for EvoLife. Simulation, AI, biology, genetics, reproduction, analytics, and experiment lifecycle stay in their owning modules. This layer only reads those contracts and draws the world.

Related: [PERFORMANCE.md](PERFORMANCE.md), [ENVIRONMENT.md](ENVIRONMENT.md), [ENVIRONMENT_EVENTS.md](ENVIRONMENT_EVENTS.md), [ARCHITECTURE.md](ARCHITECTURE.md), [AGENT_BOUNDARIES.md](AGENT_BOUNDARIES.md).

## Scenes

| Scene | Purpose |
|-------|---------|
| `Assets/EvoLife/Scenes/EvoLifeDemo.unity` | Presentation / demo world. Stylized biomes, creature/resource visuals, optional lighting and event cues. |
| `Assets/EvoLife/Scenes/Bootstrap.unity` | Lightweight bootstrap / training-oriented placeholder. Do **not** treat it as the demo, and do not load presentation effects into ML-Agents training by default. |

`EvoLifeDemo` is **not** the default ML-Agents training environment. Train in a minimal scene (Bootstrap or a dedicated training scene). Demo numbers are not experiment results.

## Guided professor showcase

The demo starts with a five-chapter, 5–8 minute guided view: ecosystem overview, animal decisions, lineage variation, wildfire/recovery experiment, and a run summary. It uses the live simulation and only changes camera, selection, speed, and existing event commands. **Sandbox** restores the complete ecosystem lab and manual camera immediately.

Demo navigation polish is intentionally presentation-only. `PresentationDemoBootstrap` enables obstacle sweep-and-slide, soft animal separation, and deterministic prey escape-route assistance after policy output. Training scenes keep these options disabled, and the ML-Agents observation/action schemas are unchanged.

## What the demo communicates

- Ecosystem extent: playable radius `EcosystemWorldLayout.PlayableRadius` (72), visual extent ~95
- Resource locations: edible plant patches plus 7 authored `WaterSource` sites
- Biome differences: irregular grassland basin, northern forest lobes, southwest wetland, southeast rocky shelf
- Herbivore vs predator: low-poly deer and wolf silhouettes, facing the creature root's +Z
- Population motion: existing `PlanarMoveActionExecutor` locomotion (no second controller)

Default demo spawn counts (editable on `PresentationDemoBootstrap`): **64 herbivores**, **8 predators**. Caps are 80 / 12. Enable `fullLoadBenchmark` to start at 80 / 12. These are presentation defaults, not proven performance ceilings.

## Biome visual mapping

Logical zones are Environment-owned (`EcosystemWorldLayout` lobes, first containing zone wins, else grassland). Visual meshes are irregular blobs, not four circles:

| Biome | Placement | Visual |
|-------|-----------|--------|
| Forest | north / northwest lobes around `ForestCenter` | dark green blob + decorative trees (not food) |
| Wetland | southwest floodplain around `WetlandCenter` | teal blob; drinkable ponds from authored `WaterSource` |
| Rocky | south / southeast shelf around `RockyCenter` | tan blob + rock landmarks |
| Grassland | default leftover | light green noisy disc under the others |

Specialized lobes are listed **before** grassland default so `BiomeMap.ResolveKind` still prefers forest/wetland/rocky. Regen, density, and temperature use existing `BiomeMap.Default*` values. Shaders never own biome logic.

## Creature prefab hierarchy

```
Creature root          simulation + AI + collider live here
├─ CreatureIdentity
├─ CreatureVitals
├─ CreatureGenome
├─ CreatureCapabilityMotor
├─ CreatureBrain
├─ PlanarMoveActionExecutor
├─ EvoLifeCreatureAgent
├─ CreatureReproductionBridge   (also added at spawn if missing)
├─ CapsuleCollider              primitive, not MeshCollider
├─ Rigidbody (kinematic)        so OverlapSphere sees moving colliders
├─ CreaturePresentation
├─ PhenotypeVisual
└─ Visual/                      meshes only; scaled by body_size
   └─ ImportedModel/            generated prefab wrapper; presentation only
      └─ Quaternius deer/wolf model + Animator (root motion disabled)
```

`CreaturePresentationFactory` builds this at runtime for the demo. Checked-in prefabs under `Assets/EvoLife/Prefabs/Creatures/` are the same contract for manual assignment.

Do not put locomotion or vitals on visual children. Swap meshes under `Visual/` without touching the root.
If the generated catalog is unavailable, `CreaturePresentation` falls back to the
original primitive silhouettes so simulation scenes remain functional.

## Imported presentation assets

Licensed source FBX files live under `Assets/EvoLife/ThirdParty/Quaternius/`.
EvoLife-owned normalized prefab wrappers, controllers, and the runtime catalog are
generated with:

```bash
Unity.exe -batchmode -nographics -projectPath <repo> -executeMethod EvoLife.EditorTools.PresentationAssetCli.ApplyAssets -quit
```

The generated catalog is loaded only by Presentation code. Decorative instances
are collider-free and use shared, instanced material variants generated under
`Assets/EvoLife/Materials/Imported/`. These variants preserve the source palette
with the light-independent, faceted `EvoLife/StylizedImported` shader, so animals
and decor remain readable throughout the day/night cycle without losing their
low-poly form or requiring per-object materials. See
[THIRD_PARTY_ASSETS.md](THIRD_PARTY_ASSETS.md).

### Phenotype visuals

- `body_size` scales **only** the `Visual` child via `PhenotypeVisualScale` (clamped to `[0.80, 1.25]`).
- Root collider, motor speeds, and sensing range are **not** changed. Body size is visual-only.
- Optional generation tint (disabled by default) lightens materials with `MaterialPropertyBlock`; it has no gameplay effect.
- Aggression is not visualized as a combat stat.

## Plant / water prefabs

| Prefab | Runtime | Collider |
|--------|---------|----------|
| `Prefabs/Environment/Plant.prefab` | `PlantResource` + `PlantPresentation` | trigger `SphereCollider` |
| `Prefabs/Environment/WaterSource.prefab` | `WaterSource` + `WaterPresentation` | trigger `SphereCollider` |

`ResourceManager` still owns placement and regen. If no prefab is assigned it creates empty nodes; `PresentationWorldBuilder` then attaches presentation components.

- Plants stay in place when depleted. Foliage scale/tint shows remaining / capacity.
- Regenerated plants are the same GameObjects.
- Water is a flat stylized disc. It does not replace drinking (`IResourceNode.TryConsume`).
- Visual mesh colliders are stripped so plants/water do not block movement.

Selection raycasts against plant/water triggers should use `QueryTriggerInteraction.Collide` (Agent 10).

## Day / night lighting

`DayNightManager` remains the simulation-time authority. `DayNightLightingPresenter` implements `IDayNightLightingHook`:

- rotates the directional light from `NormalizedTimeOfDay`
- eases intensity / sun color
- optionally sets flat ambient

Biology does not read Unity lighting. Training scenes can omit the presenter.

## Event visuals

`EnvironmentalEventVisualAdapter` **subscribes** to `EnvironmentalEventManager.EventStarted` / `EventEnded` and reads `HasActiveEvent`. It must not call `Trigger`, `DepletePlants`, `BoostPlantAvailability`, or creature ports.

| Event | Presentation cue |
|-------|------------------|
| Drought | drier ground (`SetLushness`) |
| Food boom | slightly lusher ground; plants already show extra food |
| Wildfire | cheap glow + smoke meshes |
| Heat wave | orange haze disc |
| Other kinds | no extra world mesh |

Toggle `enableEffects` off for cheap runs. Effects are presentation-only.

## ShaderGraph / materials

The project uses the **Built-in** render pipeline (no URP/HDRP in `Packages/manifest.json`). Shader Graph was **not** added, because that would force a pipeline conversion.

Instead:

- `Assets/EvoLife/Shaders/EvoLifeStylizedColor.shader` — opaque instanced color
- `Assets/EvoLife/Shaders/EvoLifeStylizedWater.shader` — transparent vertex wave, no grab-pass
- Fallback: `Unlit/Color` / `Standard` via `Shader.Find`
- Shared materials in `Assets/EvoLife/Materials/` and `PresentationMaterials` (assign `sharedMaterial`, never `renderer.material`)

Simulation remains functional if shaders fail to import.

## Integration with desktop UI

Presentation does **not** own camera controls, selection, inspector, dashboard, Canvas, event UI, or AI debug overlays.

Hooks in `EvoLifeDemo.unity`:

1. `Main Camera` / `Agent10_CameraRigHook` — attach `DesktopCameraController` + `CreatureSelectionController` on the existing camera. Do **not** add a second enabled camera. Presentation provides `CameraAnchor_Ecology` and `CameraAnchor_WorldLayout` (plus forest/wetland/rocky). Keys **1–5** snap to those anchors.
2. `Agent10_UiCanvasHook` — parent or place `DesktopDebugUi` here (runtime Canvas).
3. Wire HUD/inspector to existing `SimulationClock`, `PopulationTracker`, `EcosystemManager`, `EnvironmentalEventManager`. See [UI_DEBUG.md](UI_DEBUG.md).
4. Keep `PresentationDemoBootstrap` / world visuals. Do not duplicate `DayNightLightingPresenter` as a second sun controller.
5. One audio listener on Main Camera.

Shared files Presentation avoided so UI can own them:

- `Assets/EvoLife/Scripts/UI/` (including `SimulationHud`, camera, selection, inspector, dashboard, debug overlay)

## Manual Unity inspection

Automated tests cover component contracts, not pixels. After opening the Editor, follow [MANUAL_UNITY_VERIFICATION.md](MANUAL_UNITY_VERIFICATION.md).
