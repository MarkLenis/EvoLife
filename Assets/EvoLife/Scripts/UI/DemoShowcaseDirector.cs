using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using EvoLife.Common;
using EvoLife.Simulation;

namespace EvoLife.UI
{
    /// <summary>
    /// Orchestrates a five-part, read-only story over the live sandbox. It owns only
    /// presentation state; biology remains under the existing simulation systems.
    /// </summary>
    [DefaultExecutionOrder(120)]
    public sealed class DemoShowcaseDirector : MonoBehaviour
    {
        const float RefreshInterval = 0.2f;
        static readonly string[] Titles =
        {
            "Living Ecosystem",
            "Animal Intelligence",
            "Evolution in Action",
            "Disturbance Experiment",
            "Run Summary"
        };
        static readonly string[] Explanations =
        {
            "Resources, seasons, day/night and two animal roles continuously influence one another.",
            "Follow one animal and connect its observable needs to the decision it makes next.",
            "Offspring inherit both parents' genomes with variation that is visible in traits and appearance.",
            "Capture a baseline, observe wildfire damage, then measure a food-boom recovery.",
            "Review the biological outcomes and the important behaviours observed during this run."
        };

        readonly List<IAnalyticsCreatureView> liveViews = new List<IAnalyticsCreatureView>(96);
        readonly ChartRingBuffer preyHistory = new ChartRingBuffer(42);
        readonly ChartRingBuffer predatorHistory = new ChartRingBuffer(42);
        readonly ChartRingBuffer resourceHistory = new ChartRingBuffer(42);
        readonly float[] sparkCopy = new float[42];
        readonly HashSet<AnimalIntentKind> observedIntents = new HashSet<AnimalIntentKind>();

        GameHud gameHud;
        CreatureSelectionController selection;
        SimulationClock clock;
        CreatureLifecycleHub lifecycle;
        PopulationTracker population;
        IReadOnlyResourceCensus resources;
        ICarcassCensus carcasses;
        IEnvironmentalEventCommands events;
        IDemoCameraCommands cameras;
        IReadOnlySeasonState seasons;
        DemoShowcaseWidgets widgets;
        DemoChapter chapter;
        DemoRunSnapshot runStart;
        DemoRunSnapshot eventBaseline;
        DemoRunSnapshot eventCompletion;
        int newestOffspringId;
        bool wildfireRequested;
        bool wildfireWasActive;
        bool wildfireCompleted;
        bool recoveryRequested;
        bool recoveryCompleted;
        float nextRefresh;
        float nextSample;
        float eventCameraUntil;
        string eventMarker = "";
        bool configured;
        bool sandboxMode;

        public DemoChapter CurrentChapter => chapter;
        public bool IsShowcaseActive => !sandboxMode;

        public void Configure(GameHud hud, CreatureSelectionController selectionController)
        {
            gameHud = hud;
            selection = selectionController;
            configured = true;
        }

        void Start()
        {
            ResolveDependencies();
            if (Application.isBatchMode) { enabled = false; return; }
            widgets = DemoShowcaseUiBuilder.Build(
                transform, PreviousChapter, NextChapter, SkipIntro, ExitToSandbox, OnExperimentAction);
            gameHud?.SetShowcaseMode(true);
            SubscribeLifecycle();
            runStart = Capture();
            EnterChapter(DemoChapter.LivingEcosystem);
        }

        void OnDestroy()
        {
            if (lifecycle != null)
            {
                lifecycle.Spawned -= OnSpawned;
                lifecycle.Died -= OnDied;
            }
        }

        void Update()
        {
            if (sandboxMode || widgets == null) return;
            if (Time.unscaledTime >= nextSample)
            {
                nextSample = Time.unscaledTime + 0.5f;
                SampleHistory();
                ObserveBehaviours();
            }
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + RefreshInterval;
            if (chapter == DemoChapter.AnimalIntelligence && selection?.SelectedTransform == null)
                SelectInterestingAnimal();
            if (chapter == DemoChapter.EvolutionInAction) RefreshEvolutionFocus();
            if (chapter == DemoChapter.DisturbanceExperiment) RefreshEventProgress();
            if (eventCameraUntil > 0f && Time.unscaledTime >= eventCameraUntil)
            {
                eventCameraUntil = 0f;
                cameras?.ShowOverview();
                cameras?.SetBiomeLabelsVisible(false);
            }
            RefreshView();
        }

