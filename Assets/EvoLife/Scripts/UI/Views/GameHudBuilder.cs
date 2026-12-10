using System;
using UnityEngine;
using UnityEngine.UI;
using EvoLife.Common;
using EvoLife.Presentation;

namespace EvoLife.UI
{
    public sealed class HudMeterWidgets
    {
        public GameObject Root;
        public Text Label;
        public Text Value;
        public RectTransform Fill;
        public Image FillImage;
    }

    public sealed class HudSpeedButton
    {
        public float Scale;
        public Button Button;
        public Image Background;
        public Text Label;
    }

    public sealed class GameHudWidgets
    {
        public GameObject Root;
        public GameObject ClockBadge;
        public GameObject EcosystemLab;
        public Text DayLabel;
        public Text PhaseLabel;
        public Text SeedLabel;
        public Image DayProgressFill;
        public Text SpeedLabel;
        public Button PauseToggle;
        public Text PauseToggleLabel;
        public Button JumpDawnButton;
        public Button JumpDuskButton;
        public HudSpeedButton[] SpeedButtons;
        public RectTransform Card;
        public GameObject CardBody;
        public Image Icon;
        public Text Title;
        public Text Subtitle;
        public Text Status;
        public HudMeterWidgets[] Meters;
        public Text Facts;
        public Text GenomeHeader;
        public Text GenomeFacts;
        public Text CompareTitle;
        public Text CompareFacts;
        public Text PopulationTitle;
        public Text SpeciesBreakdown;
        public Text PopulationSparklines;
        public Text BirthNames;
        public Text BirthCounts;
        public Text MortalityNames;
        public Text MortalityCounts;
        public Text SeasonLabel;
        public Text SeasonDetails;
        public Image SeasonProgressFill;
        public Text ActiveEvents;
        public Text ActionFeedback;
        public Button AddHerbivore;
        public Button RemoveHerbivore;
        public Button AddPredator;
        public Button RemovePredator;
        public Button[] EnvironmentButtons;
        public Button ResetWorldButton;
    }

    /// <summary>
    /// Builds the simulation HUD: a clock instrument and an ecosystem rail on the right, a
    /// creature readout on the left. Every panel is a fixed canvas-unit size pinned to a
    /// screen corner, so the chrome cannot overflow at any window aspect.
    /// Layout only — every value shown comes from a presenter.
    /// </summary>
    public static class GameHudBuilder
    {
        public const int MeterCount = 5;

        /// <summary>Card anchors. With no selection the card collapses to its header strip.</summary>
        public const float CardTopY = 0.92f;
        public const float CardExpandedBottomY = 0.16f;

        /// <summary>Header height in canvas units, so collapsing the card cannot squash it.</summary>
        public const float HeaderHeightUnits = 88f;

        const float CardLeftX = 0.00833f;
        const float CardRightX = 0.19583f;

        const float ClockHeight = 178f;
        const float LabHeight = 754f;
        const float Margin = EvoLifeTheme.ScreenMargin;
        const float Rail = EvoLifeTheme.RailWidth;
        const float Pad = 14f;

        public static Color SeverityColor(HudMeterSeverity severity)
        {
            switch (severity)
            {
                case HudMeterSeverity.Good: return EvoLifeTheme.Good;
                case HudMeterSeverity.Caution: return EvoLifeTheme.Caution;
                case HudMeterSeverity.Critical: return EvoLifeTheme.Critical;
                case HudMeterSeverity.Neutral: return EvoLifeTheme.Info;
                default: return new Color(0.30f, 0.36f, 0.37f, 1f);
            }
        }

        public static Color SpeedButtonColor(bool active) =>
            active ? EvoLifeTheme.ButtonActive : EvoLifeTheme.ButtonIdle;

        public static Color SeasonColor(SeasonKind season)
        {
            switch (season)
            {
                case SeasonKind.Spring: return EvoLifeTheme.AccentGreen;
                case SeasonKind.Summer: return new Color(0.906f, 0.749f, 0.298f, 1f);
                case SeasonKind.Autumn: return new Color(0.831f, 0.478f, 0.243f, 1f);
                case SeasonKind.Winter: return new Color(0.545f, 0.729f, 0.847f, 1f);
                default: return EvoLifeTheme.TextSecondary;
            }
        }

