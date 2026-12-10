# EvoLife predator and prey training

This directory contains the reproducible Unity ML-Agents pipeline for prey
(`EvoLifeHerbivore`), predators (`EvoLifePredator`), or both behaviors together.

## Version contract

| Component | Project version |
|---|---:|
| Unity | 6000.5.8f1 |
| `com.unity.ml-agents` | 4.0.3 |
| Python | 3.10.12 |
| `mlagents` | 1.1.0 |

The Python version is pinned in `Training/requirements.txt`. Do not install an
arbitrary latest `mlagents`; the Unity and Python communicator versions must match.

## What is automated

`Training/scripts/train.ps1` performs the whole run:

1. Builds `Training/build/EvoLifeTraining.exe` when it is missing.
2. Launches the presentation-free `EvoLifeTraining` scene.
3. Passes curriculum stage, role focus, and random seed to the player.
4. Trains one or both PPO behaviors.
5. Initializes each new curriculum stage from the previous stage's checkpoints.
6. Verifies that ML-Agents exported ONNX models.

The runtime arena creates creatures, local sensors, renewable plants, water,
biological ticking, death cleanup, training respawn, reproduction hooks, and
environment event hooks without any manual Inspector setup.

## First-time setup (Windows)

Install Miniconda or Mamba, then from the repository root run:

```powershell
.\Training\scripts\setup_training_env.ps1
.\Training\scripts\validate_training_pipeline.ps1
```

For a supported NVIDIA GPU, select the CUDA profile instead:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Training\scripts\setup_training_env.ps1 -Gpu
```

ML-Agents automatically selects `cuda` when this profile validates successfully; the
training commands themselves do not need a GPU flag. The CUDA wheel includes its runtime,
so a separate CUDA Toolkit installation is not required, but a compatible NVIDIA driver is.

The setup script creates the isolated `Training/.conda` environment and installs
Python 3.10.12 plus `mlagents==1.1.0`. It uses `conda-forge` explicitly so automated
setup does not require Anaconda default-channel Terms-of-Service acceptance. Setuptools
80.9.0 is pinned because ML-Agents 1.1 still imports the legacy `pkg_resources` API.
The CPU profile pins PyTorch 2.1.1. The GPU profile pins PyTorch 2.7.1 with CUDA 12.8,
which supports NVIDIA Blackwell GPUs while retaining the legacy exporter required by
ML-Agents 1.1 and ONNX 1.15. PyTorch 2.9 and newer default to a different ONNX exporter
and are intentionally not used by this pipeline.

If local PowerShell policy blocks scripts, launch them with
`powershell -ExecutionPolicy Bypass -File <script-path>` or enable signed/local scripts
according to your workstation policy.

Run the short end-to-end check before a long job:

```powershell
.\Training\scripts\train.ps1 -Role combined -SmokeTest -Rebuild
```

This trains both behaviors for only 2,048 steps and confirms player connection,
experience collection, checkpointing, and ONNX export. Smoke models are not useful
policies.

## Quick predator/prey training (under one hour)

Use the bounded quick profile for a small but meaningful local training test:

```powershell
.\Training\scripts\train.ps1 -Role combined -QuickTest -RunIdPrefix quick_both
```

It defaults to curriculum stage 3 so prey evasion and predator hunting are both exercised.
Each behavior trains for at most 15,000 steps with a 64-unit network, checkpoints every
5,000 steps, and normally completes much sooner than a full curriculum. The script also
enforces a 55-minute wall-clock cutoff, so slower hardware cannot turn it into an
unbounded run. Any checkpoints already written remain available if the cutoff is reached.

Use a shorter ceiling or train only one role against its scripted opponent:

```powershell
# Both roles, maximum 30 minutes.
.\Training\scripts\train.ps1 -Role combined -QuickTest -QuickMaxMinutes 30

