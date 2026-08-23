# EvoLife training curriculum

This curriculum separates repeatable PPO training from persistent-ecosystem evaluation.
Related documents: [AI_ML_AGENTS.md](AI_ML_AGENTS.md),
[Training/README.md](../Training/README.md), and [EXPERIMENTS.md](EXPERIMENTS.md).

## Contracts

| Item | Value |
|---|---|
| Prey behavior | `EvoLifeHerbivore` |
| Predator behavior | `EvoLifePredator` |
| Observations | `CreatureObservationSchema` v2, 31 floats |
| Actions | 3 continuous plus one discrete branch of size 6 |

Trainer YAML must list exactly the behaviors that use `LearnedPpo` in the player.
Combined stages always spawn both roles, including stages 1 and 2, so neither declared
behavior leaves the trainer waiting for a connection.

## Focus modes

| Focus | Learned role | Opposing role |
|---|---|---|
| `herbivore` / `prey` | prey | scripted predator when present |
| `predator` | predator | scripted prey |
| `combined` | both | both learn concurrently |

`TrainingCurriculum.Create(stage, focus)` sets these policies and the runtime arena
applies the result from command-line arguments.

## Stages

| Stage | ID | Purpose | Mode |
|---:|---|---|---|
| 1 | `stage1_movement` | locomotion and orientation, abundant resources | training support |
| 2 | `stage2_food_water` | food and water acquisition | training support |
| 3 | `stage3_predator_prey` | hunting and evasion | training support |
| 4 | `stage4_resource_scarcity` | scarcity and robustness | training support |
| 5 | `stage5_persistent_ecosystem` | full ecosystem fine-tuning, then persistent validation | train/evaluate |
| 6 | `stage6_reproduction_events` | reproduction and event stress | frozen-policy evaluation |

Stages 1-4 use controlled population floors and respawn. Stage 5 also keeps small floors
while a live PPO trainer is attached, because an extinct behavior cannot produce steps;
the same stage disables respawn and permits real extinction during frozen-policy
evaluation. Stage 6 remains a frozen-policy event stress evaluation.

## Run the curriculum

```powershell
# End-to-end connection/export check.
.\Training\scripts\train.ps1 -Role combined -SmokeTest -Rebuild

# Bounded stage-3 predator/prey run (15k steps per behavior, 55-minute cutoff).
.\Training\scripts\train.ps1 -Role combined -QuickTest

# Full stable curriculum.
.\Training\scripts\train.ps1 -Role prey -Stages @(1,2,3,4,5)
.\Training\scripts\train.ps1 -Role predator -Stages @(1,2,3,4,5)
.\Training\scripts\train.ps1 -Role combined -Stages @(1,2,3,4,5)
```

The training script builds the headless player, passes stage/focus/seed arguments, and
initializes every new stage from the preceding stage's checkpoint. There is no manual
scene, prefab, or Inspector setup.

Curriculum JSON snapshots live under `Training/experiments/curriculum/`. Results and
models are written under `Training/results/` and are gitignored.

## After training

Use frozen ONNX policies in stages 5-6 and fixed-seed scenarios. Compare them with the
scripted baseline through the analytics workflow in [EXPERIMENTS.md](EXPERIMENTS.md).
Do not connect a live trainer during evaluation.
