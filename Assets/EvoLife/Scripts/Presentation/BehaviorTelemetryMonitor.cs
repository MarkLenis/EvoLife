using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using EvoLife.AI;
using EvoLife.Common;
using EvoLife.Creatures;
using EvoLife.Environment;
using EvoLife.Simulation;

namespace EvoLife.Presentation
{
    [Serializable]
    public sealed class BehaviorIntentMetric
    {
        public string intent;
        public float agent_seconds;
        public float fraction;
        public int arbitration_samples;
        public float mean_planner_authority;
        public float mean_raw_applied_error;
    }

    [Serializable]
    public sealed class BehaviorSleepPhaseMetric
    {
        public string phase;
        public float agent_seconds;
        public float fraction;
    }

    [Serializable]
    public sealed class BehaviorRoleSummary
    {
        public string role;
        public float sampled_agent_seconds;
        public float scheduled_sleep_fraction;
        public int sleep_bouts;
        public int completed_sleep_bouts;
        public int interrupted_sleep_bouts;
        public int peak_prone_visible;
        public BehaviorSleepPhaseMetric[] sleep_phases;
        public float with_groupmate_fraction;
        public float within_group_cohesion_fraction;
        public BehaviorIntentMetric[] intents;
    }

    [Serializable]
    public sealed class BehaviorFailureMetric
    {
        public string reason;
        public int count;
    }

    [Serializable]
    public sealed class BehaviorDeathMetric
    {
        public string cause;
        public int count;
    }

    [Serializable]
    public sealed class BehaviorTimelineSample
    {
        public float simulation_seconds;
        public int day;
        public int herbivores;
        public int predators;
        public int herbivores_sleeping;
        public int predators_sleeping;
        public int herbivores_seeking_bed;
        public int predators_seeking_bed;
        public int herbivores_foraging;
        public int herbivores_fleeing;
        public int predators_hunting;
        public int predators_feeding;
        public int predators_with_packmate;
        public int attacks;
        public int kills;
        public int interaction_attempts;
        public int interaction_failures;
    }

    [Serializable]
    public sealed class BehaviorAuditReport
    {
        public string schema = "evolife.behavior-audit.v2";
        public int seed;
        public string policy;
        public float simulation_seconds;
        public float simulated_days;
        public int initial_herbivores;
        public int initial_predators;
        public int ending_herbivores;
        public int ending_predators;
        public int births;
        public int deaths;
        public BehaviorRoleSummary herbivores;
        public BehaviorRoleSummary predators;
        public int pack_hunt_starts;
        public float mean_pack_hunt_participation;
        public int attacks;
        public int kills;
        public float kill_per_attack_fraction;
        public float kills_per_simulated_day;
        public int herbivore_eats;
        public int predator_feeds;
        public int herbivore_drinks;
        public int predator_drinks;
        public int interaction_attempts;
        public int interaction_failures;
        public float interaction_failure_fraction;
        public float planner_intervention_fraction;
        public float mean_planner_authority;
        public int active_pack_hunts;
        public BehaviorFailureMetric[] failure_reasons;
        public BehaviorDeathMetric[] death_causes;
        public BehaviorTimelineSample[] timeline;
    }

    /// <summary>
    /// Non-authoritative behavior observer for the playable demo. F4 toggles the live
    /// time-budget panel and F5 exports JSON plus CSV. It never feeds observations,
    /// rewards, or planner decisions.
    /// </summary>
    [DefaultExecutionOrder(950)]
    public sealed class BehaviorTelemetryMonitor : MonoBehaviour
    {
        const float SampleIntervalSeconds = 1f;
        const int IntentCount = 12;

        [SerializeField] KeyCode toggleKey = KeyCode.F4;
        [SerializeField] KeyCode exportKey = KeyCode.F5;
        [SerializeField] bool panelVisible;

