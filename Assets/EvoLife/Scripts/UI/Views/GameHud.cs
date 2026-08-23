using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using EvoLife.Common;
using EvoLife.Simulation;

namespace EvoLife.UI
{
    /// <summary>
    /// Player-facing HUD: a top-right day counter with speed controls, and a creature
    /// card driven by click selection. Observes read-only contracts and drives the clock
    /// only through <see cref="ISimulationClockControl"/>; owns no simulation state.
    /// </summary>
    public sealed class GameHud : MonoBehaviour
    {
        const float CardRefreshSeconds = 0.1f;

        [SerializeField] SimulationClock clock;
        [SerializeField] CreatureLifecycleHub lifecycleHub;
        [SerializeField] PopulationTracker populationTracker;
        [SerializeField] MonoBehaviour dayNightBehaviour;
        [SerializeField] MonoBehaviour seasonBehaviour;
        [SerializeField] MonoBehaviour populationCommandsBehaviour;
        [SerializeField] MonoBehaviour eventCommandsBehaviour;
        [SerializeField] DesktopCameraController cameraController;
        [SerializeField] CreatureSelectionController selectionController;
        [SerializeField] bool visible = true;
        [SerializeField] KeyCode toggleHudKey = KeyCode.H;
        [SerializeField] KeyCode togglePauseKey = KeyCode.P;

        readonly StringBuilder factBuilder = new StringBuilder(256);
        readonly CreatureHudInputs hudInputs = new CreatureHudInputs();
        readonly List<IAnalyticsCreatureView> liveViews = new List<IAnalyticsCreatureView>(96);

        IReadOnlyDayNightState dayNight;
        IReadOnlySeasonState seasons;
        IEnvironmentalPopulationCommands populationCommands;
        IEnvironmentalEventCommands eventCommands;
        ICarcassCensus carcassCensus;
        GameHudWidgets widgets;
        float nextCardRefreshAt;
        float nextEcosystemRefreshAt;
        string lastFacts;
        string actionFeedback = "Ready to experiment";

        public GameHudWidgets Widgets => widgets;

        public void SetShowcaseMode(bool showcase)
        {
            if (widgets == null) return;
            if (widgets.Card != null) widgets.Card.gameObject.SetActive(!showcase);
            if (widgets.EcosystemLab != null) widgets.EcosystemLab.SetActive(!showcase);
        }

        void Awake()
        {
            ResolveDependencies();
            EnsureSelection();
            widgets = GameHudBuilder.Build(
                transform,
                SimulationSpeedPresets.PlayableCycle,
                OnSpeedClicked,
                OnTogglePause,
                OnPopulationChange,
                OnEnvironmentChange);
            SetExperimentControlsAvailable();
            widgets.Root.SetActive(visible);
            EnsureEventSystem();
            RefreshClockBadge();
            RefreshCard();
            RefreshEcosystem();
            if (!Application.isBatchMode && GetComponent<DemoShowcaseDirector>() == null)
                gameObject.AddComponent<DemoShowcaseDirector>().Configure(this, selectionController);
        }

        void OnEnable()
        {
            if (selectionController != null)
            {
                selectionController.State.Changed += RefreshCard;
            }
        }

        void OnDisable()
        {
            if (selectionController != null)
            {
                selectionController.State.Changed -= RefreshCard;
            }
        }

        void Update()
        {
            if (Input.GetKeyDown(toggleHudKey))
            {
                visible = !visible;
                if (widgets != null && widgets.Root != null)
                {
                    widgets.Root.SetActive(visible);
                }
            }

            if (Input.GetKeyDown(togglePauseKey))
            {
                OnTogglePause();
            }

            if (!visible)
            {
                return;
            }

            if (selectionController != null && cameraController != null)
            {
                cameraController.SetFocusTarget(selectionController.SelectedTransform);
            }

            RefreshClockBadge();

            if (Time.unscaledTime >= nextEcosystemRefreshAt)
            {
                nextEcosystemRefreshAt = Time.unscaledTime + 0.25f;
                RefreshEcosystem();
            }

            if (Time.unscaledTime < nextCardRefreshAt)
            {
                return;
            }

            nextCardRefreshAt = Time.unscaledTime + CardRefreshSeconds;
            RefreshCard();
        }