# Prey only or predator only, maximum 55 minutes by default.
.\Training\scripts\train.ps1 -Role prey -QuickTest
.\Training\scripts\train.ps1 -Role predator -QuickTest
```

`-QuickTest` accepts exactly one stage. You can override the default with `-Stages 1`,
`2`, or `4`, but stage 3 gives the broadest predator/prey integration coverage. This is
still a pipeline/learning check, not a converged production policy.

## Full training

Train prey and predators together through the four stable training stages:

```powershell
.\Training\scripts\train.ps1 -Role combined -Stages 1,2,3,4 -RunIdPrefix evolife_v1
```

Train one role against the scripted control policy:

```powershell
# Prey learns; scripted predators are used when the stage includes predators.
.\Training\scripts\train.ps1 -Role prey -Stages 1,2,3,4 -RunIdPrefix prey_v1

# Predator learns against scripted prey.
.\Training\scripts\train.ps1 -Role predator -Stages 1,2,3,4 -RunIdPrefix predator_v1
```

Useful options:

```powershell
# Parallel Unity player instances (increase only if CPU/RAM allow it).
.\Training\scripts\train.ps1 -Role combined -NumEnvs 4

# Continue an interrupted stage.
.\Training\scripts\train.ps1 -Role combined -Stages 3 -RunIdPrefix evolife_v1 -Resume

# Deliberately overwrite an existing run.
.\Training\scripts\train.ps1 -Role combined -RunIdPrefix evolife_v1 -Force

# Print the exact build/trainer commands without executing them.
.\Training\scripts\train.ps1 -Role combined -DryRun
```

Generated players, results, checkpoints, TensorBoard data, and ONNX files are
gitignored. Final models are under `Training/results/<run-id>/`.

## Live localhost dashboard

Open the read-only training observatory while training is running:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Training\scripts\training_dashboard.ps1
```

It opens `http://127.0.0.1:8765`, auto-discovers curriculum runs, and refreshes
prey/predator rewards, losses, step progress, GPU load, and Unity worker count every
five seconds. It reads TensorBoard event files only and does not alter or pause a run.
Use `-NoBrowser` to start the server without opening a tab, or `-Port 9000` to choose
another local port. Press Ctrl+C in its PowerShell window to stop it.

## Curriculum

| Stage | Purpose | Training use |
|---:|---|---|
| 1 | locomotion and orientation with abundant resources | train |
| 2 | food and water acquisition | train |
| 3 | predator/prey interaction | train |
| 4 | resource scarcity and robustness | train |
| 5 | persistent ecosystem | continuous PPO fine-tuning; frozen-policy evaluation |
| 6 | reproduction and environmental events | frozen-policy stress evaluation |

Stages 1-4 maintain population floors with training respawn. Stage 5 maintains small
floors only while connected to a live trainer, then restores persistent no-respawn rules
for frozen-policy evaluation. This prevents an extinct species from stalling PPO without
weakening the real ecosystem test. Stage 6 is reserved for frozen-policy event stress.

## ML contracts

| Contract | Value |
|---|---|
| Prey behavior | `EvoLifeHerbivore` |
| Predator behavior | `EvoLifePredator` |
| Observation vector | 72 floats, `CreatureObservationSchemaV3`, semantic revision 2 |
| Continuous actions | 3: forward, turn, sprint/effort |
| Discrete actions | one branch of size 6 |

Semantic revision 2 keeps the 72-value tensor shape but expresses planner goal,
group centre, group heading, nearest-member, and separation directions in the
animal's local frame. Revision-1 ONNX files are therefore initializer-only: the
presentation catalog rejects them for inference instead of silently attaching the
wrong meaning to the same tensor indices.

## Semantic-revision-2 fine-tuning

The bounded adaptation workflow is scripted in
`Training/scripts/fine_tune_v3r2.ps1`. It uses the four role-specific recurrent PPO
configs under `Training/configs/fine_tune_v3r2/`, 50k-step increments, and a hard
250k-step ceiling. The first predator and prey increments use the temporary
adaptation authority boost and behavioral-cloning strength `0.15`; all later runs
use the shipping tactical-authority profile.