        readonly List<GameObject> live = new List<GameObject>(96);
        readonly List<BehaviorTimelineSample> timeline = new List<BehaviorTimelineSample>(720);
        readonly Dictionary<int, int> packMembers = new Dictionary<int, int>();
        readonly Dictionary<int, int> packHunters = new Dictionary<int, int>();
        readonly Dictionary<int, bool> packWasHunting = new Dictionary<int, bool>();
        readonly List<int> trackedPacks = new List<int>(16);
        readonly HashSet<CreatureId> sleepingLastSample = new HashSet<CreatureId>();
        readonly HashSet<CreatureId> sleepingThisSample = new HashSet<CreatureId>();
        readonly float[,] intentAgentSeconds = new float[2, IntentCount];
        readonly float[] roleAgentSeconds = new float[2];
        readonly float[] sleepingAgentSeconds = new float[2];
        readonly float[] withGroupmateAgentSeconds = new float[2];
        readonly float[] cohesiveAgentSeconds = new float[2];
        readonly int[] sleepBouts = new int[2];
        readonly int[] completedSleepBouts = new int[2];
        readonly int[] interruptedSleepBouts = new int[2];
        readonly int[] peakProneVisible = new int[2];
        readonly float[,] sleepPhaseAgentSeconds = new float[2, 5];

        SimulationClock clock;
        DayNightManager dayNight;
        CreatureLifecycleHub lifecycle;
        PopulationTracker population;
        int seed;
        string policy;
        string automaticOutputPath;
        float firstSimulationTime;
        float lastSampleTime = -1f;
        float nextSampleTime;
        int initialHerbivores = -1;
        int initialPredators = -1;
        int initialBirths = -1;
        int packHuntStarts;
        int packHuntSamples;
        float packHuntParticipationTotal;
        bool configured;
        bool exportedOnQuit;

        public BehaviorAuditReport CurrentReport => CaptureReport();

        public void Configure(
            SimulationClock simulationClock,
            DayNightManager dayNightManager,
            CreatureLifecycleHub lifecycleHub,
            PopulationTracker populationTracker,
            int randomSeed,
            DemoPolicyMode policyMode,
            string outputPath = "")
        {
            clock = simulationClock;
            dayNight = dayNightManager;
            lifecycle = lifecycleHub;
            population = populationTracker;
            seed = randomSeed;
            policy = policyMode.ToString();
            automaticOutputPath = string.IsNullOrWhiteSpace(outputPath) ? "" : Path.GetFullPath(outputPath);
            firstSimulationTime = clock != null ? clock.SimulationTimeSeconds : 0f;
            lastSampleTime = -1f;
            nextSampleTime = firstSimulationTime;
            configured = true;
            CreatureInteractionTelemetry.Reset();
        }

        void Update()
        {
            if (!Application.isBatchMode && Input.GetKeyDown(toggleKey)) panelVisible = !panelVisible;
            if (!Application.isBatchMode && Input.GetKeyDown(exportKey))
            {
                var path = DefaultExportPath();
                Export(path);
                Debug.Log("Behavior audit exported: " + path);
            }

            if (!configured || clock == null || lifecycle == null) return;
            var now = clock.SimulationTimeSeconds;
            if (now < nextSampleTime) return;
            Sample(now);
            nextSampleTime = now + SampleIntervalSeconds;
        }

