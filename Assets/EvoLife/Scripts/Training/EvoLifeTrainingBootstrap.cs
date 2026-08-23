using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using EvoLife.AI;
using EvoLife.Common;
using EvoLife.Creatures;
using EvoLife.Environment;
using EvoLife.Genetics;
using EvoLife.Presentation;
using EvoLife.Simulation;
#if EVOLIFE_MLAGENTS
using Unity.MLAgents.Demonstrations;
using Unity.MLAgents.Policies;
#endif

namespace EvoLife.Training
{
    /// <summary>
    /// Creates a deterministic, presentation-free ML-Agents environment at runtime.
    /// Command-line arguments select curriculum stage, focus, and seed so the same player
    /// build can train herbivores, predators, or both without manual scene edits.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class EvoLifeTrainingBootstrap : MonoBehaviour
    {
        const float TrainingWorldRadius = 16f;
        bool initialized;
        bool externalEvaluation;
        bool visualEvaluation;
        bool productionWorld;
        bool recordDemonstrations;
        string demonstrationDirectory;
        int demonstrationSteps;

        public int Stage { get; private set; }
        public TrainingCurriculumFocus Focus { get; private set; }
        public int Seed { get; private set; }
        public int ObservationSchemaVersion { get; private set; }

        void Awake()
        {
            InitializeFromCommandLine(System.Environment.GetCommandLineArgs());
        }

        public void InitializeFromCommandLine(string[] args)
        {
            if (initialized)
            {
                return;
            }

            Stage = ParseInt(ReadArgument(args, "--evolife-stage", "1"), 1, 1, 6);
            Focus = ParseFocus(ReadArgument(args, "--evolife-focus", "combined"));
            Seed = ParseInt(ReadArgument(args, "--evolife-seed", "42"), 42, int.MinValue, int.MaxValue);
            externalEvaluation = ParseBool(ReadArgument(args, "--evolife-external-evaluation", "false"));
            visualEvaluation = ParseBool(ReadArgument(args, "--evolife-visual", "false"));
            productionWorld = visualEvaluation
                || ParseBool(ReadArgument(args, "--evolife-production-world", "false"));
            ObservationSchemaVersion = ParseInt(
                ReadArgument(args, "--evolife-schema-version", externalEvaluation ? "2" : "3"),
                externalEvaluation ? 2 : 3,
                2,
                3);
            recordDemonstrations = ParseBool(ReadArgument(args, "--evolife-record-demonstrations", "false"));
            demonstrationDirectory = ReadArgument(args, "--evolife-demonstration-directory", "Training/Demonstrations");
            demonstrationSteps = ParseInt(ReadArgument(args, "--evolife-demonstration-steps", "20000"), 20000, 100, 500000);
            if (recordDemonstrations)
            {
                Time.timeScale = ParseFloat(ReadArgument(args, "--evolife-time-scale", "20"), 20f, 1f, 100f);
            }

            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            WorldBoundsState.Configure(
                Vector3.zero,
                productionWorld ? EcosystemWorldLayout.PlayableRadius : TrainingWorldRadius);
            BuildRuntime();
            initialized = true;

            Debug.Log(
                "EvoLife training arena ready. stage=" + Stage
                + " focus=" + Focus
                + " seed=" + Seed
                + " observations=" + (ObservationSchemaVersion >= 3 ? CreatureObservationSchemaV3.Size : CreatureObservationSchema.Size)
                + " continuousTrainer=" + (!externalEvaluation && Stage >= 5)
                + " continuousActions=" + CreatureActionSchema.ContinuousCount
                + " discreteBranch=" + CreatureActionSchema.InteractionBranchSize);
        }

        void BuildRuntime()
        {
            var experiment = TrainingCurriculum.Create(Stage, Focus);
            experiment.RandomSeed = Seed;
            if (!externalEvaluation && Stage >= 5)
            {
                TrainingCurriculum.PrepareForContinuousTrainer(experiment);
            }
            if (productionWorld && Focus == TrainingCurriculumFocus.Combined)
            {
                experiment.SetInitialPopulation(80, 12);
                // Leave demographic headroom so courtship can result in recruitment
                // before mortality; the initial benchmark remains exactly 80/12.
                experiment.MaxHerbivores = 96;
                experiment.MaxPredators = 16;
            }
            if (externalEvaluation)
            {
                experiment.ModelId = ReadArgument(
                    System.Environment.GetCommandLineArgs(),
                    "--evolife-model-id",
                    "external-frozen-checkpoint");
            }
            var config = ScriptableObject.CreateInstance<SimulationConfig>();
            config.name = "RuntimeTrainingConfig";
            config.ApplyExperiment(experiment);

            var clock = gameObject.AddComponent<SimulationClock>();
            var runner = gameObject.AddComponent<SimulationRunner>();
            var population = gameObject.AddComponent<PopulationTracker>();
            var lifecycle = gameObject.AddComponent<CreatureLifecycleHub>();
            var spawner = gameObject.AddComponent<CreatureSpawner>();
            var reproduction = gameObject.AddComponent<ReproductionSystem>();
            if (productionWorld)
            {
                reproduction.Settings.MaturityAgeSeconds = 180f;
                reproduction.Settings.MinAgeFraction = 0.18f;
                reproduction.Settings.CooldownSeconds = 600f;
                reproduction.Settings.EnergyCost = 20f;
            }
            var respawn = gameObject.AddComponent<TrainingRespawnController>();
            var environmentalCreatures = gameObject.AddComponent<EnvironmentalCreatureBridge>();

            var environmentRoot = new GameObject("TrainingEnvironment");
            environmentRoot.transform.SetParent(transform, false);
            var registry = environmentRoot.AddComponent<ResourceRegistry>();
            var resources = environmentRoot.AddComponent<ResourceManager>();
            var dayNight = environmentRoot.AddComponent<DayNightManager>();
            var seasons = environmentRoot.AddComponent<SeasonManager>();
            seasons.Configure(ParseFloat(
                ReadArgument(System.Environment.GetCommandLineArgs(), "--evolife-season-seconds", "300"),
                300f,
                20f,
                3600f));
            var events = environmentRoot.AddComponent<EnvironmentalEventManager>();

            var spawnSettings = productionWorld
                ? EcosystemWorldLayout.CreateSpawnSettings(experiment.Seeds.PlantPlacement)
                : new PlantSpawnSettings
            {
                Seed = experiment.Seeds.PlantPlacement,
                WorldRadius = TrainingWorldRadius,
                DefaultDensity = ExperimentEnvironmentApplicator.BaselinePlantDensity,
                MinSeparation = 1.25f,
                DefaultCapacity = ExperimentEnvironmentApplicator.BaselinePlantCapacity,
                DefaultRemaining = ExperimentEnvironmentApplicator.BaselinePlantCapacity,
                DefaultRegenPerSecond = ExperimentEnvironmentApplicator.BaselineRegenPerSecond,
                DefaultRegenDelaySeconds = 1f,
                MaxPlacementAttempts = 32
            };
            resources.Configure(
                registry,
                spawnSettings,
                productionWorld ? EcosystemWorldLayout.CreateLobes() : null,
                waterCount: productionWorld ? EcosystemWorldLayout.WaterSites.Count : 6,
                waterSites: productionWorld ? WaterPositions() : null,
                patches: productionWorld ? EcosystemWorldLayout.FoodPatches : null,
                waterSeed: experiment.Seeds.WaterPlacement);
            resources.PlaceOnStart = false;

            var templateRoot = new GameObject("TrainingTemplates");
            templateRoot.transform.SetParent(transform, false);
            templateRoot.SetActive(false);
            var herbivoreTemplate = CreateCreatureTemplate(CreatureRole.Herbivore, templateRoot.transform);
            var predatorTemplate = CreateCreatureTemplate(CreatureRole.Predator, templateRoot.transform);

            var runtimeRoot = new GameObject("RuntimeCreatures");
            runtimeRoot.transform.SetParent(transform, false);
            var herbivores = new GameObject("Herbivores").transform;
            herbivores.SetParent(runtimeRoot.transform, false);
            var predators = new GameObject("Predators").transform;
            predators.SetParent(runtimeRoot.transform, false);

            var vitals = ScriptableObject.CreateInstance<SpeciesVitalsDefinition>();
            vitals.name = "RuntimeTrainingVitals";
            lifecycle.Bind(population);
            spawner.Configure(population, lifecycle, reproduction, vitals);
            spawner.SetRuntimeParents(herbivores, predators);
            runner.Configure(clock, config);

            var ecosystem = gameObject.AddComponent<EcosystemManager>();
            ecosystem.Configure(
                config,
                clock,
                spawner,
                population,
                lifecycle,
                reproduction,
                respawn,
                herbivoreTemplate,
                predatorTemplate,
                resources,
                dayNight,
                events,
                environmentalCreatures);
            ecosystem.ApplyEnvironmentOnStart = true;
            ecosystem.SpawnFoundersOnStart = true;
            if (productionWorld && Focus == TrainingCurriculumFocus.Combined)
            {
                ecosystem.SetFounderClusters(FullPopulationClusters());
            }

            runner.RegisterTickable(lifecycle);
            runner.RegisterTickable(resources);
            runner.RegisterTickable(dayNight);
            runner.RegisterTickable(seasons);
            runner.RegisterTickable(events);
            runner.RegisterTickable(respawn);

            if (visualEvaluation)
            {
                var presenter = gameObject.AddComponent<EvoLifeVisualEvaluationPresenter>();
                var screenshotPath = ReadArgument(
                    System.Environment.GetCommandLineArgs(),
                    "--evolife-screenshot",
                    "");
                presenter.Configure(clock, population, resources, Stage, Seed, screenshotPath);
            }

            if (externalEvaluation)
            {
                var args = System.Environment.GetCommandLineArgs();
                var defaultSeconds = Stage == 6 ? 900f : 600f;
                var duration = ParseFloat(
                    ReadArgument(args, "--evolife-evaluation-seconds", defaultSeconds.ToString(CultureInfo.InvariantCulture)),
                    defaultSeconds,
                    10f,
                    3600f);
                var output = ReadArgument(
                    args,
                    "--evolife-output",
                    System.IO.Path.Combine(Application.persistentDataPath, "evolife-evaluation.json"));
                var requestedTimeScale = ParseFloat(
                    ReadArgument(args, "--evolife-time-scale", "20"),
                    20f,
                    1f,
                    100f);
                var modelId = ReadArgument(args, "--evolife-model-id", "external-frozen-checkpoint");
                var reporter = gameObject.AddComponent<EvoLifeInferenceEvaluationReporter>();
                reporter.Configure(
                    clock,
                    population,
                    Stage,
                    Seed,
                    duration,
                    requestedTimeScale,
                    modelId,
                    modelId,
                    output);
            }
        }

        GameObject CreateCreatureTemplate(CreatureRole role, Transform parent)
        {
            var predator = role == CreatureRole.Predator;
            var root = new GameObject(predator ? "PredatorTemplate" : "HerbivoreTemplate");
            root.transform.SetParent(parent, false);

            var identity = root.AddComponent<CreatureIdentity>();
            identity.Assign(
                new CreatureId(0),
                predator ? "predator" : "herbivore",
                role);
            root.AddComponent<CreatureVitals>();
            root.AddComponent<CreatureGenome>();
            root.AddComponent<CreatureCapabilityMotor>();
            root.AddComponent<PlanarMoveActionExecutor>();
            root.AddComponent<SocialGroupMember>();
            root.AddComponent<EcologicalIntentController>();
            root.AddComponent<CarcassEmitter>();
            var brain = root.AddComponent<CreatureBrain>();
            brain.SetObservationSchemaVersion(ObservationSchemaVersion);
            var agent = root.AddComponent<EvoLifeCreatureAgent>();
            agent.SetObservationContractSize(
                ObservationSchemaVersion >= 3
                    ? CreatureObservationSchemaV3.Size
                    : CreatureObservationSchema.Size);
#if EVOLIFE_MLAGENTS
            if (recordDemonstrations)
            {
                agent.SetDeterministicHeuristic(true);
                var parameters = root.GetComponent<BehaviorParameters>();
                if (parameters != null) parameters.BehaviorType = BehaviorType.HeuristicOnly;
                root.AddComponent<SelectiveDemonstrationRecorder>().Configure(
                    role,
                    predator ? "PredatorV3_72" : "HerbivoreV3_72",
                    demonstrationDirectory,
                    demonstrationSteps);
            }
#endif
            if (visualEvaluation)
            {
                root.AddComponent<CreaturePresentation>().EnsureVisuals();
                root.AddComponent<CarcassPresentationEmitter>();
                root.AddComponent<PhenotypeVisual>();
                root.AddComponent<JuvenileVisualGrowth>();
            }
            root.AddComponent<CreatureReproductionBridge>();
            root.AddComponent<TrainingCreatureCleanup>();

            SimulationLayers.Apply(root, SimulationLayers.Creature);
            var collider = root.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 0.45f, 0f);
            collider.radius = predator ? 0.38f : 0.34f;
            collider.height = predator ? 1.1f : 0.95f;

            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.constraints = RigidbodyConstraints.FreezePositionY
                | RigidbodyConstraints.FreezeRotationX
                | RigidbodyConstraints.FreezeRotationZ;
            return root;
        }

