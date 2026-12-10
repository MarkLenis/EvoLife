# EvoLife

AI-driven 3D wildlife ecosystem simulator (Unity) with multi-agent RL (ML-Agents / PPO),
genetic inheritance, and a FastAPI analytics backend.

> **Current revision:** hybrid ecosystem v3 runtime, observation semantic revision 2,
> planner-owned circadian sleep and pack ecology, recurrent ML-Agents fine-tuning pipeline,
> deterministic showcase default, and legacy checkpoints retained as initializers only.

## Repository layout

| Path | Purpose |
|------|---------|
| `Assets/EvoLife/` | Unity simulation code, prefabs, scenes, tests |
| `Backend/` | FastAPI experiment/statistics API |
| `Training/` | ML-Agents configs and helper scripts |
| `Docs/` | Architecture and contributor guides |

## Quick start

### Unity

1. Install **Unity 6000.5.8f1** (see `ProjectSettings/ProjectVersion.txt`).
2. Open this repository root as a Unity project.
3. Allow Package Manager to resolve `com.unity.ml-agents` and test frameworks.
4. Open `Assets/EvoLife/Scenes/EvoLifeDemo.unity`. `Bootstrap` and `UiDebug` are development smoke scenes; ML-Agents training uses `EvoLifeTraining`.
5. Press **Play** and launch **Scripted Baseline**, then use the five-chapter Showcase. The embedded revision-2 **Recurrent PPO — Experimental** option is available for an honest same-seed comparison but did not pass the ecosystem promotion gates. Legacy revision-1 models are rejected. Policy changes reload the same seed. Press `F8` to reopen the policy panel.

To run the existing Windows player directly, launch `Build/EvoLifeDemo.exe`. Rebuild it after code changes from Unity with `EvoLife.EditorTools.DemoBuildCli.BuildWindows64` (or the corresponding editor build command).

The selected-animal inspector distinguishes raw policy output from the planner-arbitrated action and reports planner authority. This makes the hybrid AI contribution visible rather than presenting it as an opaque end-to-end policy.

Showcase camera control is automatic. After choosing **Sandbox**, use `WASD`/mouse for the free camera, click animals to inspect them, `P` to pause, `H` to hide the HUD, and `F1`–`F5` for overview/free/animal/herd/hunt camera modes.

### Backend

```bash
cd Backend
python -m venv .venv && source .venv/bin/activate
pip install -r requirements.txt
uvicorn app.main:app --reload --port 8000
pytest -q
```

## Documentation

- [Architecture](Docs/ARCHITECTURE.md)
- [Presentation](Docs/PRESENTATION.md)
- [Performance](Docs/PERFORMANCE.md)
- [Experiments](Docs/EXPERIMENTS.md)
- [Training curriculum](Docs/TRAINING_CURRICULUM.md)
- [Ecosystem v3 implementation and commands](Docs/ECOSYSTEM_V3.md)
- [Reproduction / ecosystem lifecycle](Docs/REPRODUCTION.md)
- [Environment](Docs/ENVIRONMENT.md)
- [Environmental events](Docs/ENVIRONMENT_EVENTS.md)
- [ML-Agents / PPO](Docs/AI_ML_AGENTS.md)
- [Sleep, pack behaviour, and PPO fine-tuning: problem and solution](Docs/SLEEP_PACK_PPO_PROBLEM_SOLUTION.md)
- [Scripted baseline](Docs/SCRIPTED_BASELINE.md)
- [Genetics](Docs/GENETICS.md)
- [Development](Docs/DEVELOPMENT.md)
- [Third-party assets](Docs/THIRD_PARTY_ASSETS.md)
- [Agent boundaries](Docs/AGENT_BOUNDARIES.md) — for parallel human/AI contributors
- [Desktop UI / inspector / AI debug](Docs/UI_DEBUG.md)

## Design principles

- Domain modules stay separated (Creatures, Genetics, AI, Simulation, Environment, Analytics).
- Prefer small components and interfaces over god-managers.
- AI reads creature state; Genetics modifies capabilities; Simulation owns time/population.