        public void NextChapter()
        {
            if (chapter >= DemoChapter.RunSummary) { ExitToSandbox(); return; }
            EnterChapter(DemoChapterFlow.Next(chapter));
        }

        public void PreviousChapter()
        {
            if (chapter <= DemoChapter.LivingEcosystem) return;
            EnterChapter(DemoChapterFlow.Previous(chapter));
        }

        public void SkipIntro() => EnterChapter(DemoChapter.AnimalIntelligence);

        public void ExitToSandbox()
        {
            sandboxMode = true;
            if (widgets?.Root != null) widgets.Root.SetActive(false);
            gameHud?.SetShowcaseMode(false);
            cameras?.ReleaseToSandbox();
        }

        public void EnterChapter(DemoChapter next)
        {
            sandboxMode = false;
            chapter = next;
            if (widgets?.Root != null) widgets.Root.SetActive(true);
            gameHud?.SetShowcaseMode(true);
            widgets.SkipIntro.gameObject.SetActive(chapter == DemoChapter.LivingEcosystem);
            widgets.Back.interactable = chapter != DemoChapter.LivingEcosystem;
            widgets.Next.interactable = true;
            widgets.ChapterProgress.text = "CHAPTER " + ((int)chapter + 1) + " OF 5";
            widgets.ChapterTitle.text = Titles[(int)chapter];
            widgets.Explanation.text = Explanations[(int)chapter];
            widgets.Lineage.transform.parent.gameObject.SetActive(chapter == DemoChapter.EvolutionInAction || chapter == DemoChapter.RunSummary);
            widgets.Story.transform.parent.gameObject.SetActive(chapter == DemoChapter.AnimalIntelligence || chapter == DemoChapter.EvolutionInAction);
            widgets.EventBanner.transform.parent.gameObject.SetActive(chapter == DemoChapter.DisturbanceExperiment);

            switch (chapter)
            {
                case DemoChapter.LivingEcosystem:
                    SimulationControlPresenter.SetSpeed(clock, 1f);
                    SimulationControlPresenter.Resume(clock);
                    cameras?.ShowOverview();
                    cameras?.SetBiomeLabelsVisible(true);
                    break;
                case DemoChapter.AnimalIntelligence:
                    cameras?.SetBiomeLabelsVisible(false);
                    SelectInterestingAnimal();
                    break;
                case DemoChapter.EvolutionInAction:
                    cameras?.SetBiomeLabelsVisible(false);
                    RefreshEvolutionFocus();
                    break;
                case DemoChapter.DisturbanceExperiment:
                    SimulationControlPresenter.SetSpeed(clock, 1f);
                    SimulationControlPresenter.Resume(clock);
                    cameras?.SetBiomeLabelsVisible(false);
                    BeginWildfireExperiment();
                    break;
                case DemoChapter.RunSummary:
                    SimulationControlPresenter.SetSpeed(clock, 1f);
                    cameras?.ShowOverview();
                    cameras?.SetBiomeLabelsVisible(true);
                    break;
            }
            RefreshView();
        }

        void ResolveDependencies()
        {
            gameHud = gameHud != null ? gameHud : GetComponent<GameHud>() ?? FindObjectOfType<GameHud>();
            clock = FindObjectOfType<SimulationClock>();
            lifecycle = FindObjectOfType<CreatureLifecycleHub>();
            population = FindObjectOfType<PopulationTracker>();
            resources = FindInterface<IReadOnlyResourceCensus>();
            carcasses = FindInterface<ICarcassCensus>();
            events = FindInterface<IEnvironmentalEventCommands>();
            cameras = FindInterface<IDemoCameraCommands>();
            seasons = FindInterface<IReadOnlySeasonState>();
            if (selection == null && Camera.main != null)
                selection = Camera.main.GetComponent<CreatureSelectionController>();
            if (!configured) configured = true;
        }