        void OnSpeedClicked(float scale)
        {
            SimulationControlPresenter.SetSpeed(clock, scale);
            SimulationControlPresenter.Resume(clock);
            RefreshClockBadge();
        }

        void OnTogglePause()
        {
            if (clock == null)
            {
                return;
            }

            if (clock.IsPaused)
            {
                SimulationControlPresenter.Resume(clock);
            }
            else
            {
                SimulationControlPresenter.Pause(clock);
            }

            RefreshClockBadge();
        }

        void OnPopulationChange(CreatureRole role, int delta)
        {
            if (populationCommands == null || delta == 0)
            {
                actionFeedback = "Population controls unavailable";
                RefreshEcosystem();
                return;
            }

            var changed = delta > 0
                ? populationCommands.SpawnRole(role, delta)
                : populationCommands.RemoveRole(role, -delta);
            var roleName = role == CreatureRole.Predator ? "predator" : "prey";
            actionFeedback = changed > 0
                ? (delta > 0 ? "Added " : "Removed ")
                  + changed.ToString(CultureInfo.InvariantCulture)
                  + " " + roleName
                : "No " + roleName + " changed (empty or at population cap)";
            RefreshEcosystem();
        }

        void OnEnvironmentChange(EnvironmentalEventKind kind)
        {
            if (eventCommands == null)
            {
                actionFeedback = "Environment controls unavailable";
                RefreshEcosystem();
                return;
            }

            var result = EventPanelPresenter.RequestTrigger(eventCommands, kind);
            actionFeedback = result == EnvironmentalEventTriggerResult.Started
                ? "Triggered " + EventPanelPresenter.FormatDisplayName(kind)
                : result == EnvironmentalEventTriggerResult.AlreadyActive
                    ? EventPanelPresenter.FormatDisplayName(kind) + " is already active"
                    : "Could not trigger " + EventPanelPresenter.FormatDisplayName(kind);
            RefreshEcosystem();
        }

        void SetExperimentControlsAvailable()
        {
            var populationAvailable = populationCommands != null;
            widgets.AddHerbivore.interactable = populationAvailable;
            widgets.RemoveHerbivore.interactable = populationAvailable;
            widgets.AddPredator.interactable = populationAvailable;
            widgets.RemovePredator.interactable = populationAvailable;

            var environmentAvailable = eventCommands != null;
            for (var i = 0; i < widgets.EnvironmentButtons.Length; i++)
            {
                widgets.EnvironmentButtons[i].interactable = environmentAvailable;
            }

            if (!populationAvailable && !environmentAvailable)
            {
                actionFeedback = "Experiment controls unavailable in this scene";
            }
        }

        void RefreshClockBadge()
        {
            if (widgets == null)
            {
                return;
            }

            var model = WorldClockPresenter.Build(dayNight, clock);
            widgets.DayLabel.text = model.DayLabel;
            widgets.PhaseLabel.text = model.HasDayNight
                ? model.PhaseLabel + "  " + model.TimeOfDayLabel
                : model.PhaseLabel;
            widgets.PhaseLabel.color = model.IsNight
                ? new Color(0.62f, 0.70f, 0.92f, 1f)
                : new Color(0.95f, 0.84f, 0.52f, 1f);
            GameHudBuilder.ApplyFill(widgets.DayProgressFill.rectTransform, model.NormalizedTimeOfDay);
            widgets.DayProgressFill.color = widgets.PhaseLabel.color;
            widgets.SpeedLabel.text = model.SpeedLabel;
            widgets.PauseToggleLabel.text = model.IsPaused ? "Resume" : "Pause";

            var buttons = widgets.SpeedButtons;
            for (var i = 0; i < buttons.Length; i++)
            {
                var active = !model.IsPaused
                    && WorldClockPresenter.IsSpeedSelected(model.TimeScale, buttons[i].Scale);
                buttons[i].Background.color = GameHudBuilder.SpeedButtonColor(active);
            }
        }