        public static GameHudWidgets Build(
            Transform owner,
            float[] speedScales,
            Action<float> onSpeed,
            Action onTogglePause,
            Action onJumpDawn,
            Action onJumpDusk,
            Action onResetWorld,
            Action<CreatureRole, int> onPopulationChange = null,
            Action<EnvironmentalEventKind> onEnvironmentChange = null)
        {
            var root = EvoLifeTheme.CreateCanvas(owner, "EvoLifeGameHud", 90);
            var widgets = new GameHudWidgets { Root = root };
            BuildBrandMark(root.transform);
            BuildClockBadge(root.transform, speedScales, onSpeed, onTogglePause, onJumpDawn, onJumpDusk, widgets);
            BuildCreatureCard(root.transform, widgets);
            BuildEcosystemLab(
                root.transform,
                onResetWorld,
                onPopulationChange,
                onEnvironmentChange,
                widgets);
            return widgets;
        }

        /// <summary>A quiet mark in the corner so the running app still reads as EvoLife.</summary>
        static void BuildBrandMark(Transform parent)
        {
            var slot = EvoLifeTheme.CornerPanel(
                parent, "BrandMark", new Vector2(0f, 1f),
                new Vector2(Margin + 2f, -Margin), new Vector2(160f, 30f), Color.clear, false);

            var wordmark = EvoLifeTheme.Label(
                slot, "Wordmark", EvoLifeTheme.Title, new Color(0.902f, 0.937f, 0.925f, 0.72f),
                TextAnchor.MiddleLeft, true);
            wordmark.text = "EvoLife";
        }

        // ---------------------------------------------------------------------
        // Clock instrument, top right
        // ---------------------------------------------------------------------