        void SubscribeLifecycle()
        {
            if (lifecycle == null) return;
            lifecycle.Spawned -= OnSpawned; lifecycle.Spawned += OnSpawned;
            lifecycle.Died -= OnDied; lifecycle.Died += OnDied;
        }

        void OnSpawned(IAnalyticsCreatureView view)
        {
            if (view?.Lineage != null && view.Lineage.Generation > 0 && view.Identity != null)
            {
                newestOffspringId = view.Identity.Id.Value;
                if (chapter == DemoChapter.EvolutionInAction)
                {
                    var target = FindCreature(newestOffspringId);
                    if (target != null)
                    {
                        selection?.SelectTransform(target);
                        cameras?.ShowBirth(target);
                    }
                }
            }
        }

        void OnDied(CreatureDeathNotice notice, IAnalyticsCreatureView view) { }

        void SelectInterestingAnimal()
        {
            var all = FindObjectsByType<MonoBehaviour>();
            Transform best = null;
            var bestScore = float.MinValue;
            for (var i = 0; i < all.Length; i++)
            {
                var identity = all[i] as ICreatureIdentity;
                if (identity == null || identity.Role != CreatureRole.Herbivore) continue;
                var host = all[i].transform;
                var vitals = host.GetComponent<IReadOnlyVitalState>();
                if (vitals == null || !vitals.IsAlive) continue;
                var intent = host.GetComponent<IReadOnlyAnimalIntent>();
                var threat = host.GetComponent<IReadOnlyThreatResponse>();
                var score = AnimalStoryPresenter.InterestScore(vitals, intent, threat);
                if (score > bestScore) { bestScore = score; best = host; }
            }
            if (best != null)
            {
                selection?.SelectTransform(best);
                cameras?.FollowAnimal(best);
            }
        }

        void RefreshEvolutionFocus()
        {
            var target = newestOffspringId != 0 ? FindCreature(newestOffspringId) : FindNewestOffspring();
            if (target == null)
            {
                widgets.Status.text = "Waiting for first birth — simulation set to 4×";
                SimulationControlPresenter.SetSpeed(clock, 4f);
                SimulationControlPresenter.Resume(clock);
                return;
            }
            var identity = target.GetComponent<ICreatureIdentity>();
            if (identity != null) newestOffspringId = identity.Id.Value;
            if (selection == null || selection.SelectedTransform != target)
            {
                selection?.SelectTransform(target);
                cameras?.ShowBirth(target);
                SimulationControlPresenter.SetSpeed(clock, 1f);
            }
            widgets.Status.text = "Newest offspring found";
        }

        Transform FindNewestOffspring()
        {
            var all = FindObjectsByType<MonoBehaviour>();
            Transform result = null; var bestId = 0;
            for (var i = 0; i < all.Length; i++)
            {
                if (!(all[i] is ICreatureIdentity identity)) continue;
                var lineage = all[i] as ICreatureLineage;
                var vitals = all[i].GetComponent<IReadOnlyVitalState>();
                if (lineage == null || lineage.Generation <= 0 || vitals == null || !vitals.IsAlive) continue;
                if (identity.Id.Value > bestId) { bestId = identity.Id.Value; result = all[i].transform; }
            }
            return result;
        }

        Transform FindCreature(int id)
        {
            var all = FindObjectsByType<MonoBehaviour>();
            for (var i = 0; i < all.Length; i++)
                if (all[i] is ICreatureIdentity identity && identity.Id.Value == id)
                    return all[i].transform;
            return null;
        }

        void BeginWildfireExperiment()
        {
            if (eventBaseline == null) eventBaseline = Capture();
            if (wildfireRequested || events == null) return;
            var result = events.TryTrigger(EnvironmentalEventKind.Wildfire);
            wildfireRequested = result == EnvironmentalEventTriggerResult.Started
                || result == EnvironmentalEventTriggerResult.AlreadyActive;
            wildfireWasActive = wildfireRequested;
            eventMarker = "  ◆ WILDFIRE";
            cameras?.ShowEvent(EnvironmentalEventKind.Wildfire);
            eventCameraUntil = Time.unscaledTime + 4f;
        }

