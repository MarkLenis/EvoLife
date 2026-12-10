# EvoLife ML-Agents Integration

This document describes the AI module’s Unity ML-Agents PPO wiring. Rewards, observations, and actions live in **AI**. Creature vitals and genomes stay in **Creatures** / **Genetics**. The non-learning control group is documented in [SCRIPTED_BASELINE.md](SCRIPTED_BASELINE.md).

Related: [ARCHITECTURE.md](ARCHITECTURE.md), [AGENT_BOUNDARIES.md](AGENT_BOUNDARIES.md), [Training/README.md](../Training/README.md), [ENVIRONMENT.md](ENVIRONMENT.md).

## Agent class

`EvoLife.AI.EvoLifeCreatureAgent` is the ML-Agents `Agent` subclass (compiled when `com.unity.ml-agents` ≥ 2.0.0 defines `EVOLIFE_MLAGENTS`).

It bridges:

```
ML-Agents Academy
    → CollectObservations (CreatureObservationSchemaV3, 72 values, semantic revision 2)
    → OnActionReceived (CreatureActionSchema v2)
    → IActionExecutor (PlanarMoveActionExecutor + LocalCreatureInteractor)
    → IEpisodeRewardCalculator (TrainingRewardCalculator)
    → existing CreatureVitals / Environment query APIs
```

It does **not** mutate `CreatureVitals` fields. Locomotion is local-forward + yaw turn + sprint/effort through `IActionExecutor`. Discrete interactions (eat/drink/attack/rest/reproduce_request) use the same executor path as the scripted baseline. Invalid interactions are safe no-ops. Activity is set through the existing `CreatureVitals.CurrentActivity` API so biology can account for walking, sprinting, resting, and attacking.

`PpoPolicyAdapter` is **not** a second PPO trainer. It is an idle fallback when the Agent component or ML-Agents package is missing, so a `LearnedPpo` creature never also runs the scripted baseline.

## Behavior names

| Role | Constant | YAML / Behavior Parameters |
|------|----------|----------------------------|
| Herbivore | `MlAgentsBehaviorNames.Herbivore` | `EvoLifeHerbivore` |
| Predator | `MlAgentsBehaviorNames.Predator` | `EvoLifePredator` |

`EvoLifeCreatureAgent.Initialize` writes these onto `BehaviorParameters` from `CreatureIdentity.Role`. Set the prefab identity role to match the intended behavior **before** Play, because ML-Agents registers the name at agent initialization.

## Observation vector (CreatureObservationSchemaV3 semantic revision 2)

Current recurrent contract: `CreatureObservationSchemaV3` (version **3**, size **72**,
semantic revision **2**). The original 31-value layout remains as a compatibility core,
while goal, locomotion, social, environmental, and seasonal context are appended in a
fixed tested order. Goal/group-centre/group-heading/nearest-member/separation directions
are agent-local in revision 2. Revision-1 models retain the same tensor size but are not
inference-compatible and may only initialize fine-tuning.

Time of day, temperature, season, walkability, and forage abundance are included by `GoalConditionedObservationSource` in v3. Any ordering or size change requires a new schema version, matching training YAML and ONNX models, and updated contract tests.

| Index | Name | Range | Source |
|------:|------|-------|--------|
| 0 | `health` | [0,1] | `IReadOnlyVitalState` / max health |
| 1 | `hunger` | [0,1] | vitals / `MaxHunger` (not a hard-coded 100) |
| 2 | `thirst` | [0,1] | vitals / `MaxThirst` |
| 3 | `energy` | [0,1] | vitals / `MaxEnergy` |
| 4 | `age` | [0,1] | vitals / `MaxAge` |
| 5 | `own_role` | 0 or 1 | `ICreatureIdentity` (0 herbivore, 1 predator) |
| 6–14 | `gene_*` | [0,1] | `GeneticObservationProvider` / CanonicalGenomeSchema v1 order |
| 15 | `nearest_food_dir_x` | [-1,1] | nearest plant, agent-local X |
| 16 | `nearest_food_dir_z` | [-1,1] | nearest plant, agent-local Z |
| 17 | `nearest_food_distance` | [0,1] | distance / sense range |
| 18 | `nearest_food_present` | 0 or 1 | 1 if a non-depleted plant was found |
| 19 | `nearest_water_dir_x` | [-1,1] | nearest water |
| 20 | `nearest_water_dir_z` | [-1,1] | |
| 21 | `nearest_water_distance` | [0,1] | |
| 22 | `nearest_water_present` | 0 or 1 | |
| 23 | `nearest_herbivore_dir_x` | [-1,1] | nearest other herbivore, agent-local |
| 24 | `nearest_herbivore_dir_z` | [-1,1] | |
| 25 | `nearest_herbivore_distance` | [0,1] | |
| 26 | `nearest_herbivore_present` | 0 or 1 | |
| 27 | `nearest_predator_dir_x` | [-1,1] | nearest other predator, agent-local |
| 28 | `nearest_predator_dir_z` | [-1,1] | |
| 29 | `nearest_predator_distance` | [0,1] | |
| 30 | `nearest_predator_present` | 0 or 1 | |

