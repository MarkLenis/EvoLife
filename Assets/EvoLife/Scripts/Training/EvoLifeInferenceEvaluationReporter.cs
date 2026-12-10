using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using EvoLife.AI;
using EvoLife.Common;
using EvoLife.Creatures;
using EvoLife.Environment;
using EvoLife.Simulation;

namespace EvoLife.Training
{
    /// <summary>
    /// Runs a bounded frozen-policy evaluation and writes a machine-readable population report.
    /// It never connects to a trainer or changes policy weights.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public sealed class EvoLifeInferenceEvaluationReporter : MonoBehaviour
    {
        SimulationClock clock;
        PopulationTracker population;
        int stage;
        int seed;
        float requestedSeconds;
        float requestedTimeScale;
        string herbivoreModel;
        string predatorModel;
        string outputPath;
        float startSimulationTime;
        int initialHerbivores;
        int initialPredators;
        int initialBirths;
        int minHerbivores;
        int minPredators;
        int maxHerbivores;
        int maxPredators;
        bool ready;
        bool written;
        readonly Stopwatch wallClock = new Stopwatch();
        PlanarMoveActionExecutor[] locomotion = new PlanarMoveActionExecutor[0];
        SocialGroupMember[] socialGroups = new SocialGroupMember[0];
        EcologicalIntentController[] ecologicalIntents = new EcologicalIntentController[0];
        readonly Dictionary<EcologicalIntentController, CreatureRole> intentRoles =
            new Dictionary<EcologicalIntentController, CreatureRole>();
        readonly Dictionary<PlanarMoveActionExecutor, float> waterDurations = new Dictionary<PlanarMoveActionExecutor, float>();
        readonly List<float> frameTimesMs = new List<float>(4096);
        float lastSampleTime;
        float sampledAgentSeconds;
        float waterViolationAgentSeconds;
        float stalledAgentSeconds;
        float longestWaterViolation;
        float sampledSocialSeconds;
        float crowdedAgentSeconds;
        float minimumSameSpeciesSpacing = float.MaxValue;
        readonly Dictionary<CreatureVitals, Action<CreatureDiedEventArgs>> deathHandlers =
            new Dictionary<CreatureVitals, Action<CreatureDiedEventArgs>>();
        float nextCreatureScanTime;
        int herbivoreDeaths;
        int predatorDeaths;
        int predationDeaths;
        int starvationDeaths;
        int dehydrationDeaths;
        int oldAgeDeaths;
        int environmentalDeaths;
        int unknownDeaths;
        float interactionAgentSeconds;
        float drinkActionAgentSeconds;
        float successfulDrinkAgentSeconds;
        float eatActionAgentSeconds;
        float successfulEatAgentSeconds;
        float attackActionAgentSeconds;
        float successfulAttackAgentSeconds;
        float predatorIntentAgentSeconds;
        float predatorStalkAgentSeconds;
        float predatorChaseAgentSeconds;
        float predatorAttackIntentAgentSeconds;
        float predatorFeedAgentSeconds;
        float predatorPostFeedRetreatAgentSeconds;
        float preyIntentAgentSeconds;
        float preyFleeAgentSeconds;
        float preyMigrateAgentSeconds;
        float preyAlertAgentSeconds;
        float preyCloseToPredatorAgentSeconds;
        float preyCalmCloseToPredatorAgentSeconds;
        float minimumPredatorPreySpacing = float.MaxValue;
        int predatorHuntAttempts;
        readonly Dictionary<int, bool> packWasHunting = new Dictionary<int, bool>();
        readonly HashSet<int> huntingPacksThisSample = new HashSet<int>();
        readonly List<int> trackedPackIds = new List<int>(8);
        readonly HashSet<int> migrationGroupsObserved = new HashSet<int>();
        readonly HashSet<int> migrationGroupsCompleted = new HashSet<int>();
        readonly Dictionary<EcologicalIntentController, SleepPhase> previousSleepPhase =
            new Dictionary<EcologicalIntentController, SleepPhase>();
        readonly Dictionary<EcologicalIntentController, float> chaseDurations =
            new Dictionary<EcologicalIntentController, float>();
        readonly Dictionary<int, int> sampledPackMembers = new Dictionary<int, int>();
        readonly Dictionary<int, int> sampledPackHunters = new Dictionary<int, int>();
        float herbivoreSleepAgentSeconds;
        float predatorSleepAgentSeconds;
        float herbivoreSeekingBedAgentSeconds;
        float predatorSeekingBedAgentSeconds;
        int herbivoreSleepAttempts;
        int predatorSleepAttempts;
        int herbivoreCompletedSleepBouts;
        int predatorCompletedSleepBouts;
        int herbivoreInterruptedSleepBouts;
        int predatorInterruptedSleepBouts;
        int peakHerbivoreProne;
        int peakPredatorProne;
        float longestPredatorChaseSeconds;
        float packHuntParticipationTotal;
        int packHuntParticipationSamples;
        SeasonManager seasons;

        public void Configure(
            SimulationClock simulationClock,
            PopulationTracker populationTracker,
            int curriculumStage,
            int randomSeed,
            float simulationSeconds,
            float timeScale,
            string herbivoreModelName,
            string predatorModelName,
            string jsonOutputPath)
        {
            clock = simulationClock;
            population = populationTracker;
            stage = curriculumStage;
            seed = randomSeed;
            requestedSeconds = simulationSeconds;
            requestedTimeScale = timeScale;
            herbivoreModel = herbivoreModelName ?? "";
            predatorModel = predatorModelName ?? "";
            outputPath = Path.GetFullPath(jsonOutputPath);
            CreatureInteractionTelemetry.Reset();
        }

        IEnumerator Start()
        {
            // EcosystemManager spawns founders in Start; wait one frame before taking the baseline.
            UnityEngine.Debug.Log("EvoLife frozen-policy evaluation reporter scheduled.");
            yield return null;
            if (clock == null || population == null)
            {
                throw new InvalidOperationException("Evaluation reporter is missing clock or population bindings.");
            }

            startSimulationTime = clock.SimulationTimeSeconds;
            initialHerbivores = population.HerbivoreCount;
            initialPredators = population.PredatorCount;
            initialBirths = population.Births;
            minHerbivores = maxHerbivores = initialHerbivores;
            minPredators = maxPredators = initialPredators;
            wallClock.Start();
            locomotion = FindObjectsByType<PlanarMoveActionExecutor>();
            socialGroups = FindObjectsByType<SocialGroupMember>();
            ecologicalIntents = FindObjectsByType<EcologicalIntentController>();
            seasons = FindFirstObjectByType<SeasonManager>();
            for (var i = 0; i < ecologicalIntents.Length; i++)
            {
                var identity = ecologicalIntents[i].GetComponent<CreatureIdentity>();
                intentRoles[ecologicalIntents[i]] = identity != null ? identity.Role : CreatureRole.Herbivore;
            }
            TrackCreatures();
            lastSampleTime = startSimulationTime;
            ready = true;
            UnityEngine.Debug.Log(
                "EvoLife frozen-policy evaluation started. stage=" + stage
                + " seed=" + seed
                + " duration=" + requestedSeconds
                + " timeScale=" + requestedTimeScale
                + " herbivores=" + initialHerbivores
                + " predators=" + initialPredators);
        }

        void Update()
        {
            if (!ready || written)
            {
                return;
            }

            minHerbivores = Mathf.Min(minHerbivores, population.HerbivoreCount);
            minPredators = Mathf.Min(minPredators, population.PredatorCount);
            maxHerbivores = Mathf.Max(maxHerbivores, population.HerbivoreCount);
            maxPredators = Mathf.Max(maxPredators, population.PredatorCount);

            var elapsed = clock.SimulationTimeSeconds - startSimulationTime;
            SampleAcceptanceMetrics();
            if (elapsed >= requestedSeconds || population.TotalAlive == 0)
            {
                Complete(elapsed, population.TotalAlive == 0 ? "ecosystem_extinct" : "duration_complete");
            }
        }

        void Complete(float elapsedSimulationSeconds, string stopReason)
        {
            wallClock.Stop();
            var report = new EvaluationReport
            {
                status = "complete",
                stop_reason = stopReason,
                stage = stage,
                seed = seed,
                herbivore_model = herbivoreModel,
                predator_model = predatorModel,
                requested_simulation_seconds = requestedSeconds,
                elapsed_simulation_seconds = elapsedSimulationSeconds,
                wall_seconds = (float)wallClock.Elapsed.TotalSeconds,
                time_scale = requestedTimeScale,
                initial_herbivores = initialHerbivores,
                initial_predators = initialPredators,
                final_herbivores = population.HerbivoreCount,
                final_predators = population.PredatorCount,
                min_herbivores = minHerbivores,
                min_predators = minPredators,
                max_herbivores = maxHerbivores,
                max_predators = maxPredators,
                new_births = Mathf.Max(0, population.Births - initialBirths),
                deaths = population.Deaths,
                herbivore_deaths = herbivoreDeaths,
                predator_deaths = predatorDeaths,
                predation_deaths = predationDeaths,
                starvation_deaths = starvationDeaths,
                dehydration_deaths = dehydrationDeaths,
                old_age_deaths = oldAgeDeaths,
                environmental_deaths = environmentalDeaths,
                unknown_deaths = unknownDeaths,
                drink_action_agent_fraction = interactionAgentSeconds > 0f
                    ? drinkActionAgentSeconds / interactionAgentSeconds : 0f,
                successful_drink_agent_fraction = interactionAgentSeconds > 0f
                    ? successfulDrinkAgentSeconds / interactionAgentSeconds : 0f,
                eat_action_agent_fraction = interactionAgentSeconds > 0f
                    ? eatActionAgentSeconds / interactionAgentSeconds : 0f,
                successful_eat_agent_fraction = interactionAgentSeconds > 0f
                    ? successfulEatAgentSeconds / interactionAgentSeconds : 0f,
                attack_action_agent_fraction = interactionAgentSeconds > 0f
                    ? attackActionAgentSeconds / interactionAgentSeconds : 0f,
                successful_attack_agent_fraction = interactionAgentSeconds > 0f
                    ? successfulAttackAgentSeconds / interactionAgentSeconds : 0f,
                attack_interactions = SumAttackInteractions(false),
                successful_attack_interactions = SumAttackInteractions(true),
                predator_stalk_intent_fraction = predatorIntentAgentSeconds > 0f
                    ? predatorStalkAgentSeconds / predatorIntentAgentSeconds : 0f,
                predator_chase_intent_fraction = predatorIntentAgentSeconds > 0f
                    ? predatorChaseAgentSeconds / predatorIntentAgentSeconds : 0f,
                predator_attack_intent_fraction = predatorIntentAgentSeconds > 0f
                    ? predatorAttackIntentAgentSeconds / predatorIntentAgentSeconds : 0f,
                predator_feed_intent_fraction = predatorIntentAgentSeconds > 0f
                    ? predatorFeedAgentSeconds / predatorIntentAgentSeconds : 0f,
                predator_post_feed_retreat_agent_fraction = predatorIntentAgentSeconds > 0f
                    ? predatorPostFeedRetreatAgentSeconds / predatorIntentAgentSeconds : 0f,
                prey_flee_intent_fraction = preyIntentAgentSeconds > 0f
                    ? preyFleeAgentSeconds / preyIntentAgentSeconds : 0f,
                prey_migrate_intent_fraction = preyIntentAgentSeconds > 0f
                    ? preyMigrateAgentSeconds / preyIntentAgentSeconds : 0f,
                prey_alert_response_fraction = preyIntentAgentSeconds > 0f
                    ? preyAlertAgentSeconds / preyIntentAgentSeconds : 0f,
                prey_close_to_predator_fraction = preyIntentAgentSeconds > 0f
                    ? preyCloseToPredatorAgentSeconds / preyIntentAgentSeconds : 0f,
                prey_calm_close_to_predator_fraction = preyIntentAgentSeconds > 0f
                    ? preyCalmCloseToPredatorAgentSeconds / preyIntentAgentSeconds : 0f,
                minimum_predator_prey_spacing = minimumPredatorPreySpacing < float.MaxValue
                    ? minimumPredatorPreySpacing : 0f,
                migration_groups_observed = migrationGroupsObserved.Count,
                migration_groups_completed = migrationGroupsCompleted.Count,
                migration_group_completion_fraction = migrationGroupsObserved.Count > 0
                    ? migrationGroupsCompleted.Count / (float)migrationGroupsObserved.Count : 0f,
                predator_hunt_attempts = predatorHuntAttempts,
                // A pack episode can only be completed successfully once. Predation deaths remain
                // available separately as the raw kill count, including any kills that occur while
                // the reporter still considers the same pack hunt active.
                successful_hunts = Mathf.Min(predationDeaths, predatorHuntAttempts),
                hunt_success_fraction = predatorHuntAttempts > 0
                    ? Mathf.Min(predationDeaths, predatorHuntAttempts) / (float)predatorHuntAttempts : 0f,
                predation_deaths_per_simulated_day = elapsedSimulationSeconds > 0f
                    ? predationDeaths / (elapsedSimulationSeconds / PredationEcology.SimulatedDaySeconds) : 0f,
                projected_predation_fraction_per_ecological_year = initialHerbivores > 0 && elapsedSimulationSeconds > 0f
                    ? predationDeaths / (float)initialHerbivores
                        * (PredationEcology.CompressedYearSeconds / elapsedSimulationSeconds)
                    : 0f,
                reference_annual_predation_low = PredationEcology.ReferenceAnnualPredationLow,
                reference_annual_predation_high = PredationEcology.ReferenceAnnualPredationHigh,
                ending_season = FindFirstObjectByType<SeasonManager>() is SeasonManager endingSeasons
                    ? endingSeasons.Season.ToString() : "Unknown",
                water_violation_agent_fraction = sampledAgentSeconds > 0f ? waterViolationAgentSeconds / sampledAgentSeconds : 0f,
                stalled_navigation_agent_fraction = sampledAgentSeconds > 0f ? stalledAgentSeconds / sampledAgentSeconds : 0f,
                longest_water_violation_seconds = longestWaterViolation,
                crowding_agent_fraction = sampledSocialSeconds > 0f ? crowdedAgentSeconds / sampledSocialSeconds : 0f,
                minimum_same_species_spacing = minimumSameSpeciesSpacing < float.MaxValue ? minimumSameSpeciesSpacing : 0f,
                frame_time_p99_ms = Percentile99(frameTimesMs),
                interaction_failure_fraction = CreatureInteractionTelemetry.InteractionAttempts > 0
                    ? CreatureInteractionTelemetry.InteractionFailures
                        / (float)CreatureInteractionTelemetry.InteractionAttempts : 0f,
                planner_intervention_fraction = CreatureInteractionTelemetry.PlannerSamples > 0
                    ? CreatureInteractionTelemetry.PlannerInterventions
                        / (float)CreatureInteractionTelemetry.PlannerSamples : 0f,
                mean_planner_authority = CreatureInteractionTelemetry.PlannerSamples > 0
                    ? CreatureInteractionTelemetry.PlannerAuthorityTotal
                        / CreatureInteractionTelemetry.PlannerSamples : 0f,
                hunt_recovery_fraction = CreatureInteractionTelemetry.PlannerSamples > 0
                    ? CreatureInteractionTelemetry.HuntRecoverySamples
                        / (float)CreatureInteractionTelemetry.PlannerSamples : 0f,
                herbivore_sleep_agent_fraction = preyIntentAgentSeconds > 0f
                    ? herbivoreSleepAgentSeconds / preyIntentAgentSeconds : 0f,
                predator_sleep_agent_fraction = predatorIntentAgentSeconds > 0f
                    ? predatorSleepAgentSeconds / predatorIntentAgentSeconds : 0f,
                herbivore_seeking_bed_agent_fraction = preyIntentAgentSeconds > 0f
                    ? herbivoreSeekingBedAgentSeconds / preyIntentAgentSeconds : 0f,
                predator_seeking_bed_agent_fraction = predatorIntentAgentSeconds > 0f
                    ? predatorSeekingBedAgentSeconds / predatorIntentAgentSeconds : 0f,
                herbivore_sleep_attempts = herbivoreSleepAttempts,
                predator_sleep_attempts = predatorSleepAttempts,
                herbivore_completed_sleep_bouts = herbivoreCompletedSleepBouts,
                predator_completed_sleep_bouts = predatorCompletedSleepBouts,
                herbivore_interrupted_sleep_bouts = herbivoreInterruptedSleepBouts,
                predator_interrupted_sleep_bouts = predatorInterruptedSleepBouts,
                peak_herbivores_prone = peakHerbivoreProne,
                peak_predators_prone = peakPredatorProne,
                longest_predator_chase_seconds = longestPredatorChaseSeconds,
                mean_pack_hunt_participation = packHuntParticipationSamples > 0
                    ? packHuntParticipationTotal / packHuntParticipationSamples : 0f,
                predator_chase_mean_planner_authority = CreatureInteractionTelemetry.GetMeanAuthority(
                    CreatureRole.Predator, AnimalIntentKind.Chase),
                predator_chase_mean_raw_applied_error = CreatureInteractionTelemetry.GetMeanActionError(
                    CreatureRole.Predator, AnimalIntentKind.Chase),
                prey_flee_mean_planner_authority = CreatureInteractionTelemetry.GetMeanAuthority(
                    CreatureRole.Herbivore, AnimalIntentKind.Flee),
                prey_flee_mean_raw_applied_error = CreatureInteractionTelemetry.GetMeanActionError(
                    CreatureRole.Herbivore, AnimalIntentKind.Flee)
            };

            var directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(outputPath, JsonUtility.ToJson(report, true));
            written = true;
            UnityEngine.Debug.Log("EVOLIFE_EVALUATION_RESULT " + JsonUtility.ToJson(report));
            Application.Quit(0);
        }

        void SampleAcceptanceMetrics()
        {
            var now = clock.SimulationTimeSeconds;
            if (now >= nextCreatureScanTime)
            {
                TrackCreatures();
                nextCreatureScanTime = now + 1f;
            }
            var delta = Mathf.Max(0f, now - lastSampleTime);
            lastSampleTime = now;
            var proneHerbivores = 0;
            var pronePredators = 0;
            sampledPackMembers.Clear();
            sampledPackHunters.Clear();
            // Presentation construction and shader warmup are outside the steady-state budget.
            if (now - startSimulationTime >= 2f && Time.unscaledDeltaTime > 0f)
                frameTimesMs.Add(Time.unscaledDeltaTime * 1000f);
            for (var i = 0; i < locomotion.Length; i++)
            {
                var agent = locomotion[i];
                if (agent == null || !agent.gameObject.activeInHierarchy) continue;
                sampledAgentSeconds += delta;
                interactionAgentSeconds += delta;
                if (agent.LastInteraction == CreatureActionSchema.InteractionDrink)
                {
                    drinkActionAgentSeconds += delta;
                    if (agent.LastInteractionSucceeded) successfulDrinkAgentSeconds += delta;
                }
                if (agent.LastInteraction == CreatureActionSchema.InteractionEat)
                {
                    eatActionAgentSeconds += delta;
                    if (agent.LastInteractionSucceeded) successfulEatAgentSeconds += delta;
                }
                if (agent.LastInteraction == CreatureActionSchema.InteractionAttack)
                {
                    attackActionAgentSeconds += delta;
                    if (agent.LastInteractionSucceeded) successfulAttackAgentSeconds += delta;
                }
                if (agent.IsStuck) stalledAgentSeconds += delta;
                if (WaterBody.IsInsideAny(agent.transform.position, -0.25f))
                {
                    waterViolationAgentSeconds += delta;
                    waterDurations.TryGetValue(agent, out var duration);
                    duration += delta;
                    waterDurations[agent] = duration;
                    longestWaterViolation = Mathf.Max(longestWaterViolation, duration);
                }
                else waterDurations[agent] = 0f;
            }
            for (var i = 0; i < ecologicalIntents.Length; i++)
            {
                var intent = ecologicalIntents[i];
                if (intent == null || !intent.gameObject.activeInHierarchy) continue;
                intentRoles.TryGetValue(intent, out var role);
                var sleepPhase = intent.SleepPhase;
                if (!previousSleepPhase.TryGetValue(intent, out var previousPhase)) previousPhase = SleepPhase.Awake;
                if (previousPhase == SleepPhase.Awake && sleepPhase == SleepPhase.SeekingBed)
                {
                    if (role == CreatureRole.Predator) predatorSleepAttempts++;
                    else herbivoreSleepAttempts++;
                }
                if (previousPhase != SleepPhase.Awake && sleepPhase == SleepPhase.Awake)
                {
                    var interrupted = !string.IsNullOrEmpty(intent.SleepInterruptionReason);
                    if (role == CreatureRole.Predator)
                    {
                        if (interrupted) predatorInterruptedSleepBouts++; else predatorCompletedSleepBouts++;
                    }
                    else
                    {
                        if (interrupted) herbivoreInterruptedSleepBouts++; else herbivoreCompletedSleepBouts++;
                    }
                }
                previousSleepPhase[intent] = sleepPhase;
                if (role == CreatureRole.Predator)
                {
                    predatorIntentAgentSeconds += delta;
                    if (sleepPhase == SleepPhase.SeekingBed) predatorSeekingBedAgentSeconds += delta;
                    if (intent.IsSleeping) { predatorSleepAgentSeconds += delta; pronePredators++; }
                    if (intent.Intent == AnimalIntentKind.Stalk) predatorStalkAgentSeconds += delta;
                    else if (intent.Intent == AnimalIntentKind.Chase) predatorChaseAgentSeconds += delta;
                    else if (intent.Intent == AnimalIntentKind.Attack) predatorAttackIntentAgentSeconds += delta;
                    else if (intent.Intent == AnimalIntentKind.Feed) predatorFeedAgentSeconds += delta;
                    if (intent.Intent == AnimalIntentKind.Chase)
                    {
                        chaseDurations.TryGetValue(intent, out var chaseDuration);
                        chaseDuration += delta;
                        chaseDurations[intent] = chaseDuration;
                        longestPredatorChaseSeconds = Mathf.Max(longestPredatorChaseSeconds, chaseDuration);
                    }
                    else chaseDurations[intent] = 0f;
                    if (intent.IsPostFeedRetreating) predatorPostFeedRetreatAgentSeconds += delta;
                    if (intent.Intent == AnimalIntentKind.Stalk
                        || intent.Intent == AnimalIntentKind.Chase
                        || intent.Intent == AnimalIntentKind.Attack)
                    {
                        var pack = intent.GetComponent<SocialGroupMember>();
                        // Every production predator has a social group. Keep a stable
                        // per-array fallback for minimal test prefabs without one.
                        var packId = pack != null ? pack.GroupId : -(i + 1);
                        huntingPacksThisSample.Add(packId);
                        if (pack != null)
                        {
                            sampledPackMembers[packId] = Mathf.Max(pack.GroupMemberCount,
                                sampledPackMembers.TryGetValue(packId, out var known) ? known : 0);
                            sampledPackHunters.TryGetValue(packId, out var hunters);
                            sampledPackHunters[packId] = hunters + 1;
                        }
                    }
                }
                else
                {
                    preyIntentAgentSeconds += delta;
                    if (sleepPhase == SleepPhase.SeekingBed) herbivoreSeekingBedAgentSeconds += delta;
                    if (intent.IsSleeping) { herbivoreSleepAgentSeconds += delta; proneHerbivores++; }
                    if (intent.Intent == AnimalIntentKind.Flee) preyFleeAgentSeconds += delta;
                    else if (intent.Intent == AnimalIntentKind.Migrate) preyMigrateAgentSeconds += delta;
                    if (intent.ThreatResponse == ThreatResponseKind.Alert) preyAlertAgentSeconds += delta;
                    var predatorDistance = intent.ThreatDistance;
                    if (predatorDistance < float.MaxValue)
                        minimumPredatorPreySpacing = Mathf.Min(minimumPredatorPreySpacing, predatorDistance);
                    if (predatorDistance < PredationEcology.HardSafetyDistance)
                    {
                        preyCloseToPredatorAgentSeconds += delta;
                        if (intent.ThreatResponse == ThreatResponseKind.None)
                            preyCalmCloseToPredatorAgentSeconds += delta;
                    }
                    if (intent.HasSeasonalMigrationDestination)
                    {
                        var herd = intent.GetComponent<SocialGroupMember>();
                        if (herd != null)
                        {
                            migrationGroupsObserved.Add(herd.GroupId);
                            var deltaToDestination = herd.GroupCenter - intent.SeasonalMigrationDestination;
                            deltaToDestination.y = 0f;
                            if (deltaToDestination.magnitude <= 10f)
                                migrationGroupsCompleted.Add(herd.GroupId);
                        }
                    }
                }
            }
            peakHerbivoreProne = Mathf.Max(peakHerbivoreProne, proneHerbivores);
            peakPredatorProne = Mathf.Max(peakPredatorProne, pronePredators);
            foreach (var pair in sampledPackHunters)
            {
                if (sampledPackMembers.TryGetValue(pair.Key, out var members) && members > 0)
                {
                    packHuntParticipationTotal += pair.Value / (float)members;
                    packHuntParticipationSamples++;
                }
            }
            foreach (var packId in huntingPacksThisSample)
            {
                if (!packWasHunting.TryGetValue(packId, out var wasHunting) || !wasHunting)
                    predatorHuntAttempts++;
                packWasHunting[packId] = true;
            }
            trackedPackIds.Clear();
            foreach (var packId in packWasHunting.Keys) trackedPackIds.Add(packId);
            for (var i = 0; i < trackedPackIds.Count; i++)
                if (!huntingPacksThisSample.Contains(trackedPackIds[i])) packWasHunting[trackedPackIds[i]] = false;
            huntingPacksThisSample.Clear();
            if (now - startSimulationTime < 2f) return;
            for (var i = 0; i < socialGroups.Length; i++)
            {
                var member = socialGroups[i];
                if (member == null || !member.gameObject.activeInHierarchy) continue;
                sampledSocialSeconds += delta;
                var spacing = member.NearestMemberDistance;
                if (spacing >= float.MaxValue) continue;
                minimumSameSpeciesSpacing = Mathf.Min(minimumSameSpeciesSpacing, spacing);
                if (spacing < member.PreferredSpacing * 0.55f) crowdedAgentSeconds += delta;
            }
        }

        void TrackCreatures()
        {
            locomotion = FindObjectsByType<PlanarMoveActionExecutor>();
            socialGroups = FindObjectsByType<SocialGroupMember>();
            ecologicalIntents = FindObjectsByType<EcologicalIntentController>();
            for (var i = 0; i < ecologicalIntents.Length; i++)
            {
                var intent = ecologicalIntents[i];
                if (intent == null || intentRoles.ContainsKey(intent)) continue;
                var intentIdentity = intent.GetComponent<CreatureIdentity>();
                intentRoles[intent] = intentIdentity != null ? intentIdentity.Role : CreatureRole.Herbivore;
            }
            var creatures = FindObjectsByType<CreatureVitals>();
            for (var i = 0; i < creatures.Length; i++)
            {
                var vitals = creatures[i];
                if (vitals == null || deathHandlers.ContainsKey(vitals)) continue;
                var identity = vitals.GetComponent<CreatureIdentity>();
                var role = identity != null ? identity.Role : CreatureRole.Herbivore;
                Action<CreatureDiedEventArgs> handler = args => RecordDeath(role, args.Cause);
                deathHandlers.Add(vitals, handler);
                vitals.Died += handler;
            }
        }

        void RecordDeath(CreatureRole role, DeathCause cause)
        {
            if (role == CreatureRole.Predator) predatorDeaths++;
            else herbivoreDeaths++;
            switch (cause)
            {
                case DeathCause.Predation: predationDeaths++; break;
                case DeathCause.Starvation: starvationDeaths++; break;
                case DeathCause.Dehydration: dehydrationDeaths++; break;
                case DeathCause.OldAge: oldAgeDeaths++; break;
                case DeathCause.Environmental: environmentalDeaths++; break;
                default: unknownDeaths++; break;
            }
        }

        void OnDestroy()
        {
            foreach (var pair in deathHandlers)
                if (pair.Key != null) pair.Key.Died -= pair.Value;
            deathHandlers.Clear();
        }

        static float Percentile99(List<float> values)
        {
            if (values == null || values.Count == 0) return 0f;
            values.Sort();
            return values[Mathf.Clamp(Mathf.CeilToInt(values.Count * 0.99f) - 1, 0, values.Count - 1)];
        }

        int SumAttackInteractions(bool successful)
        {
            var total = 0;
            for (var i = 0; i < locomotion.Length; i++)
            {
                var agent = locomotion[i];
                if (agent == null) continue;
                total += successful
                    ? agent.SuccessfulAttackInteractionCount
                    : agent.AttackInteractionCount;
            }
            return total;
        }

        [Serializable]
        sealed class EvaluationReport
        {
            public string status;
            public string stop_reason;
            public int stage;
            public int seed;
            public string herbivore_model;
            public string predator_model;
            public float requested_simulation_seconds;
            public float elapsed_simulation_seconds;
            public float wall_seconds;
            public float time_scale;
            public int initial_herbivores;
            public int initial_predators;
            public int final_herbivores;
            public int final_predators;
            public int min_herbivores;
            public int min_predators;
            public int max_herbivores;
            public int max_predators;
            public int new_births;
            public int deaths;
            public int herbivore_deaths;
            public int predator_deaths;
            public int predation_deaths;
            public int starvation_deaths;
            public int dehydration_deaths;
            public int old_age_deaths;
            public int environmental_deaths;
            public int unknown_deaths;
            public float drink_action_agent_fraction;
            public float successful_drink_agent_fraction;
            public float eat_action_agent_fraction;
            public float successful_eat_agent_fraction;
            public float attack_action_agent_fraction;
            public float successful_attack_agent_fraction;
            public int attack_interactions;
            public int successful_attack_interactions;
            public float predator_stalk_intent_fraction;
            public float predator_chase_intent_fraction;
            public float predator_attack_intent_fraction;
            public float predator_feed_intent_fraction;
            public float predator_post_feed_retreat_agent_fraction;
            public float prey_flee_intent_fraction;
            public float prey_migrate_intent_fraction;
            public float prey_alert_response_fraction;
            public float prey_close_to_predator_fraction;
            public float prey_calm_close_to_predator_fraction;
            public float minimum_predator_prey_spacing;
            public int migration_groups_observed;
            public int migration_groups_completed;
            public float migration_group_completion_fraction;
            public int predator_hunt_attempts;
            public int successful_hunts;
            public float hunt_success_fraction;
            public float predation_deaths_per_simulated_day;
            public float projected_predation_fraction_per_ecological_year;
            public float reference_annual_predation_low;
            public float reference_annual_predation_high;
            public string ending_season;
            public float water_violation_agent_fraction;
            public float stalled_navigation_agent_fraction;
            public float longest_water_violation_seconds;
            public float crowding_agent_fraction;
            public float minimum_same_species_spacing;
            public float frame_time_p99_ms;
            public float interaction_failure_fraction;
            public float planner_intervention_fraction;
            public float mean_planner_authority;
            public float hunt_recovery_fraction;
            public float herbivore_sleep_agent_fraction;
            public float predator_sleep_agent_fraction;
            public float herbivore_seeking_bed_agent_fraction;
            public float predator_seeking_bed_agent_fraction;
            public int herbivore_sleep_attempts;
            public int predator_sleep_attempts;
            public int herbivore_completed_sleep_bouts;
            public int predator_completed_sleep_bouts;
            public int herbivore_interrupted_sleep_bouts;
            public int predator_interrupted_sleep_bouts;
            public int peak_herbivores_prone;
            public int peak_predators_prone;
            public float longest_predator_chase_seconds;
            public float mean_pack_hunt_participation;
            public float predator_chase_mean_planner_authority;
            public float predator_chase_mean_raw_applied_error;
            public float prey_flee_mean_planner_authority;
            public float prey_flee_mean_raw_applied_error;
        }
    }
}