```powershell
# Inspect all trainer/build commands without starting a long run.
powershell -NoProfile -ExecutionPolicy Bypass -File .\Training\scripts\fine_tune_v3r2.ps1 -DryRun

# Record new revision-2 demonstrations before adaptation.
powershell -NoProfile -ExecutionPolicy Bypass -File .\Training\scripts\record_demonstrations.ps1 -Role predator -SemanticRevision 2
powershell -NoProfile -ExecutionPolicy Bypass -File .\Training\scripts\record_demonstrations.ps1 -Role prey -SemanticRevision 2

# Run one bounded increment. The script pauses for domain evaluation.
powershell -NoProfile -ExecutionPolicy Bypass -File .\Training\scripts\fine_tune_v3r2.ps1

# Sweep exported increments against fixed seeds 42, 1337, and 2025.
powershell -NoProfile -ExecutionPolicy Bypass -File .\Training\scripts\evaluate_v3r2_checkpoints.ps1
```

Continue a passing candidate with `-StartAt predator-ecosystem` (then
`herbivore-adapt`, `herbivore-ecosystem`, and `deficit`). The script deliberately
pauses after each increment so a weak checkpoint is never used just because it is
the latest. `-ContinueWithoutEvaluation` exists only for an explicitly unattended
full run and is not the selection workflow used for presentation models.

Models are selected by the exported domain report, never by cumulative reward alone.
The completed 250k revision-2 run did not pass the survival, need, sleep, pack-hunt,
and evasion gates. Scripted Baseline therefore remains the presentation default and the
best cross-tested adaptation pair is explicitly labelled Experimental. See
`Docs/SLEEP_PACK_PPO_PROBLEM_SOLUTION.md` for the problem analysis, exact results, and
model-selection decision.

Interaction outcomes provide small dense rewards for successful eating, drinking, and
attacking, plus a predator kill reward. Killing prey also provides predator nutrition;
all health, hunger, energy, and resource mutations still go through the existing owner
APIs.

Starter PPO values in `Training/configs/` are baselines, not claimed optima. Compare
frozen models against the scripted policy using `Docs/EXPERIMENTS.md` and
`Training/scripts/evaluate_baseline_vs_ppo.sh`.

## Test frozen models

The evaluator resumes a private copy of both final checkpoints in ML-Agents Python
inference mode. `--inference --deterministic` disables training and selects repeatable
actions; the original run is never modified. Unity runs persistent curriculum stage 5 or
stress stage 6, then writes a JSON population/survival report and exits automatically.
PyTorch uses CUDA when the GPU training environment is installed and validated.

Run a short two-minute simulated stage-5 test of the default final models:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Training\scripts\evaluate.ps1 -Stage 5 -Rebuild
```

Open the real evaluation arena and watch the trained agents in real time:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Training\scripts\evaluate.ps1 -Visual -Stage 5 -SimulationSeconds 300 -Rebuild
```

The visual run defaults to `-TimeScale 1`, shows live prey/predator counts, and closes
automatically when the requested duration completes. Use WASD to move, right mouse drag
to look, the mouse wheel to zoom, and Shift for faster camera movement. After the first
successful visual build, omit `-Rebuild` on later runs.

Run the complete 600-second stage-5 evaluation or the 900-second stage-6 stress test:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Training\scripts\evaluate.ps1 -Stage 5 -SimulationSeconds 600
powershell -NoProfile -ExecutionPolicy Bypass -File .\Training\scripts\evaluate.ps1 -Stage 6 -SimulationSeconds 900
```

Use `-Seed` for repeatability and `-RunId` to evaluate another completed combined run.
Reports and player logs are written below `Training/evaluation/`. Run several seeds
before treating training reward as evidence that a policy generalizes. `-Rebuild` is only
needed after Unity/C# project changes.
