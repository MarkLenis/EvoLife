# Sleep, Pack Behaviour, and PPO Fine-Tuning: Problem and Solution

## Outcome

EvoLife now has readable planner-owned sleep for deer and wolves, coordinated wolf
packs, revised local-space PPO observations, outcome-based rewards, embedded ONNX
inference, and substantially better behaviour telemetry. The complete bounded
fine-tuning budget of 250k additional steps was run and evaluated.

The learned policies did **not** pass the ecosystem promotion gates. The demo therefore
starts in **Scripted Baseline**. The best revision-2 learned pair is embedded only as
**Recurrent PPO — Experimental**, so the project can still demonstrate and honestly
discuss the same-seed AI comparison.

## Original problems

### Sleep was happening but could not be read visually

- Resting reused standing head-low drinking clips.
- The imported assets had no prone sleep animation.
- A single resting flag could not distinguish seeking a bed, lying down, sleeping,
  waking, or an interrupted bout.
- Wolves and deer selected rest independently, so pack bedding and herd vigilance were
  not visible.

### Pack hunts looked like continuous individual chasing

- Presentation wolves spawned as four pairs rather than two recognisable packs.
- Pack members shared prey but approached the same point, producing crowding and
  interpenetration.
- Shared targets could persist beyond an abandoned hunt.
- Nothing guaranteed a carcass feed before post-hunt rest.
- Hunt attempts, hits, kills, and post-feed sleep were difficult to separate in reports.

### The recurrent PPO control contract was semantically weak

- Goal, group-centre, group-heading, neighbour, and separation vectors were encoded in
  world space while steering actions were agent-local.
- The planner modified approximately 99% of decisions, hiding what PPO contributed.
- Reward shaping could value energy maintenance without useful behaviour.
- Attacks could be inferred from requests instead of confirmed interaction outcomes.
- Legacy revision-1 checkpoints were technically shape-compatible but semantically
  incompatible with corrected local-space observations.

### Training and evaluation had lifecycle and reporting faults

- Scripted opponent Agents briefly registered with ML-Agents even when no trainer owned
  that behaviour.
- A frozen ONNX copied into `Resources` had no importer metadata and was not included in
  the training player.
- `Agent.SetModel` was called on inactive templates before ML-Agents had initialized its
  policy factory.
- The fine-tuning orchestrator did not force the required rebuild after embedding an
  opponent model.
- Successful hunts were reported as raw predation deaths, allowing a percentage above
  100% when several kills occurred inside one coalesced pack episode.
- Both model labels in a role-versus-scripted report used the learned run ID.
- Presentation creature prefabs still serialized brain schema v2. `CreatureBrain.Awake`
  therefore rebound the Agent to a 31-value source before `Agent.OnEnable`, causing the
  standalone to truncate every 72-value PPO observation and flood the log.

## Implemented solution

### Sleep and animation

- Added `SleepPhase` (`Awake`, `SeekingBed`, `LyingDown`, `Sleeping`, `Waking`) and
  `SleepBoutKind`, including bed position, remaining time, and interruption reason.
- Baked six root-motion-free local-transform clips - deer and wolf lie-down, prone hold,
  and wake - by retargeting an authored quadruped sleep action onto both rigs
  (`Tools/SleepClipBake/Bake-SleepClips.ps1`). The clips drive the IK foot bones by
  position as well as rotation, because those bones hang off the armature root rather
  than the leg chain and would otherwise leave the feet planted while the legs fold.
- Rebuilt Animator flow as `LieDown -> SleepLoop -> Wake`; death is terminal and danger
  uses the fast wake path.
- The imported visual rig is bounds-grounded in `LateUpdate` by the same rule as any
  other pose; the simulation root, collider, and navigation authority do not move.
- Added safe bed selection, pack beds with staggered settling, deer cohorts with standing
  sentinels, circadian windows, post-feed wolf rest, and failed-hunt recovery rest.

### Packs, herds, and interactions

- Presentation wolves are two packs of four; training randomizes pack size from two to
  five.
- Wolves receive lead, flank, and support slots through existing goal direction data.
- Shared prey targets use expiring leases, separated approach positions, contact slots,
  a 14-second abandon limit, and a 42-second refractory period.
- A first carcass bite is required before post-feed retreat/rest.
- Deer retain loose herds, predictive separation, threat-first fleeing, calm recovery,
  herd rejoining, and migration.
- Animation, VFX, rewards, and metrics consume confirmed `InteractionResolved` outcomes.

### PPO semantic revision 2

- Observation/action dimensions remain 72 and 3-continuous/6-discrete.
- Directional goal/group/separation observations are now agent-local.
- Metadata uses semantic revision `2` and hash
  `v3r2-local-goal-group-20260824`; revision-1 models are initializer-only.
- Intent-specific tactical authority exposes raw versus applied actions and preserves
  planner ownership of intent, safety, reservations, sleep, and interaction validation.
- Rewards are simulation-time-normalized, dense shaping is capped, attack credit comes
  only from confirmed outcomes, and the positive inactivity/energy reward was removed.
- New semantic-revision-2 demonstrations were recorded for both roles.

### Evaluation and tooling

- F4 telemetry covers sleepers, sleep phases, interruptions, pack hunts, escape outcomes,
  raw/applied action error, planner authority, and a short timeline; F5 exports JSON/CSV.
- The frozen evaluator records role-correct model IDs and separate raw kill versus
  completed-hunt counts.
- Added checkpoint sweep and paired-model sweep scripts. Evaluations use private
  checkpoint copies and fixed seeds 42, 1337, and 2025.