        void Sample(float now)
        {
            lifecycle.CopyLiveInstances(live);
            if (live.Count == 0) return;
            if (initialHerbivores < 0)
            {
                initialHerbivores = population != null ? population.HerbivoreCount : 0;
                initialPredators = population != null ? population.PredatorCount : 0;
                initialBirths = population != null ? population.Births : 0;
            }

            var delta = lastSampleTime < 0f ? 0f : Mathf.Max(0f, now - lastSampleTime);
            lastSampleTime = now;
            packMembers.Clear();
            packHunters.Clear();
            sleepingThisSample.Clear();
            var sample = new BehaviorTimelineSample
            {
                simulation_seconds = now - firstSimulationTime,
                day = dayNight != null ? dayNight.DayNumber : 1,
                herbivores = population != null ? population.HerbivoreCount : 0,
                predators = population != null ? population.PredatorCount : 0
            };

            for (var i = 0; i < live.Count; i++)
            {
                var animal = live[i];
                if (animal == null || !animal.activeInHierarchy) continue;
                var identity = animal.GetComponent<ICreatureIdentity>();
                var intent = animal.GetComponent<IReadOnlyAnimalIntent>();
                if (identity == null || intent == null) continue;
                var roleIndex = identity.Role == CreatureRole.Predator ? 1 : 0;
                var intentIndex = Mathf.Clamp((int)intent.Intent, 0, IntentCount - 1);
                roleAgentSeconds[roleIndex] += delta;
                intentAgentSeconds[roleIndex, intentIndex] += delta;

                var sleep = animal.GetComponent<IReadOnlySleepState>();
                if (sleep != null)
                {
                    sleepPhaseAgentSeconds[roleIndex, Mathf.Clamp((int)sleep.SleepPhase, 0, 4)] += delta;
                    if (sleep.SleepPhase == SleepPhase.SeekingBed)
                    {
                        if (roleIndex == 0) sample.herbivores_seeking_bed++;
                        else sample.predators_seeking_bed++;
                    }
                    if (sleep.IsSleeping)
                    {
                        sleepingAgentSeconds[roleIndex] += delta;
                        sleepingThisSample.Add(identity.Id);
                        if (!sleepingLastSample.Contains(identity.Id)) sleepBouts[roleIndex]++;
                        if (roleIndex == 0) sample.herbivores_sleeping++;
                        else sample.predators_sleeping++;
                    }
                    else if (sleepingLastSample.Contains(identity.Id))
                    {
                        if (string.IsNullOrEmpty(sleep.SleepInterruptionReason)) completedSleepBouts[roleIndex]++;
                        else interruptedSleepBouts[roleIndex]++;
                    }
                }

                var social = animal.GetComponent<ISocialGroupView>();
                if (social != null)
                {
                    if (social.NearbyMemberCount > 0) withGroupmateAgentSeconds[roleIndex] += delta;
                    var groupDistance = Vector3.Distance(animal.transform.position, social.GroupCenter);
                    if (groupDistance <= (roleIndex == 1 ? 12f : 14f)) cohesiveAgentSeconds[roleIndex] += delta;
                    if (roleIndex == 1)
                    {
                        packMembers[social.GroupId] = Mathf.Max(
                            social.GroupMemberCount,
                            packMembers.TryGetValue(social.GroupId, out var knownSize) ? knownSize : 0);
                        if (IsHuntIntent(intent.Intent)) Add(packHunters, social.GroupId);
                        if (social.NearbyMemberCount > 0) sample.predators_with_packmate++;
                    }
                }

                if (roleIndex == 0)
                {
                    if (intent.Intent == AnimalIntentKind.Forage) sample.herbivores_foraging++;
                    if (intent.Intent == AnimalIntentKind.Flee) sample.herbivores_fleeing++;
                }
                else
                {
                    if (IsHuntIntent(intent.Intent)) sample.predators_hunting++;
                    if (intent.Intent == AnimalIntentKind.Feed) sample.predators_feeding++;
                }
            }

            UpdatePackHuntFunnel();
            peakProneVisible[0] = Mathf.Max(peakProneVisible[0], sample.herbivores_sleeping);
            peakProneVisible[1] = Mathf.Max(peakProneVisible[1], sample.predators_sleeping);
            sleepingLastSample.Clear();
            foreach (var id in sleepingThisSample) sleepingLastSample.Add(id);
            sample.attacks = CreatureInteractionTelemetry.PredatorAttacks;
            sample.kills = CreatureInteractionTelemetry.PredatorKills;
            sample.interaction_attempts = CreatureInteractionTelemetry.InteractionAttempts;
            sample.interaction_failures = CreatureInteractionTelemetry.InteractionFailures;
            timeline.Add(sample);
        }

        void UpdatePackHuntFunnel()
        {
            for (var i = 0; i < trackedPacks.Count; i++)
            {
                var pack = trackedPacks[i];
                if (!packHunters.ContainsKey(pack)) packWasHunting[pack] = false;
            }

            foreach (var pair in packHunters)
            {
                var pack = pair.Key;
                if (!packWasHunting.TryGetValue(pack, out var wasHunting))
                {
                    trackedPacks.Add(pack);
                    wasHunting = false;
                }
                if (!wasHunting) packHuntStarts++;
                packWasHunting[pack] = true;
                packMembers.TryGetValue(pack, out var members);
                if (members > 0)
                {
                    packHuntParticipationTotal += pair.Value / (float)members;
                    packHuntSamples++;
                }
            }
        }