        static void BuildClockBadge(
            Transform parent,
            float[] speedScales,
            Action<float> onSpeed,
            Action onTogglePause,
            Action onJumpDawn,
            Action onJumpDusk,
            GameHudWidgets widgets)
        {
            var badge = EvoLifeTheme.CornerPanel(
                parent, "ClockBadge", new Vector2(1f, 1f),
                new Vector2(-Margin, -Margin), new Vector2(Rail, ClockHeight), EvoLifeTheme.Panel);
            widgets.ClockBadge = badge.gameObject;

            var header = EvoLifeTheme.Row(badge, "Header", 14f, 30f, Pad);
            widgets.DayLabel = EvoLifeTheme.Label(
                EvoLifeTheme.Slice(header, "Day", 0f, 0.62f, 0f),
                "Text", EvoLifeTheme.Title, EvoLifeTheme.TextPrimary, TextAnchor.MiddleLeft, true);
            widgets.SpeedLabel = EvoLifeTheme.Label(
                EvoLifeTheme.Slice(header, "Speed", 0.62f, 0.38f, 0f),
                "Text", EvoLifeTheme.Small, EvoLifeTheme.TextSecondary, TextAnchor.MiddleRight);

            var phase = EvoLifeTheme.Row(badge, "Phase", 48f, 20f, Pad);
            widgets.PhaseLabel = EvoLifeTheme.Label(
                phase, "Text", EvoLifeTheme.Small, EvoLifeTheme.TextSecondary, TextAnchor.MiddleLeft);

            widgets.DayProgressFill = EvoLifeTheme.Bar(badge, "DayTrack", 74f, 5f, EvoLifeTheme.AccentTeal, Pad);

            var speedRow = EvoLifeTheme.Row(badge, "SpeedRow", 88f, 28f, Pad);
            var slots = (speedScales != null ? speedScales.Length : 0) + 1;
            var slotWidth = 1f / Mathf.Max(1, slots);

            widgets.PauseToggle = EvoLifeTheme.CreateButton(
                EvoLifeTheme.Slice(speedRow, "PauseToggle", 0f, slotWidth),
                "PauseToggle", "Pause", EvoLifeTheme.Small, out var pauseImage, out var pauseLabel);
            widgets.PauseToggleLabel = pauseLabel;
            pauseImage.color = EvoLifeTheme.ButtonIdle;
            if (onTogglePause != null) widgets.PauseToggle.onClick.AddListener(() => onTogglePause());

            var buttons = new HudSpeedButton[speedScales != null ? speedScales.Length : 0];
            for (var i = 0; i < buttons.Length; i++)
            {
                var scale = speedScales[i];
                var text = SimulationControlPresenter.FormatSpeed(scale);
                var button = EvoLifeTheme.CreateButton(
                    EvoLifeTheme.Slice(speedRow, "Speed" + text, (i + 1) * slotWidth, slotWidth),
                    "Speed" + text, text, EvoLifeTheme.Small, out var background, out var label);
                if (onSpeed != null) button.onClick.AddListener(() => onSpeed(scale));
                buttons[i] = new HudSpeedButton
                {
                    Scale = scale,
                    Button = button,
                    Background = background,
                    Label = label
                };
            }

            widgets.SpeedButtons = buttons;

            var skipRow = EvoLifeTheme.Row(badge, "TimeSkipRow", 122f, 24f, Pad);
            widgets.JumpDuskButton = EvoLifeTheme.CreateButton(
                EvoLifeTheme.Slice(skipRow, "JumpDusk", 0f, 0.5f),
                "JumpDusk", "Dusk  [", EvoLifeTheme.Micro, out _, out _);
            widgets.JumpDawnButton = EvoLifeTheme.CreateButton(
                EvoLifeTheme.Slice(skipRow, "JumpDawn", 0.5f, 0.5f),
                "JumpDawn", "]  Dawn", EvoLifeTheme.Micro, out _, out _);
            if (onJumpDusk != null) widgets.JumpDuskButton.onClick.AddListener(() => onJumpDusk());
            if (onJumpDawn != null) widgets.JumpDawnButton.onClick.AddListener(() => onJumpDawn());

            var seedRow = EvoLifeTheme.Row(badge, "SeedRow", 152f, 16f, Pad);
            widgets.SeedLabel = EvoLifeTheme.Label(
                seedRow, "Text", EvoLifeTheme.Micro, EvoLifeTheme.TextMicro, TextAnchor.MiddleLeft);
        }

        // ---------------------------------------------------------------------
        // Creature readout, left
        // ---------------------------------------------------------------------

