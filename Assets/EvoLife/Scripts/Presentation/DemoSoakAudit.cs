using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using EvoLife.Common;
using EvoLife.AI;
using EvoLife.Environment;
using EvoLife.Simulation;

namespace EvoLife.Presentation
{
    /// <summary>Command-line-only persistent-demo behavior audit; never used by training.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class DemoSoakAudit : MonoBehaviour
    {
        readonly List<GameObject> live = new List<GameObject>(96);
        readonly HashSet<AnimalIntentKind> observedIntents = new HashSet<AnimalIntentKind>();
        int seed;
        int days;
        int maxHerbivores;
        int maxPredators;
        SimulationClock clock;
        DayNightManager dayNight;
        PopulationTracker population;
        CreatureLifecycleHub lifecycle;
        ResourceManager resources;
        float targetSeconds;
        float nextSample;
        float nextProgress;
        int peakHerbivores;
        int peakPredators;
        int peakStuck;
        int initialBirths = -1;
        bool started;
        bool capViolation;
        bool earlyExtinction;
        bool catalogMismatch;
        float requestedTimeScale = 20f;
        float initializationDeadline;

        public void Configure(
            int randomSeed,
            int targetDays,
            float timeScale,
            SimulationClock simulationClock,
            DayNightManager dayNightManager,
            PopulationTracker tracker,
            CreatureLifecycleHub hub,
            ResourceManager resourceManager,
            int herbivoreCap,
            int predatorCap)
        {
            seed = randomSeed;
            days = Mathf.Max(1, targetDays);
            clock = simulationClock;
            dayNight = dayNightManager;
            population = tracker;
            lifecycle = hub;
            resources = resourceManager;
            maxHerbivores = herbivoreCap;
            maxPredators = predatorCap;
            targetSeconds = days * (dayNight != null ? dayNight.DayDurationSeconds : 120f);
            requestedTimeScale = Mathf.Clamp(timeScale, 1f, 50f);
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            CreatureInteractionTelemetry.Reset();
            Debug.Log("EVOLIFE_SOAK_START seed=" + seed + " days=" + days
                + " target_seconds=" + targetSeconds.ToString("0", CultureInfo.InvariantCulture));
        }

        void Start()
        {
            if (clock == null) return;
            clock.DrivesUnityTimeScale = true;
            clock.SetTimeScale(requestedTimeScale);
            initializationDeadline = Time.realtimeSinceStartup + 20f;
            Debug.Log("EVOLIFE_SOAK_SPEED clock="
                + clock.TimeScale.ToString("0.0", CultureInfo.InvariantCulture)
                + " unity=" + Time.timeScale.ToString("0.0", CultureInfo.InvariantCulture));
        }

        void Update()
        {
            if (clock == null || population == null || lifecycle == null) return;
            var now = clock.SimulationTimeSeconds;
            if (!started)
            {
                if (population.TotalAlive <= 0)
                {
                    if (Time.realtimeSinceStartup >= initializationDeadline)
                    {
                        Debug.LogError("EVOLIFE_SOAK_RESULT status=FAIL seed=" + seed
                            + " reason=no_founders_after_20_seconds");
                        enabled = false;
                        Application.Quit(3);
                    }
                    return;
                }
                started = true;
                initialBirths = population.Births;
                nextSample = now;
                nextProgress = dayNight != null ? dayNight.DayDurationSeconds : 120f;
            }

            if (now >= nextSample)
            {
                nextSample = now + 1f;
                Sample();
            }

            if (now >= nextProgress)
            {
                var dayLength = dayNight != null ? dayNight.DayDurationSeconds : 120f;
                Debug.Log("EVOLIFE_SOAK_PROGRESS seed=" + seed
                    + " day=" + Mathf.FloorToInt(now / Mathf.Max(1f, dayLength))
                    + " prey=" + population.HerbivoreCount
                    + " predators=" + population.PredatorCount
                    + " eats=" + CreatureInteractionTelemetry.HerbivoreEats
                    + " feeds=" + CreatureInteractionTelemetry.PredatorFeeds
                    + " drinks=" + (CreatureInteractionTelemetry.HerbivoreDrinks
                        + CreatureInteractionTelemetry.PredatorDrinks)
                    + " attacks=" + CreatureInteractionTelemetry.PredatorAttacks
                    + " kills=" + CreatureInteractionTelemetry.PredatorKills);
                nextProgress += dayLength;
            }

            if (now >= targetSeconds) Finish();
        }

        void Sample()
        {
            peakHerbivores = Mathf.Max(peakHerbivores, population.HerbivoreCount);
            peakPredators = Mathf.Max(peakPredators, population.PredatorCount);
            capViolation |= (maxHerbivores > 0 && population.HerbivoreCount > maxHerbivores)
                || (maxPredators > 0 && population.PredatorCount > maxPredators);
            earlyExtinction |= population.HerbivoreCount <= 0 || population.PredatorCount <= 0;

            lifecycle.CopyLiveInstances(live);
            catalogMismatch |= live.Count != population.TotalAlive;
            var stuck = 0;
            for (var i = 0; i < live.Count; i++)
            {
                var animal = live[i];
                if (animal == null || !animal.activeInHierarchy)
                {
                    catalogMismatch = true;
                    continue;
                }
                var intent = animal.GetComponent<IReadOnlyAnimalIntent>();
                if (intent != null) observedIntents.Add(intent.Intent);
                var locomotion = animal.GetComponent<ILocomotionTelemetry>();
                if (locomotion != null && locomotion.IsStuck) stuck++;
            }
            peakStuck = Mathf.Max(peakStuck, stuck);
        }

        void Finish()
        {
            enabled = false;
            var naturalBirths = Mathf.Max(0, population.Births - initialBirths);
            var essentialBehaviors = days < 10
                || (CreatureInteractionTelemetry.HerbivoreEats > 0
                    && CreatureInteractionTelemetry.HerbivoreDrinks > 0
                    && CreatureInteractionTelemetry.PredatorDrinks > 0
                    && CreatureInteractionTelemetry.PredatorFeeds > 0
                    && naturalBirths > 0
                    && observedIntents.Contains(AnimalIntentKind.Stalk)
                    && observedIntents.Contains(AnimalIntentKind.Chase)
                    && observedIntents.Contains(AnimalIntentKind.Reproduce));
            var passed = !earlyExtinction && !capViolation && !catalogMismatch && essentialBehaviors
                && population.HerbivoreCount > 0 && population.PredatorCount > 0;
            var intents = new List<AnimalIntentKind>(observedIntents);
            intents.Sort();
            var text = new StringBuilder(256);
            text.Append("EVOLIFE_SOAK_RESULT status=").Append(passed ? "PASS" : "FAIL");
            text.Append(" seed=").Append(seed);
            text.Append(" days=").Append(days);
            text.Append(" prey=").Append(population.HerbivoreCount);
            text.Append(" predators=").Append(population.PredatorCount);
            text.Append(" natural_births=").Append(naturalBirths);
            text.Append(" deaths=").Append(population.Deaths);
            text.Append(" peak_prey=").Append(peakHerbivores);
            text.Append(" peak_predators=").Append(peakPredators);
            text.Append(" peak_stuck=").Append(peakStuck);
            text.Append(" catalog_match=").Append(!catalogMismatch ? 1 : 0);
            text.Append(" essential_behaviors=").Append(essentialBehaviors ? 1 : 0);
            text.Append(" carcasses=").Append(EvoLife.AI.CarcassFood.ActiveCount);
            if (resources != null)
            {
                var census = resources.CaptureCensus();
                text.Append(" plants=").Append(census.PlantCount);
                text.Append(" plant_food=").Append(census.TotalPlantFoodRemaining.ToString("0.0", CultureInfo.InvariantCulture));
                text.Append(" plant_capacity=").Append(census.TotalPlantCapacity.ToString("0.0", CultureInfo.InvariantCulture));
                text.Append(" waters=").Append(census.WaterSourceCount);
            }
            text.Append(" herbivore_eats=").Append(CreatureInteractionTelemetry.HerbivoreEats);
            text.Append(" predator_feeds=").Append(CreatureInteractionTelemetry.PredatorFeeds);
            text.Append(" herbivore_drinks=").Append(CreatureInteractionTelemetry.HerbivoreDrinks);
            text.Append(" predator_drinks=").Append(CreatureInteractionTelemetry.PredatorDrinks);
            text.Append(" attacks=").Append(CreatureInteractionTelemetry.PredatorAttacks);
            text.Append(" kills=").Append(CreatureInteractionTelemetry.PredatorKills);
            text.Append(" causes=");
            var firstCause = true;
            foreach (var pair in lifecycle.DeathsByCause)
            {
                if (!firstCause) text.Append(',');
                text.Append(pair.Key).Append(':').Append(pair.Value);
                firstCause = false;
            }
            text.Append(" intents=").Append(string.Join(",", intents));
            Debug.Log(text.ToString());
            Application.Quit(passed ? 0 : 2);
        }
    }
}
