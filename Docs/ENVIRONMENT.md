# Environment

Environment owns world resources, logical biomes, and the simulation-time day/night cycle. It does **not** own creature biology, population counts, or AI policy.

Related: [ARCHITECTURE.md](ARCHITECTURE.md), [AGENT_BOUNDARIES.md](AGENT_BOUNDARIES.md), [ENVIRONMENT_EVENTS.md](ENVIRONMENT_EVENTS.md), [AI_ML_AGENTS.md](AI_ML_AGENTS.md), [ANALYTICS.md](ANALYTICS.md).

## Authority

```
SimulationClock / SimulationRunner ticks
        │
        ├─ DayNightManager          (sim-time cycle, optional lighting hook)
        ├─ ResourceManager          (seeded placement once, then in-place regen)
        │       ├─ PlantResource / PlantStock
        │       ├─ WaterSource / WaterStock
        │       ├─ ResourceRegistry (spatial query + census)
        │       └─ BiomeMap         (logical zones)
        └─ EnvironmentalEventManager
                ├─ IEnvironmentEffectHost     → ResourceManager
                ├─ IEnvironmentalVitalEffects → Simulation EnvironmentalCreatureBridge
                └─ IEnvironmentalPopulationCommands → CreatureSpawner / CreatureVitals.Die
```

AI reads resources through `ResourceRegistry` / `IResourceProximitySensor`. Eating and drinking still go through `IResourceNode.TryConsume` plus Creatures `ConsumeFood` / `Drink`. Environment never calls those creature APIs.

## Plants

`PlantResource` wraps `PlantStock` and implements `IResourceNode` + `ISimulationTickable`.

| Field | Meaning |
|-------|---------|
| Capacity | Maximum stored food |
| Remaining / `AvailableAmount` | Current food |
| Depleted | Remaining ≤ 0; `ResourceRegistry.FindNearest` skips it |
| Regen rate | Food per simulation second, after biome × event multipliers |
| Regen delay | Wait after depletion before refill starts |
| Spawn density | Plants per square unit, used by `ResourceManager` at placement time |

Rules:

- Plants **regenerate in place**. They are not instantiated every frame.
- `TryConsume(0)` and negative requests take nothing.
- Optional `ResourceManager` places plants once from a seed + density, then ticks existing nodes.
- Placement is deterministic for the same seed, radius, density, and biome list.

Read-only statistics: `IReadOnlyResourceCensus` (`ResourceCensus` / `ResourceManager.CaptureCensus`) exposes plant count, density, remaining food, capacity, and abundance (remaining / capacity). `ResourceManager` property getters share a per-Unity-frame cache; `CaptureCensus()` always rebuilds. See [PERFORMANCE.md](PERFORMANCE.md).

## Water

`WaterSource` wraps `WaterStock` and uses the same `IResourceNode` contract, so it is locally detectable via `ResourceRegistry.FindNearest(..., ResourceKind.Water)`.

Default: **infinite** source. Drinking does not remove the node.

Optional experiment mode: finite capacity + recharge rate. Drought can scale recharge through the event modifier stack. Infinite sources still do not disappear.

## Biomes / zones

Logical circular **lobes**, not authored terrain or NavMesh. `EcosystemWorldLayout` is the canonical presentation/eval basin (playable radius 72). Grassland is the default leftover, not a covering disc:

| `BiomeKind` | Typical regen | Typical plant density | Temperature bias |
|-------------|---------------|----------------------|------------------|
| Grassland | 1.0 | medium | mid |
| Forest | 1.25 | high | slightly cooler |
| Wetland | 1.1 | lower (water-focused) | cooler |
| Rocky | 0.45 | low | hotter / drier |

`BiomeMap.ResolveKind(position)` uses the first containing zone, else the default grassland. Overlapping lobes must not double-place plants: `ResourceManager` accepts a sample only for the resolved zone. Demo food uses 15–20 authored patches (~320–360 plants) and 6–8 authored water sites. Training curriculum may keep a smaller world.

There is no procedural MeshCollider or NavMesh in this module. Demo ground meshes live in Presentation and must not change `BiomeMap` rules. See [PRESENTATION.md](PRESENTATION.md).

## Day / night

`DayNightManager` / `DayNightCycle` are Environment-owned and advance from **simulation tick delta**, never `DateTime` or wall-clock `Time.realtimeSinceStartup`.

Exposed on `IReadOnlyDayNightState`:

- `NormalizedTimeOfDay` in [0, 1)
- `DayDurationSeconds` (configurable)
- `IsDay` / `IsNight` / `Phase`

Optional `IDayNightLightingHook` sinks can react to updates. The demo scene binds `DayNightLightingPresenter` through `DayNightManager.BindLightingHook`. No lighting implementation is required for training.

## Observation seam

Presentation and recurrent curriculum runs use **CreatureObservationSchema v3, size 72**. It contains the original 31-value core plus goal, locomotion, group/separation, walkability/water, time, season, temperature, and forage context.

`EvoLife.AI.EnvironmentObservationSource` remains the legacy two-float adapter. V3 obtains environmental context through `GoalConditionedObservationSource`; changing its ordered layout requires a new schema version, matching YAML/models, and contract tests.

## Analytics contracts

`IReadOnlyEnvironmentState` aggregates:

- day/night
- resource census (count, density, abundance)
- active events (kind, start, end)
- normalized temperature

Analytics may read these contracts later. They are not posted on the v1 `/stats` snapshot in this change. Desktop UI reads them through the same contracts; see [UI_DEBUG.md](UI_DEBUG.md).

## Configuration

Create assets:

- **EvoLife → Environment → Config** (`EnvironmentConfig`) — plant spawn, day length, water count, zones
- **EvoLife → Environment → Event Config** (`EnvironmentalEventConfig`) — event definitions + schedule

Wire in the scene: `ResourceRegistry`, `ResourceManager`, `DayNightManager`, `EnvironmentalEventManager`, plus Simulation `EnvironmentalCreatureBridge`. Add those tickables to `SimulationRunner`. `EcosystemManager` binds the creature bridge when present.

During **orchestrated experiments**, `ExperimentOrchestrator.InitializeEnvironment()` is the single caller of `ExperimentEnvironmentApplicator.Apply()`. That applies plant/day-night/event knobs; `ResourceManager.EnsurePlaced()` then places resources once. `EcosystemManager.ApplyExperimentSettings()` does not re-apply that configuration. Standalone/demo scenes without an orchestrator use `EcosystemManager.ApplyStandaloneEnvironment()` instead. See [EXPERIMENTS.md](EXPERIMENTS.md).

## Tests

EditMode: `PlantResourceTests`, `WaterSourceTests`, `DayNightCycleTests`, `BiomeMapTests`, `ResourceManagerTests`, `EnvironmentalEventTests`, `ExperimentLifecycleTests` (orchestrated environment applied once), plus `CreatureObservationSchemaTests.EnvironmentObservationSource_IsNotPartOfPpoSchema`.