        void OnExperimentAction()
        {
            if (!wildfireRequested) { BeginWildfireExperiment(); return; }
            if (!wildfireCompleted || recoveryRequested || events == null) return;
            var result = events.TryTrigger(EnvironmentalEventKind.FoodBoom);
            recoveryRequested = result == EnvironmentalEventTriggerResult.Started
                || result == EnvironmentalEventTriggerResult.AlreadyActive;
            if (recoveryRequested)
            {
                eventMarker = "  ◆ FOOD BOOM";
                cameras?.ShowEvent(EnvironmentalEventKind.FoodBoom);
                eventCameraUntil = Time.unscaledTime + 3f;
            }
        }

        void RefreshEventProgress()
        {
            var wildfireActive = IsActive(EnvironmentalEventKind.Wildfire, out var wildfireRemaining);
            var recoveryActive = IsActive(EnvironmentalEventKind.FoodBoom, out var recoveryRemaining);
            if (wildfireWasActive && !wildfireActive && !wildfireCompleted)
            {
                wildfireCompleted = true;
                eventCompletion = Capture();
            }
            if (recoveryRequested && !recoveryActive) recoveryCompleted = true;

            if (wildfireActive)
            {
                widgets.EventBanner.text = "WILDFIRE  •  " + wildfireRemaining.ToString("0.0", CultureInfo.InvariantCulture) + "s";
                widgets.Status.text = "Initial plant loss + continuing heat damage";
                widgets.ExperimentActionLabel.text = "Wildfire in progress";
                widgets.ExperimentAction.interactable = false;
                widgets.Next.interactable = false;
            }
            else if (!wildfireCompleted)
            {
                widgets.EventBanner.text = "WILDFIRE  •  preparing";
                widgets.ExperimentAction.interactable = false;
            }
            else if (!recoveryRequested)
            {
                widgets.EventBanner.text = "WILDFIRE COMPLETE";
                widgets.Status.text = "Impact captured. Recovery can now begin safely.";
                widgets.ExperimentActionLabel.text = "Start food-boom recovery";
                widgets.ExperimentAction.interactable = events != null && events.CanTrigger(EnvironmentalEventKind.FoodBoom);
                widgets.Next.interactable = true;
            }
            else if (recoveryActive)
            {
                widgets.EventBanner.text = "FOOD BOOM RECOVERY  •  " + recoveryRemaining.ToString("0.0", CultureInfo.InvariantCulture) + "s";
                widgets.Status.text = "Faster plant regeneration is rebuilding forage.";
                widgets.ExperimentActionLabel.text = "Recovery in progress";
                widgets.ExperimentAction.interactable = false;
                widgets.Next.interactable = true;
            }
            else
            {
                widgets.EventBanner.text = "RECOVERY COMPLETE";
                widgets.Status.text = recoveryCompleted ? "Compare the final deltas with the baseline." : "Recovery completed.";
                widgets.ExperimentActionLabel.text = "Experiment complete";
                widgets.ExperimentAction.interactable = false;
            }
        }

        bool IsActive(EnvironmentalEventKind kind, out float remaining)
        {
            remaining = 0f;
            if (events == null) return false;
            var list = events.ActiveEvents;
            for (var i = 0; i < list.Count; i++)
            {
                var active = list[i];
                if (active != null && active.IsActive && active.Kind == kind)
                {
                    remaining = Mathf.Max(0f, active.EndsAtSimulationTime - (clock != null ? clock.SimulationTimeSeconds : 0f));
                    return true;
                }
            }
            return false;
        }