        static void BuildCreatureCard(Transform parent, GameHudWidgets widgets)
        {
            var card = EvoLifeTheme.NewRect(parent, "CreatureCard");
            card.anchorMin = new Vector2(CardLeftX, CardExpandedBottomY);
            card.anchorMax = new Vector2(CardRightX, CardTopY);
            card.offsetMin = Vector2.zero;
            card.offsetMax = Vector2.zero;
            var cardImage = card.gameObject.AddComponent<Image>();
            cardImage.sprite = EvoLifeTheme.RoundedPanel;
            cardImage.type = Image.Type.Sliced;
            cardImage.color = EvoLifeTheme.Panel;
            widgets.Card = card;

            var header = EvoLifeTheme.Row(card, "Header", 0f, HeaderHeightUnits, 0f, EvoLifeTheme.PanelRaised, true);

            var iconRect = EvoLifeTheme.NewRect(header, "Icon");
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(Pad, 0f);
            iconRect.sizeDelta = new Vector2(48f, 48f);
            widgets.Icon = iconRect.gameObject.AddComponent<Image>();
            widgets.Icon.preserveAspect = true;
            widgets.Icon.raycastTarget = false;

            var titleBlock = EvoLifeTheme.NewRect(header, "TitleBlock");
            titleBlock.anchorMin = Vector2.zero;
            titleBlock.anchorMax = Vector2.one;
            titleBlock.offsetMin = new Vector2(Pad + 60f, 0f);
            titleBlock.offsetMax = new Vector2(-Pad, 0f);

            widgets.Title = EvoLifeTheme.Label(
                EvoLifeTheme.Row(titleBlock, "Title", 20f, 28f, 0f),
                "Text", EvoLifeTheme.Title, EvoLifeTheme.TextPrimary, TextAnchor.MiddleLeft, true);
            widgets.Subtitle = EvoLifeTheme.Label(
                EvoLifeTheme.Row(titleBlock, "Subtitle", 50f, 22f, 0f),
                "Text", EvoLifeTheme.Small, EvoLifeTheme.TextSecondary, TextAnchor.UpperLeft);

            var body = EvoLifeTheme.NewRect(card, "Body");
            body.anchorMin = Vector2.zero;
            body.anchorMax = Vector2.one;
            body.offsetMin = Vector2.zero;
            body.offsetMax = new Vector2(0f, -HeaderHeightUnits);
            widgets.CardBody = body.gameObject;

            widgets.Status = EvoLifeTheme.Label(
                EvoLifeTheme.Row(body, "Status", 12f, 20f, Pad),
                "Text", EvoLifeTheme.Body, EvoLifeTheme.AccentGreenHot, TextAnchor.MiddleLeft);

            var meters = new HudMeterWidgets[MeterCount];
            const float meterTop = 42f;
            const float meterHeight = 34f;
            for (var i = 0; i < MeterCount; i++)
            {
                meters[i] = Meter(body, i, meterTop + i * meterHeight);
            }

            widgets.Meters = meters;

            EvoLifeTheme.Rule(body, "Rule", 218f, Pad);

            widgets.Facts = EvoLifeTheme.Label(
                EvoLifeTheme.Row(body, "Facts", 230f, 132f, Pad),
                "Text", EvoLifeTheme.Small, EvoLifeTheme.TextSecondary, TextAnchor.UpperLeft);
            widgets.Facts.lineSpacing = 1.14f;

            widgets.GenomeHeader = EvoLifeTheme.Label(
                EvoLifeTheme.Row(body, "GenomeHeader", 370f, 16f, Pad),
                "Text", EvoLifeTheme.Micro, EvoLifeTheme.TextMicro, TextAnchor.LowerLeft, true);
            widgets.GenomeHeader.text = EvoLifeTheme.Spaced("Genome");

            widgets.GenomeFacts = EvoLifeTheme.Label(
                EvoLifeTheme.Row(body, "GenomeFacts", 392f, 172f, Pad),
                "Text", EvoLifeTheme.Small, EvoLifeTheme.AccentGreen, TextAnchor.UpperLeft);
            widgets.GenomeFacts.lineSpacing = 1.12f;
            widgets.GenomeFacts.verticalOverflow = VerticalWrapMode.Overflow;

            widgets.CompareTitle = EvoLifeTheme.Label(
                EvoLifeTheme.Row(body, "CompareTitle", 574f, 20f, Pad),
                "Text", EvoLifeTheme.Small, EvoLifeTheme.AccentTeal, TextAnchor.MiddleLeft, true);
            widgets.CompareTitle.gameObject.SetActive(false);

            widgets.CompareFacts = EvoLifeTheme.Label(
                EvoLifeTheme.Row(body, "CompareFacts", 598f, 92f, Pad),
                "Text", EvoLifeTheme.Small, EvoLifeTheme.TextSecondary, TextAnchor.UpperLeft);
            widgets.CompareFacts.gameObject.SetActive(false);
        }

        static HudMeterWidgets Meter(RectTransform parent, int index, float top)
        {
            var row = EvoLifeTheme.Row(parent, "Meter" + index, top, 30f, Pad);

            var textRow = EvoLifeTheme.Row(row, "Text", 0f, 17f, 0f);
            var label = EvoLifeTheme.Label(
                EvoLifeTheme.Slice(textRow, "Label", 0f, 0.5f, 0f),
                "Text", EvoLifeTheme.Small, EvoLifeTheme.TextSecondary, TextAnchor.MiddleLeft);
            var value = EvoLifeTheme.Label(
                EvoLifeTheme.Slice(textRow, "Value", 0.5f, 0.5f, 0f),
                "Text", EvoLifeTheme.Small, EvoLifeTheme.TextPrimary, TextAnchor.MiddleRight);

            var fillImage = EvoLifeTheme.Bar(row, "Track", 21f, 6f, EvoLifeTheme.Good, 0f);

            return new HudMeterWidgets
            {
                Root = row.gameObject,
                Label = label,
                Value = value,
                Fill = fillImage.rectTransform,
                FillImage = fillImage
            };
        }