        public BehaviorAuditReport CaptureReport()
        {
            var elapsed = Mathf.Max(0f, (clock != null ? clock.SimulationTimeSeconds : lastSampleTime) - firstSimulationTime);
            var report = new BehaviorAuditReport
            {
                seed = seed,
                policy = policy ?? "unknown",
                simulation_seconds = elapsed,
                simulated_days = elapsed / PredationEcology.SimulatedDaySeconds,
                initial_herbivores = Mathf.Max(0, initialHerbivores),
                initial_predators = Mathf.Max(0, initialPredators),
                ending_herbivores = population != null ? population.HerbivoreCount : 0,
                ending_predators = population != null ? population.PredatorCount : 0,
                births = population != null ? Mathf.Max(0, population.Births - Mathf.Max(0, initialBirths)) : 0,
                deaths = population != null ? population.Deaths : 0,
                herbivores = BuildRoleSummary(CreatureRole.Herbivore, 0),
                predators = BuildRoleSummary(CreatureRole.Predator, 1),
                pack_hunt_starts = packHuntStarts,
                mean_pack_hunt_participation = packHuntSamples > 0
                    ? packHuntParticipationTotal / packHuntSamples : 0f,
                attacks = CreatureInteractionTelemetry.PredatorAttacks,
                kills = CreatureInteractionTelemetry.PredatorKills,
                kill_per_attack_fraction = Fraction(
                    CreatureInteractionTelemetry.PredatorKills,
                    CreatureInteractionTelemetry.PredatorAttacks),
                kills_per_simulated_day = elapsed > 0f
                    ? CreatureInteractionTelemetry.PredatorKills / (elapsed / PredationEcology.SimulatedDaySeconds) : 0f,
                herbivore_eats = CreatureInteractionTelemetry.HerbivoreEats,
                predator_feeds = CreatureInteractionTelemetry.PredatorFeeds,
                herbivore_drinks = CreatureInteractionTelemetry.HerbivoreDrinks,
                predator_drinks = CreatureInteractionTelemetry.PredatorDrinks,
                interaction_attempts = CreatureInteractionTelemetry.InteractionAttempts,
                interaction_failures = CreatureInteractionTelemetry.InteractionFailures,
                interaction_failure_fraction = Fraction(
                    CreatureInteractionTelemetry.InteractionFailures,
                    CreatureInteractionTelemetry.InteractionAttempts),
                planner_intervention_fraction = Fraction(
                    CreatureInteractionTelemetry.PlannerInterventions,
                    CreatureInteractionTelemetry.PlannerSamples),
                mean_planner_authority = CreatureInteractionTelemetry.PlannerSamples > 0
                    ? CreatureInteractionTelemetry.PlannerAuthorityTotal / CreatureInteractionTelemetry.PlannerSamples : 0f,
                active_pack_hunts = packHunters.Count,
                failure_reasons = BuildFailureMetrics(),
                death_causes = BuildDeathMetrics(),
                timeline = timeline.ToArray()
            };
            return report;
        }

        BehaviorRoleSummary BuildRoleSummary(CreatureRole role, int roleIndex)
        {
            var total = roleAgentSeconds[roleIndex];
            var metrics = new BehaviorIntentMetric[IntentCount];
            for (var i = 0; i < IntentCount; i++)
            {
                var seconds = intentAgentSeconds[roleIndex, i];
                metrics[i] = new BehaviorIntentMetric
                {
                    intent = ((AnimalIntentKind)i).ToString(),
                    agent_seconds = seconds,
                    fraction = total > 0f ? seconds / total : 0f,
                    arbitration_samples = CreatureInteractionTelemetry.GetArbitrationSamples(role, (AnimalIntentKind)i),
                    mean_planner_authority = CreatureInteractionTelemetry.GetMeanAuthority(role, (AnimalIntentKind)i),
                    mean_raw_applied_error = CreatureInteractionTelemetry.GetMeanActionError(role, (AnimalIntentKind)i)
                };
            }
            var phases = new BehaviorSleepPhaseMetric[5];
            for (var i = 0; i < phases.Length; i++)
            {
                var seconds = sleepPhaseAgentSeconds[roleIndex, i];
                phases[i] = new BehaviorSleepPhaseMetric
                {
                    phase = ((SleepPhase)i).ToString(),
                    agent_seconds = seconds,
                    fraction = total > 0f ? seconds / total : 0f
                };
            }
            return new BehaviorRoleSummary
            {
                role = role.ToString(),
                sampled_agent_seconds = total,
                scheduled_sleep_fraction = total > 0f ? sleepingAgentSeconds[roleIndex] / total : 0f,
                sleep_bouts = sleepBouts[roleIndex],
                completed_sleep_bouts = completedSleepBouts[roleIndex],
                interrupted_sleep_bouts = interruptedSleepBouts[roleIndex],
                peak_prone_visible = peakProneVisible[roleIndex],
                sleep_phases = phases,
                with_groupmate_fraction = total > 0f ? withGroupmateAgentSeconds[roleIndex] / total : 0f,
                within_group_cohesion_fraction = total > 0f ? cohesiveAgentSeconds[roleIndex] / total : 0f,
                intents = metrics
            };
        }