        void RefreshView()
        {
            if (chapter == DemoChapter.LivingEcosystem)
            {
                widgets.Explanation.text = Explanations[(int)chapter] + "\n"
                    + "Now: " + (seasons != null ? seasons.Season.ToString() : "season unavailable")
                    + "  •  " + (population != null ? population.TotalAlive.ToString(CultureInfo.InvariantCulture) : "0")
                    + " living animals  •  plant abundance "
                    + (resources != null ? (resources.PlantAbundance * 100f).ToString("0", CultureInfo.InvariantCulture) + "%" : "unavailable");
            }
            widgets.Charts.text = "LIVE EVIDENCE" + eventMarker + "\n"
                + "Prey       " + Spark(preyHistory) + "\n"
                + "Predators  " + Spark(predatorHistory) + "\n"
                + "Plant food " + Spark(resourceHistory);
            var selected = selection != null && selection.SelectedTransform != null ? selection.RefreshSnapshot() : null;
            if (chapter == DemoChapter.AnimalIntelligence || chapter == DemoChapter.EvolutionInAction)
                RefreshAnimalStory(selected);
            if (chapter == DemoChapter.EvolutionInAction) RefreshLineage(selected);
            if (chapter == DemoChapter.DisturbanceExperiment)
                widgets.EventDeltas.text = "MEASURED CHANGE FROM BASELINE\n\n"
                    + DemoEventImpactPresenter.Format(DemoEventImpactPresenter.Compare(eventBaseline, Capture()));
            if (chapter == DemoChapter.RunSummary) RefreshSummary();
        }

        void RefreshAnimalStory(SelectedCreatureSnapshot selected)
        {
            if (selected == null)
            {
                widgets.Story.text = "Searching for an interesting living animal…";
                widgets.Why.text = "WHY?  Waiting for observable behaviour.";
                return;
            }
            var identity = selected.Identity;
            var vitals = selected.Vitals;
            widgets.Story.text = (identity != null ? identity.SpeciesId + " #" + identity.Id.Value : "Animal")
                + "   •   Gen " + (selected.Lineage != null ? selected.Lineage.Generation.ToString() : "?") + "\n"
                + "Intent: " + (selected.Intent != null ? selected.Intent.Intent.ToString() : "unknown") + "\n"
                + "Target: " + AnimalStoryPresenter.TargetLabel(selected) + "\n"
                + "Threat: " + ThreatText(selected.Threat) + "\n"
                + "Policy: " + PolicyDisplayFormatter.FormatKind(selected.Policy) + "\n\n"
                + "Health  " + Bar(vitals?.Health ?? 0f, vitals?.MaxHealth ?? 0f) + "\n"
                + "Hunger " + Bar(vitals?.Hunger ?? 0f, vitals?.MaxHunger ?? 0f) + "\n"
                + "Thirst   " + Bar(vitals?.Thirst ?? 0f, vitals?.MaxThirst ?? 0f) + "\n"
                + "Energy  " + Bar(vitals?.Energy ?? 0f, vitals?.MaxEnergy ?? 0f);
            widgets.Why.text = "WHY?  " + AnimalStoryPresenter.Explain(selected);
        }

        void RefreshLineage(SelectedCreatureSnapshot child)
        {
            if (child?.Lineage == null || child.Lineage.Generation <= 0)
            {
                widgets.Lineage.text = "EVOLUTION IN ACTION\n\nWaiting for the first naturally born offspring.\nThe simulation is running at 4×.";
                return;
            }
            var parentA = FindGenome(child.Lineage.ParentA);
            var parentB = FindGenome(child.Lineage.ParentB);
            widgets.Lineage.text = "GENERATION " + child.Lineage.Generation + "\nParents: "
                + ParentText(child.Lineage.ParentA) + " + " + ParentText(child.Lineage.ParentB) + "\n\n"
                + LineageComparisonPresenter.Build(child, parentA, parentB);
        }

        IReadOnlyGenomeTraits FindGenome(CreatureId? id)
        {
            if (!id.HasValue) return null;
            var target = FindCreature(id.Value.Value);
            return target != null ? target.GetComponent<IReadOnlyGenomeTraits>() : null;
        }

