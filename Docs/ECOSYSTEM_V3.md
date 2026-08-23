# EvoLife ecosystem v3

The production evaluator now runs the 72-unit authored biome with 80 prey and 12 predators. The small arena remains available for headless training. Land animals use shoreline access points and forward-only, acceleration-limited locomotion; the water footprint is never a movement goal.

## Runtime hierarchy

`EcologicalIntentController` selects stable long-horizon intents from needs, role, threat, group state, season, resources, maturity, and energy. Routine travel (forage, drink, regroup, migrate, feed, courtship) uses deterministic goal steering. Recurrent policies retain tactical control during flee, stalk, chase, and attack. Invalid interactions are discarded by range/facing/intent gates. If no learned model is available, the deterministic policy remains usable.

Herds and packs use persistent `SocialGroupMember` IDs, leader selection, local centroids, headings, and member counts. `SeasonManager` is driven by simulation ticks, so visual and headless execution use the same clock. Autumn and winter activate migration destinations. Predator kills create finite carcasses; nutrition is gained during a visible feeding phase rather than at the kill frame.

Observation schema v3 has 72 values: the original 31 vitals/role/genetics/local sensors plus intent one-hot, navigation goal, locomotion telemetry, water/walkability, group context, nearest-member direction/distance, separation direction/strength, day, season, temperature/year context, and forage abundance. Actions are forward speed `[0,1]`, steering `[-1,1]`, effort `[0,1]`, and the existing discrete interaction branch.

Herd and pack members receive persistent formation slots. Regrouping and migration target leader-relative ring positions rather than a shared centroid, while a deterministic local-separation layer remains authoritative after learned or scripted movement. Food, shoreline, mate, and prey selection is distributed deterministically across nearby candidates. Pack slots also select alternating flank offsets, and unsuccessful hunts time out into recovery.

## Training

PowerShell arrays must use `@(…)`; plain `1,2,3` can be flattened by a nested PowerShell invocation.

Quick combined GPU test (normally 10–30 minutes, hard stop at 30 minutes):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Training\scripts\train.ps1 `
  -Role combined -QuickTest -QuickMaxMinutes 30 -SchemaVersion 3 `
  -RunIdPrefix evolife_v3_quick -NumEnvs 4 -Rebuild
```

Record deterministic demonstrations, then run the five-stage recurrent curriculum with behavioral cloning plus PPO:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Training\scripts\record_demonstrations.ps1 `
  -Role combined -Steps 20000 -Rebuild

powershell -NoProfile -ExecutionPolicy Bypass -File .\Training\scripts\train.ps1 `
  -Role combined -Stages @(1,2,3,4,5) -SchemaVersion 3 `
  -ConfigPath .\Training\configs\imitation\combined.yaml `
  -RunIdPrefix evolife_v3 -NumEnvs 4
```

Without demonstrations, omit `-ConfigPath`; `train.ps1` selects `configs/curriculum_v3`. Full training time depends on both GPU learning updates and CPU-side Unity simulation throughput. The completed legacy run on this machine suggests roughly 5–10 hours for the first five-stage recurrent-v3 run with four environments; measure stage 1 before committing to the upper end. The 30–60 minute quick profile is the required pipeline sanity check, not a production-quality policy.

Legacy v2 checkpoints remain evaluable because external evaluation defaults to schema v2 and retains the original 128×2 feed-forward trainer definition.

## Visual evaluation

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Training\scripts\evaluate.ps1 `
  -Stage 5 -Seed 42 -SimulationSeconds 120 -TimeScale 1 `
  -RunId evolife_gpu_v1_stage4 -Visual
```

Camera keys are F1 overview, F2 free flight, F3 animal follow, F4 herd follow, and F5 cinematic hunt. The result JSON includes deep-water violation fraction, longest water violation, stalled-navigation fraction, and steady-state 99th-percentile frame time.

The presentation uses project-owned URP assets under `Assets/EvoLife/Settings`, GPU-instanced stylized materials, extended terrain, animated water, and telemetry-ready animation parameters (`Speed`, `TurnRate`, and `Moving`). Root motion remains disabled.