        BehaviorFailureMetric[] BuildFailureMetrics()
        {
            var values = (InteractionFailureReason[])Enum.GetValues(typeof(InteractionFailureReason));
            var result = new BehaviorFailureMetric[values.Length];
            for (var i = 0; i < values.Length; i++)
                result[i] = new BehaviorFailureMetric
                {
                    reason = values[i].ToString(),
                    count = CreatureInteractionTelemetry.GetFailureCount(values[i])
                };
            return result;
        }

        BehaviorDeathMetric[] BuildDeathMetrics()
        {
            if (lifecycle == null || lifecycle.DeathsByCause == null) return Array.Empty<BehaviorDeathMetric>();
            var result = new BehaviorDeathMetric[lifecycle.DeathsByCause.Count];
            var index = 0;
            foreach (var pair in lifecycle.DeathsByCause)
                result[index++] = new BehaviorDeathMetric { cause = pair.Key.ToString(), count = pair.Value };
            return result;
        }

        public void Export(string jsonPath)
        {
            if (string.IsNullOrWhiteSpace(jsonPath)) jsonPath = DefaultExportPath();
            jsonPath = Path.GetFullPath(jsonPath);
            var directory = Path.GetDirectoryName(jsonPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            var report = CaptureReport();
            File.WriteAllText(jsonPath, JsonUtility.ToJson(report, true));
            File.WriteAllText(Path.ChangeExtension(jsonPath, ".csv"), BuildCsv(report.timeline));
        }

        string DefaultExportPath()
        {
            var directory = Path.Combine(Application.persistentDataPath, "BehaviorAudits");
            var file = "behavior_" + seed.ToString(CultureInfo.InvariantCulture)
                + "_" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".json";
            return Path.Combine(directory, file);
        }

        static string BuildCsv(BehaviorTimelineSample[] samples)
        {
            var text = new StringBuilder(4096);
            text.AppendLine("simulation_seconds,day,herbivores,predators,herbivores_seeking_bed,predators_seeking_bed,herbivores_sleeping,predators_sleeping,herbivores_foraging,herbivores_fleeing,predators_hunting,predators_feeding,predators_with_packmate,attacks,kills,interaction_attempts,interaction_failures");
            if (samples == null) return text.ToString();
            for (var i = 0; i < samples.Length; i++)
            {
                var s = samples[i];
                text.Append(s.simulation_seconds.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
                    .Append(s.day).Append(',').Append(s.herbivores).Append(',').Append(s.predators).Append(',')
                    .Append(s.herbivores_seeking_bed).Append(',').Append(s.predators_seeking_bed).Append(',')
                    .Append(s.herbivores_sleeping).Append(',').Append(s.predators_sleeping).Append(',')
                    .Append(s.herbivores_foraging).Append(',').Append(s.herbivores_fleeing).Append(',')
                    .Append(s.predators_hunting).Append(',').Append(s.predators_feeding).Append(',')
                    .Append(s.predators_with_packmate).Append(',').Append(s.attacks).Append(',')
                    .Append(s.kills).Append(',').Append(s.interaction_attempts).Append(',')
                    .Append(s.interaction_failures).AppendLine();
            }
            return text.ToString();
        }

        void OnApplicationQuit()
        {
            if (exportedOnQuit || string.IsNullOrWhiteSpace(automaticOutputPath)) return;
            exportedOnQuit = true;
            Export(automaticOutputPath);
        }

        void OnGUI()
        {
            if (Application.isBatchMode || !panelVisible) return;
            var report = CaptureReport();
            var rect = new Rect(Screen.width - 425f, 205f, 410f, 305f);
            GUI.Box(rect, "BEHAVIOR MONITOR   F4 hide / F5 export");
            GUILayout.BeginArea(new Rect(rect.x + 12f, rect.y + 28f, rect.width - 24f, rect.height - 38f));
            GUILayout.Label("Day " + (dayNight != null ? dayNight.DayNumber : 1)
                + "   seed " + seed + "   " + policy);
            GUILayout.Label("Deer sleep " + Percent(report.herbivores.scheduled_sleep_fraction)
                + "  prone now/peak " + CurrentSleepers(false) + "/" + report.herbivores.peak_prone_visible
                + "  forage " + Percent(IntentFraction(report.herbivores, AnimalIntentKind.Forage))
                + "  flee " + Percent(IntentFraction(report.herbivores, AnimalIntentKind.Flee)));
            GUILayout.Label("Wolf sleep " + Percent(report.predators.scheduled_sleep_fraction)
                + "  prone now/peak " + CurrentSleepers(true) + "/" + report.predators.peak_prone_visible
                + "  hunt " + Percent(HuntFraction(report.predators))
                + "  feed " + Percent(IntentFraction(report.predators, AnimalIntentKind.Feed)));
            GUILayout.Label("Sleep bouts complete/interrupted  deer "
                + report.herbivores.completed_sleep_bouts + "/" + report.herbivores.interrupted_sleep_bouts
                + "  wolf " + report.predators.completed_sleep_bouts + "/" + report.predators.interrupted_sleep_bouts);
            GUILayout.Label("Packmate " + Percent(report.predators.with_groupmate_fraction)
                + "  cohesion " + Percent(report.predators.within_group_cohesion_fraction)
                + "  hunt participation " + Percent(report.mean_pack_hunt_participation));
            GUILayout.Label("Hunts active/started " + report.active_pack_hunts + "/" + report.pack_hunt_starts + "  attacks " + report.attacks
                + "  kills " + report.kills + "  kill/attack " + Percent(report.kill_per_attack_fraction));
            GUILayout.Label("Interactions " + report.interaction_attempts + "  failed "
                + report.interaction_failures + " (" + Percent(report.interaction_failure_fraction) + ")");
            GUILayout.Label("Populations " + report.ending_herbivores + " deer / "
                + report.ending_predators + " wolves; deaths " + report.deaths);
            GUILayout.Label("PPO authority " + Percent(report.mean_planner_authority)
                + "  chase action error " + MeanActionError(report.predators, AnimalIntentKind.Chase).ToString("0.00", CultureInfo.InvariantCulture)
                + "  flee error " + MeanActionError(report.herbivores, AnimalIntentKind.Flee).ToString("0.00", CultureInfo.InvariantCulture));
            GUILayout.EndArea();
        }

        static bool IsHuntIntent(AnimalIntentKind intent) => intent == AnimalIntentKind.Stalk
            || intent == AnimalIntentKind.Chase || intent == AnimalIntentKind.Attack;

        static void Add(Dictionary<int, int> map, int key)
        {
            map.TryGetValue(key, out var value);
            map[key] = value + 1;
        }

        static float Fraction(int numerator, int denominator) => denominator > 0
            ? numerator / (float)denominator : 0f;

        static float IntentFraction(BehaviorRoleSummary role, AnimalIntentKind intent)
        {
            var index = (int)intent;
            return role?.intents != null && index >= 0 && index < role.intents.Length
                ? role.intents[index].fraction : 0f;
        }

        static float HuntFraction(BehaviorRoleSummary role) =>
            IntentFraction(role, AnimalIntentKind.Stalk)
            + IntentFraction(role, AnimalIntentKind.Chase)
            + IntentFraction(role, AnimalIntentKind.Attack);

        int CurrentSleepers(bool predators)
        {
            if (timeline.Count == 0) return 0;
            var last = timeline[timeline.Count - 1];
            return predators ? last.predators_sleeping : last.herbivores_sleeping;
        }

        static float MeanActionError(BehaviorRoleSummary role, AnimalIntentKind intent)
        {
            var index = (int)intent;
            return role?.intents != null && index >= 0 && index < role.intents.Length
                ? role.intents[index].mean_raw_applied_error : 0f;
        }

        static string Percent(float value) => Mathf.Clamp01(value).ToString("P0", CultureInfo.InvariantCulture);
    }
}