        void RefreshSummary()
        {
            var now = Capture();
            var highestGeneration = 0;
            lifecycle?.CopyLiveViews(liveViews);
            for (var i = 0; i < liveViews.Count; i++)
                if (liveViews[i]?.Lineage != null) highestGeneration = Mathf.Max(highestGeneration, liveViews[i].Lineage.Generation);
            widgets.Lineage.text = "RUN OUTCOMES\n\n"
                + "Survivors: " + now.Prey + " prey  •  " + now.Predators + " predators\n"
                + "Births: " + now.Births + "   Deaths: " + now.Deaths + "   Carcasses: " + now.Carcasses + "\n"
                + "Highest generation: " + highestGeneration + "\n"
                + "Plant abundance: " + (now.PlantAbundance * 100f).ToString("0", CultureInfo.InvariantCulture) + "%\n"
                + DeathCauseSummary() + "\n\nObserved: " + ObservedSummary();
            if (eventBaseline != null)
                widgets.Lineage.text += "\n\nEvent outcome: "
                    + DemoEventImpactPresenter.Format(DemoEventImpactPresenter.Compare(eventBaseline, now)).Replace("\n", "  •  ");
            widgets.Status.text = "Press Next to enter the full Sandbox.";
        }

        void SampleHistory()
        {
            preyHistory.Push(population != null ? population.HerbivoreCount : 0);
            predatorHistory.Push(population != null ? population.PredatorCount : 0);
            resourceHistory.Push(resources != null ? resources.PlantAbundance * 100f : 0f);
        }

        void ObserveBehaviours()
        {
            var all = FindObjectsByType<MonoBehaviour>();
            for (var i = 0; i < all.Length; i++)
                if (all[i] is IReadOnlyAnimalIntent intent) observedIntents.Add(intent.Intent);
        }

        string ObservedSummary()
        {
            var names = new List<string>();
            AddObserved(names, AnimalIntentKind.Forage, "foraging");
            AddObserved(names, AnimalIntentKind.Drink, "drinking");
            AddObserved(names, AnimalIntentKind.Flee, "escape");
            if (observedIntents.Contains(AnimalIntentKind.Stalk) || observedIntents.Contains(AnimalIntentKind.Chase) || observedIntents.Contains(AnimalIntentKind.Attack)) names.Add("hunting");
            AddObserved(names, AnimalIntentKind.Reproduce, "reproduction");
            AddObserved(names, AnimalIntentKind.Migrate, "migration");
            return names.Count > 0 ? string.Join(", ", names) : "patrolling and group movement";
        }

        void AddObserved(List<string> names, AnimalIntentKind kind, string label)
        {
            if (observedIntents.Contains(kind)) names.Add(label);
        }

        string DeathCauseSummary()
        {
            if (lifecycle == null || lifecycle.DeathsByCause.Count == 0) return "Death causes: none observed";
            var result = "Death causes: "; var first = true;
            foreach (var pair in lifecycle.DeathsByCause)
            {
                if (!first) result += ", ";
                result += pair.Key + " " + pair.Value; first = false;
            }
            return result;
        }

        DemoRunSnapshot Capture() => DemoRunSnapshot.Capture(
            clock != null ? clock.SimulationTimeSeconds : 0f, population, resources, carcasses);

        string Spark(ChartRingBuffer history)
        {
            var count = history.CopyChronological(sparkCopy);
            return SparklineFormatter.FormatWithLatest(sparkCopy, count);
        }

        static string Bar(float value, float max)
        {
            var ratio = max > 0f ? Mathf.Clamp01(value / max) : 0f;
            var filled = Mathf.RoundToInt(ratio * 10f);
            return new string('■', filled) + new string('□', 10 - filled) + " " + (ratio * 100f).ToString("0", CultureInfo.InvariantCulture) + "%";
        }

        static string ThreatText(IReadOnlyThreatResponse threat) => threat == null || !threat.HasThreat
            ? "clear" : threat.ThreatResponse + " at " + threat.ThreatDistance.ToString("0.0", CultureInfo.InvariantCulture) + "m";
        static float NeedRatio(float value, float max) => max > 0f ? Mathf.Clamp01(value / max) : 0f;
        static string ParentText(CreatureId? id) => id.HasValue ? "#" + id.Value.Value : "founder";

        static T FindInterface<T>() where T : class
        {
            var all = FindObjectsByType<MonoBehaviour>();
            for (var i = 0; i < all.Length; i++) if (all[i] is T value) return value;
            return null;
        }
    }
}