        void RefreshCard()
        {
            if (widgets == null)
            {
                return;
            }

            hudInputs.Selection = ResolveSelection();
            hudInputs.DayDurationSeconds = dayNight != null ? dayNight.DayDurationSeconds : 0f;
            var model = CreatureHudPresenter.Build(hudInputs);

            widgets.Title.text = model.Title;
            widgets.Subtitle.text = model.Subtitle;
            widgets.Icon.enabled = model.HasSelection;
            if (model.HasSelection)
            {
                widgets.Icon.sprite = CreatureIconFactory.ForRole(model.Role);
                widgets.Icon.color = model.IsAlive ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            }

            GameHudBuilder.SetCardExpanded(widgets, model.HasSelection);
            if (!model.HasSelection)
            {
                lastFacts = null;
                return;
            }

            var meters = widgets.Meters;
            var rows = Mathf.Min(meters.Length, model.Meters.Length);
            for (var i = 0; i < rows; i++)
            {
                var meter = model.Meters[i];
                meters[i].Label.text = meter.Label;
                meters[i].Value.text = meter.Value;
                meters[i].FillImage.color = GameHudBuilder.SeverityColor(meter.Severity);
                GameHudBuilder.ApplyFill(meters[i].Fill, meter.HasValue ? meter.Fill : 0f);
            }

            widgets.Status.text = model.StatusLine;
            var facts = FormatFacts(model);
            if (facts != lastFacts)
            {
                widgets.Facts.text = facts;
                lastFacts = facts;
            }
        }

        void RefreshEcosystem()
        {
            if (widgets == null)
            {
                return;
            }

            lifecycleHub?.CopyLiveViews(liveViews);
            var model = EcosystemHudPresenter.Build(
                populationTracker,
                seasons,
                liveViews,
                eventCommands != null ? eventCommands.ActiveEvents : null,
                clock != null ? clock.SimulationTimeSeconds : 0f,
                carcassCensus != null ? carcassCensus.ActiveCarcasses : 0,
                lifecycleHub != null ? lifecycleHub.DeathsByCause : null);
            widgets.PopulationTitle.text = model.PopulationTitle;
            widgets.SpeciesBreakdown.text = model.SpeciesBreakdown;
            widgets.SeasonLabel.text = model.SeasonLabel;
            widgets.SeasonDetails.text = model.SeasonDetails;
            widgets.SeasonProgressFill.color = GameHudBuilder.SeasonColor(model.Season);
            GameHudBuilder.ApplyFill(widgets.SeasonProgressFill.rectTransform, model.NormalizedSeason);
            widgets.ActiveEvents.text = "Active: " + model.ActiveEvents;
            widgets.ActionFeedback.text = actionFeedback;

            for (var i = 0; i < widgets.EnvironmentButtons.Length
                && i < EventPanelPresenter.TriggerableKinds.Length; i++)
            {
                widgets.EnvironmentButtons[i].interactable = eventCommands != null
                    && eventCommands.CanTrigger(EventPanelPresenter.TriggerableKinds[i]);
            }
        }

        string FormatFacts(CreatureHudModel model)
        {
            factBuilder.Length = 0;
            if (model.Facts == null)
            {
                return "";
            }

            for (var i = 0; i < model.Facts.Length; i++)
            {
                factBuilder.Append(model.Facts[i].Label);
                factBuilder.Append(": ");
                factBuilder.AppendLine(model.Facts[i].Value);
            }

            return factBuilder.ToString();
        }

        SelectedCreatureSnapshot ResolveSelection()
        {
            if (selectionController == null)
            {
                return null;
            }

            return selectionController.SelectedTransform != null
                ? selectionController.RefreshSnapshot()
                : selectionController.State.Snapshot;
        }

        void ResolveDependencies()
        {
            if (clock == null)
            {
                clock = FindObjectOfType<SimulationClock>();
            }

            if (lifecycleHub == null)
            {
                lifecycleHub = FindObjectOfType<CreatureLifecycleHub>();
            }

            if (populationTracker == null)
            {
                populationTracker = FindObjectOfType<PopulationTracker>();
            }

            dayNight = dayNightBehaviour as IReadOnlyDayNightState ?? FindInterface<IReadOnlyDayNightState>();
            seasons = seasonBehaviour as IReadOnlySeasonState ?? FindInterface<IReadOnlySeasonState>();
            populationCommands = populationCommandsBehaviour as IEnvironmentalPopulationCommands
                ?? FindInterface<IEnvironmentalPopulationCommands>();
            eventCommands = eventCommandsBehaviour as IEnvironmentalEventCommands
                ?? FindInterface<IEnvironmentalEventCommands>();
            carcassCensus = FindInterface<ICarcassCensus>();
        }