Missing optional sensors (no `ResourceRegistry`, no physics colliders, null genome) write **zeros** for their block. Presence=0 with distance=0 means “nothing sensed”, not “standing on the target”.

Herbivore and predator channels are **independent**. A nearer same-role creature cannot hide the other role. `PhysicsCreatureProximitySensor` uses one `OverlapSphereNonAlloc` and derives both nearest-role results from that local query. Policies do not receive global population registries.

Sense range defaults to 12 (canonical `vision_range` default) times `CreatureCapabilityMotor.SensoryRangeMultiplier`.

`VitalObservationSource` remains a 5-float vitals-only building block for tests and simpler consumers. Training uses `CompositeObservationSource`.

Genetics are **read-only** via `GeneticObservationProvider`. AI never calls crossover or mutation.

## Action vector (CreatureActionSchema v2)

Contract: `CreatureActionSchema` (version **2**). Shared by PPO and the scripted baseline.

Continuous (3), clamped:

| Index | Name | Range | Meaning |
|------:|------|-------|---------|
| 0 | `forward` | [-1, 1] | Movement along the creature's local forward |
| 1 | `turn` | [-1, 1] | Yaw rotation left/right |
| 2 | `sprint_or_effort` | [0, 1] | Scales speed between `CreatureCapabilityMotor.MaxSpeed` and `SprintSpeed` |

Discrete interaction branch (size 6):

| Value | Name | Meaning |
|------:|------|---------|
| 0 | `none` | No interaction |
| 1 | `eat` | Consume a local plant in interact range |
| 2 | `drink` | Drink from a local water source in range |
| 3 | `attack` | Damage living prey in local attack range (predators only) |
| 4 | `rest` | Set `CurrentActivity` to Resting |
| 5 | `reproduce_request` | Ask Simulation to attempt local mating; **no-op** if no handler or no eligible mate |

ML-Agents `ActionSpec`: 3 continuous actions, 1 discrete branch of size 6.

Executed by `PlanarMoveActionExecutor`. If a Rigidbody is present, motion uses `MovePosition` / `MoveRotation`. Otherwise Transform movement is explicitly local-forward then yaw. There is no world X/Z strafe action, so diagonal √2 world-strafe is not part of the action space.

Invalid interactions are safe no-ops. They do not mutate biology and do not apply extra reward penalties.

## Reward components

Owned by AI: `TrainingRewardCalculator` + `TrainingRewardSettings` (serialized on `CreatureBrain` / `EvoLifeCreatureAgent`).

Starter signals (experimental, not tuned):

| Signal | Default | Notes |
|--------|---------|-------|
| Alive | `+0.001` / step | Small survival bonus |
| Energy maintenance | `+0.0005 * energy[0,1]` | Tiny |
| Hunger relief | `+0.4 * Δhunger` | When hunger ratio drops |
| Thirst relief | `+0.4 * Δthirst` | When thirst ratio drops |
| Health loss | `-0.2 * Δhealth` | When health ratio drops |
| Critical need | `-0.004` | If hunger or thirst ratio ≥ 0.85 |
| Death | `-1.0` and **end episode** | |
| Successful eat / drink | `+0.03` | Interaction succeeded; vital deltas are scored separately |
| Successful attack | `+0.05` | Predator-only because herbivore attacks are rejected |
| Predator kill | `+1.0` | Also grants prey nutrition through `CreatureVitals.ConsumeFood` |

Critical-need penalty keeps a stationary starving agent from farming the alive bonus. Sitting still still leads to death because biology continues to drain needs.

`SurvivalRewardCalculator` remains as a simpler stub used by existing tests.

## Episode termination