        // ---------------------------------------------------------------------
        // Ecosystem rail, right
        // ---------------------------------------------------------------------

        static void BuildEcosystemLab(
            Transform parent,
            Action onResetWorld,
            Action<CreatureRole, int> onPopulationChange,
            Action<EnvironmentalEventKind> onEnvironmentChange,
            GameHudWidgets widgets)
        {
            var panel = EvoLifeTheme.CornerPanel(
                parent, "EcosystemLab", new Vector2(1f, 1f),
                new Vector2(-Margin, -(Margin + ClockHeight + 10f)),
                new Vector2(Rail, LabHeight), EvoLifeTheme.Panel);
            widgets.EcosystemLab = panel.gameObject;

            var headerRow = EvoLifeTheme.Row(panel, "Header", 14f, 22f, Pad);
            var header = EvoLifeTheme.Label(
                EvoLifeTheme.Slice(headerRow, "Title", 0f, 0.60f, 0f),
                "Text", EvoLifeTheme.Heading, EvoLifeTheme.TextPrimary, TextAnchor.MiddleLeft, true);
            header.text = EvoLifeTheme.Spaced("Ecosystem");
            widgets.ResetWorldButton = EvoLifeTheme.CreateButton(
                EvoLifeTheme.Slice(headerRow, "ResetWorld", 0.62f, 0.38f, 0f),
                "ResetWorld", "Reset world", EvoLifeTheme.Micro, out _, out _);
            if (onResetWorld != null) widgets.ResetWorldButton.onClick.AddListener(() => onResetWorld());
            else widgets.ResetWorldButton.interactable = false;

            EvoLifeTheme.Rule(panel, "HeaderRule", 46f, Pad);

            widgets.PopulationTitle = EvoLifeTheme.Label(
                EvoLifeTheme.Row(panel, "PopulationTitle", 56f, 20f, Pad),
                "Text", EvoLifeTheme.Body, EvoLifeTheme.TextPrimary, TextAnchor.MiddleLeft, true);

            widgets.SpeciesBreakdown = EvoLifeTheme.Label(
                EvoLifeTheme.Row(panel, "SpeciesBreakdown", 82f, 54f, Pad),
                "Text", EvoLifeTheme.Small, EvoLifeTheme.TextSecondary, TextAnchor.UpperLeft);
            widgets.SpeciesBreakdown.lineSpacing = 1.18f;

            // Two lines: the sparkline string carries four series and was being clipped to
            // "Prey" when the row only had room for one.
            widgets.PopulationSparklines = EvoLifeTheme.Label(
                EvoLifeTheme.Row(panel, "PopulationSparklines", 138f, 32f, Pad),
                "Text", EvoLifeTheme.Micro, EvoLifeTheme.AccentTeal, TextAnchor.UpperLeft);
            widgets.PopulationSparklines.lineSpacing = 1.15f;

            // Births per role, paired with the mortality block below it so the two halves of
            // the population balance can be read against each other.
            EvoLifeTheme.SectionLabel(
                EvoLifeTheme.Row(panel, "BirthsHeader", 178f, 14f, Pad), "Text", "Births");

            var birthRow = EvoLifeTheme.Row(panel, "Births", 196f, 40f, Pad);
            widgets.BirthNames = EvoLifeTheme.Label(
                EvoLifeTheme.Slice(birthRow, "Names", 0f, 0.66f, 0f),
                "Text", EvoLifeTheme.Small, EvoLifeTheme.TextSecondary, TextAnchor.UpperLeft);
            widgets.BirthNames.lineSpacing = 1.18f;
            widgets.BirthCounts = EvoLifeTheme.Label(
                EvoLifeTheme.Slice(birthRow, "Counts", 0.66f, 0.34f, 0f),
                "Text", EvoLifeTheme.Small, EvoLifeTheme.AccentGreenHot, TextAnchor.UpperRight);
            widgets.BirthCounts.lineSpacing = 1.18f;

            // Mortality: always rendered in full, including zeros. A cause that reads 0 is a
            // result, and hiding it is how the breakdown became invisible on a healthy run.
            EvoLifeTheme.SectionLabel(
                EvoLifeTheme.Row(panel, "MortalityHeader", 246f, 14f, Pad), "Text", "Deaths by cause");

            var mortality = EvoLifeTheme.Row(panel, "Mortality", 264f, 92f, Pad);
            widgets.MortalityNames = EvoLifeTheme.Label(
                EvoLifeTheme.Slice(mortality, "Names", 0f, 0.66f, 0f),
                "Text", EvoLifeTheme.Small, EvoLifeTheme.TextSecondary, TextAnchor.UpperLeft);
            widgets.MortalityNames.lineSpacing = 1.18f;
            widgets.MortalityCounts = EvoLifeTheme.Label(
                EvoLifeTheme.Slice(mortality, "Counts", 0.66f, 0.34f, 0f),
                "Text", EvoLifeTheme.Small, EvoLifeTheme.TextPrimary, TextAnchor.UpperRight);
            widgets.MortalityCounts.lineSpacing = 1.18f;

            // Season instrument
            var season = EvoLifeTheme.Row(panel, "SeasonPanel", 366f, 66f, Pad, EvoLifeTheme.PanelInset, true);
            widgets.SeasonLabel = EvoLifeTheme.Label(
                EvoLifeTheme.Row(season, "SeasonHeader", 10f, 20f, 12f),
                "Text", EvoLifeTheme.Body, EvoLifeTheme.TextPrimary, TextAnchor.MiddleLeft, true);
            widgets.SeasonDetails = EvoLifeTheme.Label(
                EvoLifeTheme.Row(season, "SeasonDetails", 32f, 16f, 12f),
                "Text", EvoLifeTheme.Micro, EvoLifeTheme.TextSecondary, TextAnchor.MiddleLeft);
            widgets.SeasonProgressFill = EvoLifeTheme.Bar(season, "SeasonTrack", 54f, 5f, EvoLifeTheme.AccentGreen, 12f);

            // Population controls
            EvoLifeTheme.SectionLabel(
                EvoLifeTheme.Row(panel, "PopulationControlsHeader", 444f, 14f, Pad), "Text", "Population");

            BuildCounterRow(
                EvoLifeTheme.Row(panel, "PreyControls", 462f, 28f, Pad),
                "Prey", out var removePrey, out var addPrey);
            widgets.RemoveHerbivore = removePrey;
            widgets.AddHerbivore = addPrey;

            BuildCounterRow(
                EvoLifeTheme.Row(panel, "PredatorControls", 494f, 28f, Pad),
                "Predators", out var removePredator, out var addPredator);
            widgets.RemovePredator = removePredator;
            widgets.AddPredator = addPredator;

            AddPopulationListener(widgets.RemoveHerbivore, onPopulationChange, CreatureRole.Herbivore, -1);
            AddPopulationListener(widgets.AddHerbivore, onPopulationChange, CreatureRole.Herbivore, 1);
            AddPopulationListener(widgets.RemovePredator, onPopulationChange, CreatureRole.Predator, -1);
            AddPopulationListener(widgets.AddPredator, onPopulationChange, CreatureRole.Predator, 1);

            // Environment controls
            EvoLifeTheme.SectionLabel(
                EvoLifeTheme.Row(panel, "EnvironmentHeader", 532f, 14f, Pad), "Text", "Environment");

            var kinds = EventPanelPresenter.TriggerableKinds;
            widgets.EnvironmentButtons = new Button[kinds.Length];
            const int columns = 2;
            const float eventRowHeight = 28f;
            const float eventGap = 5f;
            const float eventTop = 552f;
            var eventRows = Mathf.CeilToInt(kinds.Length / (float)columns);
            var eventSlots = new RectTransform[eventRows];
            for (var row = 0; row < eventRows; row++)
            {
                eventSlots[row] = EvoLifeTheme.Row(
                    panel, "EventRow" + row, eventTop + row * (eventRowHeight + eventGap), eventRowHeight, Pad);
            }

            for (var i = 0; i < kinds.Length; i++)
            {
                var kind = kinds[i];
                var column = i % columns;
                var button = EvoLifeTheme.CreateButton(
                    EvoLifeTheme.Slice(eventSlots[i / columns], kind + "Slot", column * 0.5f, 0.5f, 5f),
                    kind.ToString(),
                    EventPanelPresenter.FormatDisplayName(kind),
                    EvoLifeTheme.Micro,
                    out _,
                    out _);
                if (onEnvironmentChange != null) button.onClick.AddListener(() => onEnvironmentChange(kind));
                else button.interactable = false;
                widgets.EnvironmentButtons[i] = button;
            }

            var afterEvents = eventTop + eventRows * (eventRowHeight + eventGap);

            EvoLifeTheme.Rule(panel, "FooterRule", afterEvents + 4f, Pad);

            widgets.ActiveEvents = EvoLifeTheme.Label(
                EvoLifeTheme.Row(panel, "ActiveEvents", afterEvents + 14f, 18f, Pad),
                "Text", EvoLifeTheme.Micro, EvoLifeTheme.TextSecondary, TextAnchor.MiddleLeft);

            widgets.ActionFeedback = EvoLifeTheme.Label(
                EvoLifeTheme.Row(panel, "ActionFeedback", afterEvents + 36f, 18f, Pad),
                "Text", EvoLifeTheme.Micro, EvoLifeTheme.AccentGreenHot, TextAnchor.MiddleLeft);
        }