- Fixed inactive-template inference, frozen model import/rebuild, scripted-opponent Agent
  registration, and evaluator process cleanup.
- Creature prefabs and generated templates now set brain schema 3 and Agent size 72 while
  inactive, before ML-Agents caches its vector sensor. A regression test covers this
  initialization order.

## Training performed

The retained stage-4/5 models were swept first. The selected initializers were stage 5
for predators and stage 4 for prey. Five real 50k increments were then run:

| Increment | Role / arena | Result |
|---|---|---|
| 1 | Predator stage-3 adaptation, BC 0.15, authority +0.25 | 50,240 steps |
| 2 | Predator stage-5 shipping authority | 50,216 steps |
| 3 | Prey stage-3 adaptation, BC 0.15, authority +0.25 | 50,231 steps |
| 4 | Prey stage-5 versus frozen fine-tuned predator | 51,248 steps |
| 5 | Prey stage-5 deficit allocation | 50,084 steps |

All runs used learning rate `1e-4`, beta `1e-3`, epsilon `0.2`, lambda `0.95`, batch
512, buffer 10240, three epochs, 3x256 recurrent networks, sequence length 64, memory
128, and four headless environments.

### Role-versus-scripted results

Values are three-seed means from 600-simulated-second trials (initial population 20/5).

| Learned role checkpoint | Deer | Wolves | Kills | Starvation | Births | Crowding |
|---|---:|---:|---:|---:|---:|---:|
| Predator adaptation | 4.00 | 4.33 | 10.67 | 5.67 | 0.33 | 20.9% |
| Predator ecosystem | 8.67 | 4.00 | 4.00 | 7.00 | 0.00 | 22.8% |
| Prey adaptation | 9.00 | 5.00 | 5.00 | 4.67 | 0.67 | 12.7% |
| Prey ecosystem | 7.00 | 6.00 | 5.33 | 7.67 | 1.67 | 14.3% |
| Prey deficit | 9.33 | 4.00 | 3.67 | 5.00 | 0.33 | 14.4% |

### Learned-versus-learned cross-test

| Predator | Prey | Deer | Wolves | Kills | Starvation | Births | Crowding |
|---|---|---:|---:|---:|---:|---:|---:|
| Adaptation | Adaptation | **10.33** | 4.00 | **6.67** | **1.67** | 0.00 | **16.8%** |
| Ecosystem | Adaptation | 8.67 | 3.33 | 8.00 | 4.00 | 0.00 | 20.4% |
| Adaptation | Deficit | 6.67 | 3.67 | 8.00 | 5.00 | 0.33 | 20.2% |
| Ecosystem | Deficit | 5.33 | 4.00 | 12.67 | 2.00 | 0.67 | 20.9% |

The best mean pair was adaptation/adaptation, but deer survivors were 16, 12, and 3
across the three seeds. That seed sensitivity, 16.8% crowding, zero births, and mean
planner authority around 76% fail the hard promotion gates. A ten-seed promotion run
was intentionally not performed after every pair failed the three-seed screen.

## Final decision

- **Showcase default:** Scripted Baseline.
- **Experimental comparison:** predator adaptation + prey adaptation revision-2 ONNX.
- **Not claimed:** production-ready PPO, end-to-end learned ecology, or a passed
  ecosystem benchmark.
- **Embedded model hashes:** herbivore
  `d62e22c2a5f12f80982e2505f9a2207939ba520a7292a6205c9dab968cd9f96a`;
  predator `a435d304a2d6a37c2a3e9d8d660488ac8176da620e8b85b3d7a186f4b71acac8`.

The correct presentation wording is: **“recurrent PPO tactical control combined with a
deterministic ecological planner.”** The value of the comparison is that it exposes
what the learned controller improved, where planner authority remains high, and why a
domain-gated model-selection process rejected an unstable checkpoint.

## Evidence and reproduction

- Initializer sweep: `Training/evaluation/v3r2-sweep-20260824-202412/candidate-sweep.csv`
- Final pair sweep: `Training/evaluation/v3r2-pairs-20260824-215503/pair-sweep.csv`
- Demonstrations: `Training/Demonstrations/semantic_v3r2/`
- Fine-tuning configs: `Training/configs/fine_tune_v3r2/`
- Role sweep: `Training/scripts/evaluate_v3r2_checkpoints.ps1`
- Pair sweep: `Training/scripts/evaluate_v3r2_pairs.ps1`

Run the standalone demo with `Build/EvoLifeDemo.exe`. Choose **Scripted Baseline** for
the assessed showcase or **Recurrent PPO — Experimental** for the same-seed comparison.
Use F4 for live behaviour evidence and F5 to export the current report.

## Final verification

- EditMode: **368/368 passed**.
- PlayMode: **18/18 passed**.
- Final Windows player: `Build/EvoLifeDemo.exe`, build result Success.
- Scripted one-day standalone smoke, seed 42: PASS; 69 deer, 8 wolves, 5 births,
  no deaths, no stalls, three pack-hunt starts, deer sleep 4.5%, wolf sleep 36.1%.
- Experimental PPO one-day standalone smoke, seed 42: PASS; 68 deer, 8 wolves,
  5 births, 1 predation death, 171 herbivore eats, 228 drinks, 2 confirmed attacks,
  1 kill, 5 predator feeds, four pack-hunt starts, and both roles sleeping.
- PPO smoke observation-contract warnings: **0**. The catalog hash and embedded models
  matched the runtime metadata.

The one-day smoke proves startup/inference integration, not policy promotion. The
three-seed 600-second cross-test remains the governing evidence for the Experimental
label.