| Event | Behavior |
|-------|----------|
| Creature death | Death penalty; `EndEpisode()`. Does not reset the whole ecosystem. |
| `Agent.MaxStep` (default 5000) | ML-Agents time-limit end. |
| Experimental local reset | `resetLocalPoseOnEpisodeBegin` / `reinitializeVitalsOnEpisodeBegin` on the Agent — **off** by default. Local pose/vitals only. |

Multi-agent / persistent ecosystem training remains possible: each Agent ends its own episode; nothing here calls a global world reset.

## Policy selection

`CreatureBrain` owns exclusive control:

| `AgentPolicyKind` | `CreatureControlMode` | Who drives locomotion |
|-------------------|-----------------------|------------------------|
| `ScriptedBaseline` | `ScriptedBaseline` | `ScriptedBaselinePolicy` via `FixedUpdate`; Agent disabled |
| `LearnedPpo` | `LearnedPpo` | `EvoLifeCreatureAgent` only |
| `LearnedPpo` without Agent/package | `PpoFallbackIdle` | `PpoPolicyAdapter` idle move; **not** the scripted heuristic |

Switch at runtime: `CreatureBrain.SetPolicyKind`. Simulation can pass `AgentPolicyKind` into `CreatureSpawner.Spawn` via `IPolicyKindOwner` (Common), without Simulation referencing the AI assembly.

`SimulationConfig.HerbivorePolicy` / `PredatorPolicy` remain the experiment-level defaults.

PPO and the scripted baseline use the **same** sensory channels and the **same** interaction executor. The baseline may choose different actions heuristically; it does not have privileged eat/drink/attack APIs.

How the heuristic decides, which sensors it uses, and how to run scripted-vs-PPO experiments: [SCRIPTED_BASELINE.md](SCRIPTED_BASELINE.md).

## PPO config

| File | Behaviors |
|------|-----------|
| `Training/configs/herbivore_ppo.yaml` | `EvoLifeHerbivore` |
| `Training/configs/predator_ppo.yaml` | `EvoLifePredator` |
| `Training/configs/evolife_ppo.yaml` | both |

Starter trainer values: PPO, 128 hidden units × 2 layers, batch 1024, buffer 10240, lr `3e-4`, γ `0.99`, λ `0.95`, β `5e-3`, time horizon 64, max steps 1e6, checkpoint every 50k. **Not claimed optimal.**

## Training command

See [Training/README.md](../Training/README.md):

```powershell
.\Training\scripts\train.ps1 -Role combined -SmokeTest -Rebuild
.\Training\scripts\train.ps1 -Role combined -Stages 1,2,3,4
```

## Prefab checklist

On each trainable creature:

1. `CreatureIdentity`, `CreatureVitals`, `CreatureGenome`, `CreatureCapabilityMotor`
2. `CreatureBrain` + `PlanarMoveActionExecutor` (canonical locomotion + interaction)
3. `EvoLifeCreatureAgent` (Behavior Parameters added by ML-Agents; Decision Requester is added when PPO control is enabled)
4. Collider if nearby-creature observations should be non-zero
5. Scene `ResourceRegistry` plus `PlantResource` / `WaterSource` (they register on enable)

## Experimental / tunable settings

Do not treat these as production values:

- All `TrainingRewardSettings` fields
- `EvoLifeCreatureAgent.maxEpisodeSteps`
- Local pose / vitals reset flags
- PPO YAML hyperparameters
- `PlanarMoveActionExecutor` fallback `moveSpeed` / `turnSpeedDegrees` (phenotype motor speed is preferred)

## Known limitations

- Nearby-creature sensing needs colliders; otherwise those eight slots stay zero.
- `reproduce_request` asks Simulation to attempt local mating. PPO is not given a mating curriculum; it shares eligibility and the executor with the scripted baseline. See [REPRODUCTION.md](REPRODUCTION.md).
- Observation schema v3/72 includes cyclic time-of-day, ecological intent, group center/heading,
  nearby-member count, nearest-member spacing, and separation context. Sleep timing and shared
  pack target choice remain deterministic planner responsibilities; PPO controls tactical movement.
- The standalone presentation ships one herbivore and one predator ONNX export with hashes and provenance under `Resources/Presentation/Models`. They are labeled experimental until the fixed-seed acceptance suite passes.
- Unity Editor is required to compile/run ML-Agents PlayMode tests.
- This document does not claim PPO is better than the scripted baseline.
