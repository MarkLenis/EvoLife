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

        bool wired;

        void Awake() => Wire();

        public void Wire()
        {
            if (wired)
            {
                return;
            }

            ResolveReferences();
            EnsureShowcasePresentation();
            if (GetComponent<CarcassCensus>() == null)
            {
                gameObject.AddComponent<CarcassCensus>();
            }
            var templates = EnsureTemplates();
            var runtime = EnsureRuntimeFolders();
            var config = ScriptableObject.CreateInstance<SimulationConfig>();
            var requestedSeed = CommandLineInt("-evolifeDemoSeed", config.RandomSeed);
            var demoExperiment = config.ToExperimentConfiguration();
            demoExperiment.RandomSeed = requestedSeed;
            // Generated predator and prey speed ranges overlap. A modest demo-only bias
            // lets a coordinated chase close without touching training configuration.
            demoExperiment.PredatorSpeedBias = 0.85f;
            config.ApplyExperiment(demoExperiment);
            var herbivoreCount = fullLoadBenchmark ? 80 : Mathf.Max(0, herbivores);
            var predatorCount = fullLoadBenchmark ? 12 : Mathf.Max(0, predators);
            config.SetInitialPopulation(herbivoreCount, predatorCount);
            config.Ecosystem.Mode = EcosystemMode.Persistent;
            config.Ecosystem.TrainingRespawnEnabled = false;
            config.Ecosystem.FounderSpawnRadius = 12f;
            config.Ecosystem.MaxHerbivores = 80;
            config.Ecosystem.MaxPredators = 12;
            WorldBoundsState.Configure(Vector3.zero, EcosystemWorldLayout.PlayableRadius);

            var vitals = ScriptableObject.CreateInstance<SpeciesVitalsDefinition>();
            if (resourceManager != null)
            {
                var seeds = config.ToExperimentConfiguration().Seeds;
                var waterPositions = DemoBiomeLayout.WaterPositions();
                resourceManager.Configure(
                    registry != null ? registry : resourceManager.Registry,
                    DemoBiomeLayout.CreateSpawnSettings(seeds.PlantPlacement),
                    DemoBiomeLayout.CreateZones(),
                    waterPositions.Count,
                    waterPositions,
                    EcosystemWorldLayout.FoodPatches,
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
                ecosystem.ApplyEnvironmentOnStart = true;
                ecosystem.SpawnFoundersOnStart = true;
                var clusters = new List<FounderClusterSpec>();
                clusters.AddRange(EcosystemWorldLayout.CreateHerbivoreClusters(fullLoadBenchmark));
                clusters.AddRange(EcosystemWorldLayout.CreatePredatorClusters(fullLoadBenchmark));
                ecosystem.SetFounderClusters(clusters);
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

            seasonPresentation?.Bind(seasons, ground, sun);

            if (worldBuilder != null)
            {
                worldBuilder.Bind(resourceManager, worldRoot, ground, eventVisuals);
            }

            if (eventVisuals != null)
            {
                eventVisuals.Bind(events, ground);
            }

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

            wired = true;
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

        static void OnCreatureSpawned(GameObject instance)
        {
            if (instance == null || Application.isBatchMode) return;
            if (instance.GetComponent<CreatureVfxPresenter>() == null)
                instance.AddComponent<CreatureVfxPresenter>();
            var locomotion = instance.GetComponent<PlanarMoveActionExecutor>();
            locomotion?.ConfigureDemoNavigation(true, true);
            var intent = instance.GetComponent<EcologicalIntentController>();
            intent?.ConfigureDemoEscapeAssist(true);
            if (instance.GetComponentInChildren<CreatureAnimationPresenter>(true) == null)
            {
                var animator = instance.GetComponentInChildren<Animator>(true);
                instance.AddComponent<CreatureAnimationPresenter>().Configure(animator);
            }
        }

        void EnsureShowcasePresentation()
        {
            if (Application.isBatchMode) return;
            var cam = Camera.main;
            if (cam != null && cam.GetComponent<EcosystemCameraDirector>() == null)
                cam.gameObject.AddComponent<EcosystemCameraDirector>();
            var labels = GetComponent<BiomeWorldLabels>() ?? gameObject.AddComponent<BiomeWorldLabels>();
            labels.Build();
            labels.SetVisible(false);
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
            seasonPresentation = seasonPresentation != null
                ? seasonPresentation
                : GetComponent<SeasonPresentationAdapter>() ?? gameObject.AddComponent<SeasonPresentationAdapter>();
            eventVisuals = eventVisuals != null ? eventVisuals : GetComponent<EnvironmentalEventVisualAdapter>() ?? FindObjectOfType<EnvironmentalEventVisualAdapter>();
            ground = ground != null ? ground : GetComponent<BiomeGroundPresenter>() ?? FindObjectOfType<BiomeGroundPresenter>();
            if (sun == null)
            {
                sun = FindObjectOfType<Light>();
            }

            if (worldRoot == null)
            {
                var found = GameObject.Find("WorldPresentation");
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
            var creatures = GameObject.Find("RuntimeCreatures");
            if (creatures == null)
            {
                creatures = new GameObject("RuntimeCreatures");
            }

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