        static IEnumerable<Vector3> WaterPositions()
        {
            var positions = new List<Vector3>(EcosystemWorldLayout.WaterSites.Count);
            for (var i = 0; i < EcosystemWorldLayout.WaterSites.Count; i++)
            {
                positions.Add(EcosystemWorldLayout.WaterSites[i].Position);
            }
            return positions;
        }

        static IReadOnlyList<FounderClusterSpec> FullPopulationClusters()
        {
            var herbivores = EcosystemWorldLayout.CreateHerbivoreClusters(true);
            var predators = EcosystemWorldLayout.CreatePredatorClusters(true);
            var combined = new List<FounderClusterSpec>(herbivores.Count + predators.Count);
            for (var i = 0; i < herbivores.Count; i++) combined.Add(herbivores[i]);
            for (var i = 0; i < predators.Count; i++) combined.Add(predators[i]);
            return combined;
        }

        static string ReadArgument(string[] args, string name, string fallback)
        {
            if (args == null)
            {
                return fallback;
            }

            var prefix = name + "=";
            for (var i = 0; i < args.Length; i++)
            {
                var value = args[i];
                if (string.IsNullOrEmpty(value))
                {
                    continue;
                }

                if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return value.Substring(prefix.Length);
                }

                if (string.Equals(value, name, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    return args[i + 1];
                }
            }

            return fallback;
        }

        static int ParseInt(string value, int fallback, int minimum, int maximum)
        {
            return int.TryParse(value, out var parsed)
                ? Math.Max(minimum, Math.Min(maximum, parsed))
                : fallback;
        }

        static float ParseFloat(string value, float fallback, float minimum, float maximum)
        {
            return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                ? Mathf.Clamp(parsed, minimum, maximum)
                : fallback;
        }

        static bool ParseBool(string value)
        {
            return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase);
        }

        static TrainingCurriculumFocus ParseFocus(string value)
        {
            switch ((value ?? "").Trim().ToLowerInvariant())
            {
                case "herbivore":
                case "prey":
                    return TrainingCurriculumFocus.Herbivore;
                case "predator":
                    return TrainingCurriculumFocus.Predator;
                case "combined":
                case "both":
                    return TrainingCurriculumFocus.Combined;
                default:
                    throw new ArgumentException(
                        "--evolife-focus must be herbivore (prey), predator, or combined.");
            }
        }
    }
}
