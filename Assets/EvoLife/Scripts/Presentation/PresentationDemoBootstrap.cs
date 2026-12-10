using System.Collections.Generic;
using UnityEngine;
using EvoLife.Common;
using EvoLife.AI;
using EvoLife.Creatures;
using EvoLife.Environment;
using EvoLife.Simulation;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Wires the presentation demo scene: creature/resource templates, biome layout,
    /// lighting hook, and simulation tickables. Does not create a camera controller or HUD.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class PresentationDemoBootstrap : MonoBehaviour
    {
        [SerializeField] SimulationClock clock;
        [SerializeField] SimulationRunner runner;
        [SerializeField] PopulationTracker population;
        [SerializeField] CreatureLifecycleHub lifecycleHub;
        [SerializeField] CreatureSpawner spawner;
        [SerializeField] ReproductionSystem reproduction;
        [SerializeField] EcosystemManager ecosystem;
        [SerializeField] EnvironmentalCreatureBridge environmentalCreatures;
        [SerializeField] TrainingRespawnController trainingRespawn;
        [SerializeField] ResourceRegistry registry;
        [SerializeField] ResourceManager resourceManager;
        [SerializeField] DayNightManager dayNight;
        [SerializeField] SeasonManager seasons;
        [SerializeField] EnvironmentalEventManager events;
        [SerializeField] PresentationWorldBuilder worldBuilder;
        [SerializeField] DayNightLightingPresenter lighting;
        [SerializeField] PresentationAtmosphere atmosphere;
        [SerializeField] SeasonPresentationAdapter seasonPresentation;
        [SerializeField] EnvironmentalEventVisualAdapter eventVisuals;
        [SerializeField] BiomeGroundPresenter ground;
        [SerializeField] Light sun;
        [SerializeField] Transform worldRoot;
        [SerializeField] int herbivores = 64;
        [SerializeField] int predators = 8;
        [SerializeField] bool fullLoadBenchmark;
        [SerializeField] GameObject herbivorePrefabOverride;
        [SerializeField] GameObject predatorPrefabOverride;
        [SerializeField] GameObject plantPrefabOverride;
        [SerializeField] GameObject waterPrefabOverride;
        [SerializeField] PresentationPolicyCatalog policyCatalog;

        bool wired;
        DemoPolicyMode activePolicy = DemoPolicyMode.ScriptedBaseline;

        public bool IsWired => wired;

        void Awake()
        {
            RestoreShowcaseFullscreen();

            if (policyCatalog == null)
                policyCatalog = PresentationPolicyCatalog.LoadDefault();

            var commandPolicy = CommandLineString("-evolifeDemoPolicy", "");
            var headlessLaunch = Application.isBatchMode;
#if UNITY_EDITOR
            headlessLaunch &= !DemoLaunchState.ForceInteractiveSelectionForTests;
#endif
            if (headlessLaunch || !string.IsNullOrWhiteSpace(commandPolicy))
            {
                var mode = string.Equals(commandPolicy, "ppo", System.StringComparison.OrdinalIgnoreCase)
                    || string.Equals(commandPolicy, "learned", System.StringComparison.OrdinalIgnoreCase)
                    ? DemoPolicyMode.LearnedPpo
                    : DemoPolicyMode.ScriptedBaseline;
                DemoLaunchState.Select(new DemoLaunchOptions(
                    mode,
                    CommandLineInt("-evolifeDemoSeed", 42),
                    Application.isBatchMode ? DemoLaunchPurpose.Evaluation : DemoLaunchPurpose.Showcase));
            }

            var waitsForInteractiveSelection = !DemoLaunchState.HasSelection
                && !headlessLaunch
                && string.IsNullOrWhiteSpace(commandPolicy);
            if (waitsForInteractiveSelection)
            {
                // Keep one-shot Start methods dormant until the user chooses a policy.
                // Otherwise Unity builds the serialized 20-unit placeholder world and
                // misses founder spawning before Wire configures the full demo.
                ResolveReferences();
                if (worldBuilder != null) worldBuilder.enabled = false;
                if (ecosystem != null) ecosystem.enabled = false;
            }

            var launcher = GetComponent<DemoPolicyLauncher>() ?? gameObject.AddComponent<DemoPolicyLauncher>();
            launcher.Configure(this, policyCatalog, !DemoLaunchState.HasSelection && !headlessLaunch);
            if (DemoLaunchState.HasSelection || headlessLaunch) Wire();
        }

        static void RestoreShowcaseFullscreen()
        {
#if !UNITY_EDITOR
            if (Application.isBatchMode || HasCommandLineOption("-screen-fullscreen")) return;
            var display = Display.main;
            Screen.SetResolution(
                Mathf.Max(1, display.systemWidth),
                Mathf.Max(1, display.systemHeight),
                FullScreenMode.FullScreenWindow);
#endif
        }

        static bool HasCommandLineOption(string option)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length; i++)
                if (string.Equals(args[i], option, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public void Wire()
        {
            if (wired)
            {
                return;
            }

            ResolveReferences();
            if (GetComponent<CarcassCensus>() == null)
            {
                gameObject.AddComponent<CarcassCensus>();
            }
            var templates = EnsureTemplates();
            var runtime = EnsureRuntimeFolders();
            var config = ScriptableObject.CreateInstance<SimulationConfig>();
            var launch = DemoLaunchState.HasSelection
                ? DemoLaunchState.Current
                : new DemoLaunchOptions(DemoPolicyMode.ScriptedBaseline, config.RandomSeed, DemoLaunchPurpose.Evaluation);
            var requestedSeed = CommandLineInt("-evolifeDemoSeed", launch.Seed);
            var demoExperiment = config.ToExperimentConfiguration();
            demoExperiment.RandomSeed = requestedSeed;
            activePolicy = launch.Policy;
            var modelError = policyCatalog == null ? "No PresentationPolicyCatalog was found." : null;
            if (activePolicy == DemoPolicyMode.LearnedPpo
                && (policyCatalog == null || !policyCatalog.IsReadyForInference(out modelError)))
            {
                Debug.LogWarning("PPO presentation mode unavailable; using scripted baseline. " + modelError);
                activePolicy = DemoPolicyMode.ScriptedBaseline;
            }
            var policyKind = activePolicy == DemoPolicyMode.LearnedPpo
                ? AgentPolicyKind.LearnedPpo
                : AgentPolicyKind.ScriptedBaseline;
            demoExperiment.HerbivorePolicy = policyKind;
            demoExperiment.PredatorPolicy = policyKind;
            demoExperiment.ModelId = activePolicy == DemoPolicyMode.LearnedPpo && policyCatalog != null
                ? policyCatalog.TrainingRun + "/" + policyCatalog.CheckpointStep
                : "scripted-baseline";
            // Generated predator and prey speed ranges overlap. A modest demo-only bias
            // lets a coordinated chase close without touching training configuration.
            demoExperiment.PredatorSpeedBias = EcosystemWorldLayout.PresentationPredatorSpeedBias;
            config.ApplyExperiment(demoExperiment);
            var herbivoreCount = fullLoadBenchmark ? 80 : Mathf.Max(0, herbivores);
            var predatorCount = fullLoadBenchmark ? 12 : Mathf.Max(0, predators);
            config.SetInitialPopulation(herbivoreCount, predatorCount);
            config.Ecosystem.Mode = EcosystemMode.Persistent;
            config.Ecosystem.TrainingRespawnEnabled = false;
            config.Ecosystem.FounderSpawnRadius = 12f;
            // Uncapped: ReproductionSystem.IsAtCap treats a non-positive cap as no limit, so
            // population is bounded by biology (forage, water, predation, age) rather than by
            // an arbitrary ceiling. Growth is therefore unbounded by design — see the note in
            // PRESENTATION.md about 80/12 being presentation defaults, not performance limits.
            config.Ecosystem.MaxHerbivores = 0;
            config.Ecosystem.MaxPredators = 0;
            WorldBoundsState.Configure(Vector3.zero, EcosystemWorldLayout.PlayableRadius);

            var vitals = ScriptableObject.CreateInstance<SpeciesVitalsDefinition>();
            var seeds = config.ToExperimentConfiguration().Seeds;
            var layout = EcosystemWorldLayout.CreateSeededLayout(
                seeds.WaterPlacement,
                seeds.PlantPlacement,
                seeds.FounderPositions,
                fullLoadBenchmark);
            DemoWorldFingerprint.Capture(requestedSeed, layout);
            EnsureShowcasePresentation(layout.WaterSites);
            if (resourceManager != null)
            {
                var waterPositions = layout.WaterPositions();
                resourceManager.Configure(
                    registry != null ? registry : resourceManager.Registry,
                    DemoBiomeLayout.CreateSpawnSettings(seeds.PlantPlacement),
                    DemoBiomeLayout.CreateZones(),
                    waterPositions.Count,
                    waterPositions,
                    layout.FoodPatches,
                    seeds.WaterPlacement);
                resourceManager.SetPresentationPrefabs(templates.Plant, templates.Water);
                resourceManager.PlaceOnStart = false;
            }

            if (spawner != null)
            {
                spawner.Configure(population, lifecycleHub, reproduction, vitals);
                // Founders span ages but retain a finite natural lifespan beyond the
                // ten-day acceptance horizon. Offspring genomes remain unconstrained.
                spawner.SetFounderStability(0.18f, 0.38f, 2400f);
                spawner.SetRuntimeParents(runtime.Herbivores, runtime.Predators);
                spawner.Spawned -= OnCreatureSpawned;
                spawner.Spawned += OnCreatureSpawned;
            }

            if (ecosystem != null)
            {
                ecosystem.Configure(
                    config,
                    clock,
                    spawner,
                    population,
                    lifecycleHub,
                    reproduction,
                    trainingRespawn,
                    templates.Herbivore,
                    templates.Predator,
                    resourceManager,
                    dayNight,
                    events,
                    environmentalCreatures);
                // Bootstrap initializes explicitly so interactive and command-line launch
                // use one deterministic path and never depend on Start ordering.
                ecosystem.ApplyEnvironmentOnStart = false;
                ecosystem.SpawnFoundersOnStart = false;
                ecosystem.SetFounderClusters(layout.AllClusters());
            }

            if (runner != null)
            {
                runner.Configure(clock, config);
                if (lifecycleHub != null)
                {
                    runner.RegisterTickable(lifecycleHub);
                }

                if (resourceManager != null)
                {
                    runner.RegisterTickable(resourceManager);
                }

                if (dayNight != null)
                {
                    runner.RegisterTickable(dayNight);
                }

                if (seasons != null)
                {
                    runner.RegisterTickable(seasons);
                }

                if (events != null)
                {
                    runner.RegisterTickable(events);
                }

                if (trainingRespawn != null)
                {
                    runner.RegisterTickable(trainingRespawn);
                }
            }

            if (lighting != null)
            {
                lighting.BindSun(sun);
                dayNight?.BindLightingHook(lighting);
            }
            if (atmosphere != null)
            {
                atmosphere.BindSun(sun);
                dayNight?.BindLightingHook(atmosphere);
            }

            var motes = GetComponent<AmbientMotePresenter>();
            if (motes != null)
            {
                dayNight?.BindLightingHook(motes);
            }

            seasonPresentation?.Bind(seasons, ground, sun);

            if (worldBuilder != null)
            {
                worldBuilder.Bind(resourceManager, worldRoot, ground, eventVisuals);
            }

            if (eventVisuals != null)
            {
                eventVisuals.Bind(events, ground, atmosphere, worldRoot);
            }

            var behaviorMonitor = GetComponent<BehaviorTelemetryMonitor>()
                ?? gameObject.AddComponent<BehaviorTelemetryMonitor>();
            behaviorMonitor.Configure(
                clock,
                dayNight,
                lifecycleHub,
                population,
                requestedSeed,
                activePolicy,
                CommandLineString("-evolifeBehaviorReport", ""));

            var soakDays = CommandLineInt("-evolifeSoakDays", 0);
            if (soakDays > 0)
            {
                var audit = GetComponent<DemoSoakAudit>() ?? gameObject.AddComponent<DemoSoakAudit>();
                audit.Configure(
                    requestedSeed,
                    soakDays,
                    CommandLineFloat("-evolifeSoakScale", 20f),
                    clock,
                    dayNight,
                    population,
                    lifecycleHub,
                    resourceManager,
                    config.Ecosystem.MaxHerbivores,
                    config.Ecosystem.MaxPredators);
            }

            var captureDirectory = CommandLineString("-evolifeCaptureDir", "");
            if (!Application.isBatchMode && !string.IsNullOrWhiteSpace(captureDirectory))
            {
                var capture = GetComponent<DemoObservationCapture>()
                    ?? gameObject.AddComponent<DemoObservationCapture>();
                capture.Configure(captureDirectory);
            }

            var nightStillsDirectory = CommandLineString("-evolifeNightStills", "");
            if (!string.IsNullOrWhiteSpace(nightStillsDirectory))
            {
                var nightStills = GetComponent<NightMoonStillsCapture>()
                    ?? gameObject.AddComponent<NightMoonStillsCapture>();
                nightStills.Configure(nightStillsDirectory);
            }

            wired = true;
            if (ecosystem != null)
            {
                ecosystem.ApplyExperimentSettings();
                ecosystem.ApplyStandaloneEnvironment();
                ecosystem.SpawnFounders();
                ecosystem.enabled = true;
            }
            if (worldBuilder != null)
            {
                worldBuilder.Build();
                worldBuilder.enabled = true;
            }

            if (population == null || population.HerbivoreCount <= 0 || population.PredatorCount <= 0)
            {
                Debug.LogError("EvoLife demo initialization failed: expected non-zero herbivore and predator founders.");
            }
            else
            {
                var census = resourceManager != null ? resourceManager.CaptureCensus() : default;
                Debug.Log(
                    "EVOLIFE_DEMO_READY policy=" + activePolicy
                    + " seed=" + requestedSeed
                    + " herbivores=" + population.HerbivoreCount
                    + " predators=" + population.PredatorCount
                    + " plants=" + census.PlantCount
                    + " waters=" + census.WaterSourceCount
                    + " world_radius=" + (resourceManager != null ? resourceManager.SpawnSettings.WorldRadius : 0f)
                    + " ground_meshes=" + (worldBuilder != null && worldBuilder.Ground != null
                        ? worldBuilder.Ground.GroundCount : 0));
            }
        }

        static string CommandLineString(string name, string fallback)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (var i = 0; i + 1 < args.Length; i++)
                if (string.Equals(args[i], name, System.StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return fallback;
        }

        static int CommandLineInt(string name, int fallback)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (var i = 0; i + 1 < args.Length; i++)
                if (string.Equals(args[i], name, System.StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(args[i + 1], out var value)) return value;
            return fallback;
        }

        static float CommandLineFloat(string name, float fallback)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (var i = 0; i + 1 < args.Length; i++)
                if (string.Equals(args[i], name, System.StringComparison.OrdinalIgnoreCase)
                    && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var value)) return value;
            return fallback;
        }

        void OnDestroy()
        {
            if (spawner != null) spawner.Spawned -= OnCreatureSpawned;
        }

        void OnCreatureSpawned(GameObject instance)
        {
            if (instance == null) return;
            if (!Application.isBatchMode && instance.GetComponent<CreatureVfxPresenter>() == null)
                instance.AddComponent<CreatureVfxPresenter>();
            var parentFollow = instance.GetComponent<JuvenileParentFollowPresenter>();
            if (parentFollow == null)
            {
                parentFollow = instance.AddComponent<JuvenileParentFollowPresenter>();
            }

            parentFollow.BindLifecycle(lifecycleHub);
            var identity = instance.GetComponent<CreatureIdentity>();
            var vitals = instance.GetComponent<CreatureVitals>();
            if (vitals != null)
            {
                // Keep critical needs and their planner response fully visible, but
                // prevent a short run of failed hunts or a missed water approach from
                // removing half the showcase population within two seasons.
                var predator = identity != null && identity.Role == CreatureRole.Predator;
                vitals.ApplyCriticalNeedDamageScale(
                    predator ? 0.35f : 0.65f,
                    predator ? 0.45f : 0.65f);
            }
            var brain = instance.GetComponent<CreatureBrain>();
            brain?.SetObservationSchemaVersion(CreatureObservationSchemaV4.Version);
            var locomotion = instance.GetComponent<PlanarMoveActionExecutor>();
            locomotion?.ConfigureDemoNavigation(false, false);
            var intent = instance.GetComponent<EcologicalIntentController>();
            intent?.ConfigureDemoEscapeAssist(false);
            if (activePolicy == DemoPolicyMode.LearnedPpo && policyCatalog != null)
            {
                var agent = instance.GetComponent<EvoLifeCreatureAgent>();
                var error = identity == null ? "CreatureIdentity is missing." : null;
                if (identity == null || !policyCatalog.TryConfigure(agent, identity.Role, out error))
                {
                    Debug.LogError("Could not configure presentation PPO for " + instance.name + ": " + error);
                    brain?.SetPolicyKind(AgentPolicyKind.ScriptedBaseline);
                }
            }
            if (!Application.isBatchMode
                && instance.GetComponentInChildren<CreatureAnimationPresenter>(true) == null)
            {
                var animator = instance.GetComponentInChildren<Animator>(true);
                instance.AddComponent<CreatureAnimationPresenter>().Configure(animator);
            }
        }

        void EnsureShowcasePresentation(IReadOnlyList<WaterSiteSpec> waterSites = null)
        {
            if (Application.isBatchMode) return;
            var cam = Camera.main;
            if (cam != null && cam.GetComponent<EcosystemCameraDirector>() == null)
                cam.gameObject.AddComponent<EcosystemCameraDirector>();
            var labels = GetComponent<BiomeWorldLabels>() ?? gameObject.AddComponent<BiomeWorldLabels>();
            labels.Build(waterSites);
            labels.SetVisible(false);
            if (GetComponent<PresentationPostProcessing>() == null)
                gameObject.AddComponent<PresentationPostProcessing>();
            atmosphere = GetComponent<PresentationAtmosphere>() ?? gameObject.AddComponent<PresentationAtmosphere>();
            if (GetComponent<AmbientWildlifePresenter>() == null)
                gameObject.AddComponent<AmbientWildlifePresenter>();
            if (GetComponent<AmbientMotePresenter>() == null)
                gameObject.AddComponent<AmbientMotePresenter>();
        }

        void ResolveReferences()
        {
            clock = clock != null ? clock : GetComponent<SimulationClock>() ?? FindObjectOfType<SimulationClock>();
            runner = runner != null ? runner : GetComponent<SimulationRunner>() ?? FindObjectOfType<SimulationRunner>();
            population = population != null ? population : GetComponent<PopulationTracker>() ?? FindObjectOfType<PopulationTracker>();
            lifecycleHub = lifecycleHub != null ? lifecycleHub : GetComponent<CreatureLifecycleHub>() ?? FindObjectOfType<CreatureLifecycleHub>();
            spawner = spawner != null ? spawner : GetComponent<CreatureSpawner>() ?? FindObjectOfType<CreatureSpawner>();
            reproduction = reproduction != null ? reproduction : GetComponent<ReproductionSystem>() ?? FindObjectOfType<ReproductionSystem>();
            ecosystem = ecosystem != null ? ecosystem : GetComponent<EcosystemManager>() ?? FindObjectOfType<EcosystemManager>();
            environmentalCreatures = environmentalCreatures != null ? environmentalCreatures : GetComponent<EnvironmentalCreatureBridge>() ?? FindObjectOfType<EnvironmentalCreatureBridge>();
            trainingRespawn = trainingRespawn != null ? trainingRespawn : GetComponent<TrainingRespawnController>() ?? FindObjectOfType<TrainingRespawnController>();
            registry = registry != null ? registry : FindObjectOfType<ResourceRegistry>();
            resourceManager = resourceManager != null ? resourceManager : FindObjectOfType<ResourceManager>();
            dayNight = dayNight != null ? dayNight : FindObjectOfType<DayNightManager>();
            seasons = seasons != null ? seasons : FindObjectOfType<SeasonManager>();
            if (seasons == null)
            {
                seasons = gameObject.AddComponent<SeasonManager>();
                seasons.Configure(300f, SeasonKind.Spring);
            }
            events = events != null ? events : FindObjectOfType<EnvironmentalEventManager>();
            worldBuilder = worldBuilder != null ? worldBuilder : GetComponent<PresentationWorldBuilder>() ?? FindObjectOfType<PresentationWorldBuilder>();
            lighting = lighting != null ? lighting : GetComponent<DayNightLightingPresenter>() ?? FindObjectOfType<DayNightLightingPresenter>();
            atmosphere = atmosphere != null ? atmosphere : GetComponent<PresentationAtmosphere>() ?? FindObjectOfType<PresentationAtmosphere>();
            seasonPresentation = seasonPresentation != null
                ? seasonPresentation
                : GetComponent<SeasonPresentationAdapter>() ?? gameObject.AddComponent<SeasonPresentationAdapter>();
            eventVisuals = eventVisuals != null ? eventVisuals : GetComponent<EnvironmentalEventVisualAdapter>() ?? FindObjectOfType<EnvironmentalEventVisualAdapter>();
            ground = ground != null ? ground : GetComponent<BiomeGroundPresenter>() ?? FindObjectOfType<BiomeGroundPresenter>();
            if (sun == null)
            {
                var lights = FindObjectsOfType<Light>();
                for (var i = 0; i < lights.Length; i++)
                {
                    // The night key is spawned at runtime by the lighting presenter; never
                    // let a re-resolve adopt it as the sun.
                    if (lights[i] == null || lights[i].name == DayNightLightingPresenter.MoonLightName) continue;
                    sun = lights[i];
                    break;
                }
            }

            if (worldRoot == null)
            {
                var found = GameObject.Find("EvoLifeDemo/World/Decor")
                    ?? GameObject.Find("WorldPresentation")
                    ?? GameObject.Find("Decor");
                worldRoot = found != null ? found.transform : transform;
            }
        }

        Templates EnsureTemplates()
        {
            var holder = new GameObject("PresentationTemplates");
            holder.transform.SetParent(transform, false);
            holder.SetActive(false);

            var herbivore = herbivorePrefabOverride != null
                ? herbivorePrefabOverride
                : CreaturePresentationFactory.CreateTemplate(CreatureRole.Herbivore, holder.transform);
            var predator = predatorPrefabOverride != null
                ? predatorPrefabOverride
                : CreaturePresentationFactory.CreateTemplate(CreatureRole.Predator, holder.transform);
            var plant = plantPrefabOverride != null
                ? plantPrefabOverride
                : ResourcePresentationFactory.CreatePlantTemplate(holder.transform);
            var water = waterPrefabOverride != null
                ? waterPrefabOverride
                : ResourcePresentationFactory.CreateWaterTemplate(holder.transform);

            herbivore.name = "HerbivoreTemplate";
            predator.name = "PredatorTemplate";
            return new Templates(herbivore, predator, plant, water);
        }

        RuntimeFolders EnsureRuntimeFolders()
        {
            var runtime = GameObject.Find("Runtime") ?? new GameObject("Runtime");
            var creatures = GameObject.Find("RuntimeCreatures") ?? GameObject.Find("Runtime/Creatures");
            if (creatures == null) creatures = new GameObject("Creatures");
            creatures.name = "Creatures";
            creatures.transform.SetParent(runtime.transform, true);

            var resourcesRoot = runtime.transform.Find("Resources");
            if (resourcesRoot == null)
            {
                resourcesRoot = new GameObject("Resources").transform;
                resourcesRoot.SetParent(runtime.transform, false);
            }
            var vfxRoot = runtime.transform.Find("VFX");
            if (vfxRoot == null)
            {
                vfxRoot = new GameObject("VFX").transform;
                vfxRoot.SetParent(runtime.transform, false);
            }
            if (!Application.isBatchMode && vfxRoot.GetComponent<CreatureVfxPool>() == null)
                vfxRoot.gameObject.AddComponent<CreatureVfxPool>();

            var herbivores = creatures.transform.Find("Herbivores");
            if (herbivores == null)
            {
                herbivores = new GameObject("Herbivores").transform;
                herbivores.SetParent(creatures.transform, false);
            }

            var predators = creatures.transform.Find("Predators");
            if (predators == null)
            {
                predators = new GameObject("Predators").transform;
                predators.SetParent(creatures.transform, false);
            }

            return new RuntimeFolders(herbivores, predators);
        }

        readonly struct RuntimeFolders
        {
            public RuntimeFolders(Transform herbivores, Transform predators)
            {
                Herbivores = herbivores;
                Predators = predators;
            }

            public Transform Herbivores { get; }
            public Transform Predators { get; }
        }

        readonly struct Templates
        {
            public Templates(GameObject herbivore, GameObject predator, GameObject plant, GameObject water)
            {
                Herbivore = herbivore;
                Predator = predator;
                Plant = plant;
                Water = water;
            }

            public GameObject Herbivore { get; }
            public GameObject Predator { get; }
            public GameObject Plant { get; }
            public GameObject Water { get; }
        }
    }
}