        void EnsureSelection()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                if (cameraController == null)
                {
                    cameraController = cam.GetComponent<DesktopCameraController>();
                }

                if (selectionController == null)
                {
                    selectionController = cam.GetComponent<CreatureSelectionController>();
                    if (selectionController == null)
                    {
                        selectionController = cam.gameObject.AddComponent<CreatureSelectionController>();
                    }
                }
            }

            if (selectionController != null)
            {
                selectionController.BindCatalog(lifecycleHub);
            }
        }

        static T FindInterface<T>() where T : class
        {
            var behaviours = FindObjectsOfType<MonoBehaviour>();
            for (var i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is T match)
                {
                    return match;
                }
            }

            return null;
        }

        static void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null)
            {
                return;
            }

            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }
    }

    public sealed class EcosystemHudModel
    {
        public string PopulationTitle;
        public string SpeciesBreakdown;
        public SeasonKind Season;
        public string SeasonLabel;
        public string SeasonDetails;
        public float NormalizedSeason;
        public string ActiveEvents;
    }

    /// <summary>Formats the ecosystem overview without owning or mutating simulation state.</summary>
    public static class EcosystemHudPresenter
    {
        public static EcosystemHudModel Build(
            IPopulationSnapshot population,
            IReadOnlySeasonState seasons,
            IReadOnlyList<IAnalyticsCreatureView> liveViews,
            IReadOnlyList<IReadOnlyEnvironmentalEvent> activeEvents,
            float simulationTime,
            int activeCarcasses = 0,
            IReadOnlyDictionary<DeathCause, int> deathsByCause = null)
        {
            var herbivores = population != null ? population.HerbivoreCount : CountRole(liveViews, CreatureRole.Herbivore);
            var predators = population != null ? population.PredatorCount : CountRole(liveViews, CreatureRole.Predator);
            var total = population != null ? population.TotalAlive : herbivores + predators;
            var births = population != null ? population.Births : 0;
            var deaths = population != null ? population.Deaths : 0;
            var model = new EcosystemHudModel
            {
                PopulationTitle = "ALL SPECIES  ·  " + total.ToString(CultureInfo.InvariantCulture)
                    + " ALIVE  ·  " + activeCarcasses.ToString(CultureInfo.InvariantCulture) + " CARCASSES",
                SpeciesBreakdown = BuildSpeciesBreakdown(
                    population, liveViews, herbivores, predators, births, deaths, deathsByCause),
                Season = seasons != null ? seasons.Season : SeasonKind.Spring,
                SeasonLabel = seasons != null
                    ? seasons.Season + "  ·  "
                      + Mathf.RoundToInt(Mathf.Clamp01(seasons.NormalizedSeason) * 100f).ToString(CultureInfo.InvariantCulture)
                      + "%"
                    : "Season unavailable",
                SeasonDetails = seasons != null
                    ? "Forage " + seasons.ForageMultiplier.ToString("0.00", CultureInfo.InvariantCulture)
                      + "x  ·  Temperature "
                      + Mathf.RoundToInt(Mathf.Clamp01(seasons.TemperatureNormalized) * 100f).ToString(CultureInfo.InvariantCulture)
                      + "%"
                    : "No season manager is active",
                NormalizedSeason = seasons != null ? Mathf.Clamp01(seasons.NormalizedSeason) : 0f,
                ActiveEvents = EventPanelPresenter.FormatActiveList(activeEvents, simulationTime)
            };
            return model;
        }

        static string BuildSpeciesBreakdown(
            IPopulationSnapshot population,
            IReadOnlyList<IAnalyticsCreatureView> liveViews,
            int herbivores,
            int predators,
            int births,
            int deaths,
            IReadOnlyDictionary<DeathCause, int> deathsByCause)
        {
            if (population is ISpeciesPopulationSnapshot history && history.Species != null
                && history.Species.Count > 0)
            {
                var historyBuilder = new StringBuilder(256);
                for (var i = 0; i < history.Species.Count; i++)
                {
                    var row = history.Species[i];
                    historyBuilder.Append(row.SpeciesId);
                    historyBuilder.Append(row.Role == CreatureRole.Predator ? " (predator): " : " (prey): ");
                    historyBuilder.Append(row.Alive.ToString(CultureInfo.InvariantCulture));
                    historyBuilder.Append(" alive  B");
                    historyBuilder.Append(row.Births.ToString(CultureInfo.InvariantCulture));
                    historyBuilder.Append(" D");
                    historyBuilder.AppendLine(row.Deaths.ToString(CultureInfo.InvariantCulture));
                }

                AppendTotals(historyBuilder, population, births, deaths, deathsByCause);
                return historyBuilder.ToString();
            }

            var counts = new Dictionary<string, SpeciesCount>();
            if (liveViews != null)
            {
                for (var i = 0; i < liveViews.Count; i++)
                {
                    var identity = liveViews[i]?.Identity;
                    if (identity == null)
                    {
                        continue;
                    }

                    var species = string.IsNullOrWhiteSpace(identity.SpeciesId)
                        ? (identity.Role == CreatureRole.Predator ? "predator" : "prey")
                        : identity.SpeciesId.Trim();
                    var key = ((int)identity.Role).ToString(CultureInfo.InvariantCulture) + ":" + species;
                    if (counts.TryGetValue(key, out var current))
                    {
                        current.Count++;
                    }
                    else
                    {
                        counts[key] = new SpeciesCount(species, identity.Role, 1);
                    }
                }
            }

            var rows = new List<SpeciesCount>(counts.Values);
            rows.Sort((left, right) =>
            {
                var roleOrder = left.Role.CompareTo(right.Role);
                return roleOrder != 0
                    ? roleOrder
                    : string.Compare(left.Name, right.Name, System.StringComparison.OrdinalIgnoreCase);
            });

            var builder = new StringBuilder(192);
            if (rows.Count == 0)
            {
                builder.AppendLine("Prey: " + herbivores.ToString(CultureInfo.InvariantCulture));
                builder.AppendLine("Predators: " + predators.ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                for (var i = 0; i < rows.Count; i++)
                {
                    var row = rows[i];
                    builder.Append(row.Name);
                    builder.Append(row.Role == CreatureRole.Predator ? " (predator): " : " (prey): ");
                    builder.AppendLine(row.Count.ToString(CultureInfo.InvariantCulture));
                }
            }

            AppendTotals(builder, population, births, deaths, deathsByCause);
            return builder.ToString();
        }

        static void AppendTotals(
            StringBuilder builder,
            IPopulationSnapshot population,
            int births,
            int deaths,
            IReadOnlyDictionary<DeathCause, int> deathsByCause)
        {
            builder.Append("Births " + births.ToString(CultureInfo.InvariantCulture));
            builder.Append("  ·  Deaths " + deaths.ToString(CultureInfo.InvariantCulture));
            if (population is IPopulationInterventionSnapshot interventions)
            {
                builder.Append("  ·  Added " + interventions.Added.ToString(CultureInfo.InvariantCulture));
                builder.Append(" / Removed " + interventions.Removed.ToString(CultureInfo.InvariantCulture));
            }

            if (deathsByCause == null || deathsByCause.Count == 0) return;
            builder.AppendLine();
            builder.Append("Causes: ");
            var first = true;
            var causes = (DeathCause[])System.Enum.GetValues(typeof(DeathCause));
            for (var i = 0; i < causes.Length; i++)
            {
                if (!deathsByCause.TryGetValue(causes[i], out var count) || count <= 0) continue;
                if (!first) builder.Append(", ");
                builder.Append(causes[i]);
                builder.Append(' ');
                builder.Append(count.ToString(CultureInfo.InvariantCulture));
                first = false;
            }
        }

        static int CountRole(IReadOnlyList<IAnalyticsCreatureView> liveViews, CreatureRole role)
        {
            if (liveViews == null)
            {
                return 0;
            }

            var count = 0;
            for (var i = 0; i < liveViews.Count; i++)
            {
                if (liveViews[i]?.Identity != null && liveViews[i].Identity.Role == role)
                {
                    count++;
                }
            }

            return count;
        }

        sealed class SpeciesCount
        {
            public SpeciesCount(string name, CreatureRole role, int count)
            {
                Name = name;
                Role = role;
                Count = count;
            }

            public string Name { get; }
            public CreatureRole Role { get; }
            public int Count { get; set; }
        }
    }
}