        static void BuildCounterRow(RectTransform row, string label, out Button remove, out Button add)
        {
            var caption = EvoLifeTheme.Label(
                EvoLifeTheme.Slice(row, "Label", 0f, 0.5f, 0f),
                "Text", EvoLifeTheme.Small, EvoLifeTheme.TextPrimary, TextAnchor.MiddleLeft);
            caption.text = label;
            remove = EvoLifeTheme.CreateButton(
                EvoLifeTheme.Slice(row, "Remove", 0.52f, 0.23f, 5f),
                "Remove", "−1", EvoLifeTheme.Small, out _, out _);
            add = EvoLifeTheme.CreateButton(
                EvoLifeTheme.Slice(row, "Add", 0.77f, 0.23f, 5f),
                "Add", "+1", EvoLifeTheme.Small, out _, out _);
        }

        static void AddPopulationListener(
            Button button,
            Action<CreatureRole, int> callback,
            CreatureRole role,
            int delta)
        {
            if (button == null) return;
            if (callback == null)
            {
                button.interactable = false;
                return;
            }

            button.onClick.AddListener(() => callback(role, delta));
        }

        /// <summary>
        /// Expands the card to full height for a selection, or collapses it to the header
        /// strip so an empty HUD does not sit on the world as a dead rectangle.
        /// </summary>
        public static void SetCardExpanded(GameHudWidgets widgets, bool expanded)
        {
            if (widgets == null || widgets.Card == null) return;

            var card = widgets.Card;
            card.anchorMin = new Vector2(card.anchorMin.x, expanded ? CardExpandedBottomY : CardTopY);
            card.offsetMax = Vector2.zero;
            card.offsetMin = new Vector2(0f, expanded ? 0f : -HeaderHeightUnits);
            if (widgets.CardBody != null) widgets.CardBody.SetActive(expanded);
        }

        /// <summary>Sets a left-anchored bar to a 0-1 fraction of its track.</summary>
        public static void ApplyFill(RectTransform fill, float normalized) => EvoLifeTheme.Fill(fill, normalized);
    }
}
