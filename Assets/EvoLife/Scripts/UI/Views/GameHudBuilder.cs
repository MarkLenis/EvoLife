using System;
using UnityEngine;
using UnityEngine.UI;
using EvoLife.Common;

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
        public Image DayProgressFill;
        public Text SpeedLabel;
        public Button PauseToggle;
        public Text PauseToggleLabel;
        public HudSpeedButton[] SpeedButtons;
        public RectTransform Card;
        public GameObject CardBody;
        public Image Icon;
        public Text Title;
        public Text Subtitle;
        public Text Status;
        public HudMeterWidgets[] Meters;
        public Text Facts;
        public Text PopulationTitle;
        public Text SpeciesBreakdown;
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
    }

    /// <summary>
    /// Builds the player HUD canvas at runtime: a top-right day/speed badge and a
    /// creature card. Layout only — every value shown comes from a presenter.
    /// </summary>
    public static class GameHudBuilder
    {
        public const int MeterCount = 5;

        /// <summary>Card anchors. With no selection the card collapses to its header strip.</summary>
        public const float CardTopY = 0.60f;
        public const float CardExpandedBottomY = 0.085f;

        /// <summary>Header height in canvas units, so collapsing the card cannot squash it.</summary>
        public const float HeaderHeightUnits = 86f;

        static readonly Color PanelColor = new Color(0.06f, 0.07f, 0.09f, 0.82f);
        static readonly Color PanelAccent = new Color(0.11f, 0.13f, 0.16f, 0.92f);
        static readonly Color TrackColor = new Color(1f, 1f, 1f, 0.12f);
        static readonly Color MutedText = new Color(0.72f, 0.76f, 0.80f, 1f);
        static readonly Color ButtonIdle = new Color(0.16f, 0.19f, 0.23f, 0.95f);
        static readonly Color ButtonActive = new Color(0.29f, 0.55f, 0.85f, 1f);

        public static Color SeverityColor(HudMeterSeverity severity)
        {
            switch (severity)
            {
                case HudMeterSeverity.Good:
                    return new Color(0.36f, 0.78f, 0.42f, 1f);
                case HudMeterSeverity.Caution:
                    return new Color(0.93f, 0.73f, 0.25f, 1f);
                case HudMeterSeverity.Critical:
                    return new Color(0.88f, 0.30f, 0.26f, 1f);
                case HudMeterSeverity.Neutral:
                    return new Color(0.45f, 0.62f, 0.85f, 1f);
                default:
                    return new Color(0.35f, 0.36f, 0.40f, 1f);
            }
        }

        public static Color SpeedButtonColor(bool active) => active ? ButtonActive : ButtonIdle;

        public static Color SeasonColor(SeasonKind season)
        {
            switch (season)
            {
                case SeasonKind.Spring: return new Color(0.40f, 0.78f, 0.48f, 1f);
                case SeasonKind.Summer: return new Color(0.95f, 0.75f, 0.28f, 1f);
                case SeasonKind.Autumn: return new Color(0.86f, 0.46f, 0.20f, 1f);
                case SeasonKind.Winter: return new Color(0.58f, 0.76f, 0.94f, 1f);
                default: return MutedText;
            }
        }

        public static GameHudWidgets Build(
            Transform owner,
            float[] speedScales,
            Action<float> onSpeed,
            Action onTogglePause,
            Action<CreatureRole, int> onPopulationChange = null,
            Action<EnvironmentalEventKind> onEnvironmentChange = null)
        {
            var root = new GameObject("EvoLifeGameHud");
            if (owner != null)
            {
                root.transform.SetParent(owner, false);
            }

            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            var font = HudFont.Resolve();
            var widgets = new GameHudWidgets { Root = root };
            BuildClockBadge(root.transform, font, speedScales, onSpeed, onTogglePause, widgets);
            BuildCreatureCard(root.transform, font, widgets);
            BuildEcosystemLab(root.transform, font, onPopulationChange, onEnvironmentChange, widgets);
            return widgets;
        }

        static void BuildClockBadge(
            Transform parent,
            Font font,
            float[] speedScales,
            Action<float> onSpeed,
            Action onTogglePause,
            GameHudWidgets widgets)
        {
            var badge = Panel(parent, "ClockBadge", new Vector2(0.795f, 0.822f), new Vector2(0.988f, 0.978f), PanelColor);
            widgets.ClockBadge = badge.gameObject;

            widgets.DayLabel = Label(
                badge, "DayLabel", new Vector2(0.04f, 0.55f), new Vector2(0.60f, 1f),
                28, TextAnchor.MiddleLeft, Color.white, font);
            widgets.DayLabel.fontStyle = FontStyle.Bold;

            widgets.SpeedLabel = Label(
                badge, "SpeedReadout", new Vector2(0.60f, 0.55f), new Vector2(0.96f, 1f),
                20, TextAnchor.MiddleRight, new Color(0.80f, 0.84f, 0.88f, 1f), font);

            widgets.PhaseLabel = Label(
                badge, "PhaseLabel", new Vector2(0.04f, 0.40f), new Vector2(0.96f, 0.55f),
                14, TextAnchor.MiddleLeft, MutedText, font);

            var track = Panel(badge, "DayTrack", new Vector2(0.04f, 0.325f), new Vector2(0.96f, 0.385f), TrackColor);
            var fill = new GameObject("DayFill");
            fill.transform.SetParent(track, false);
            var fillRect = fill.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            fillRect.pivot = new Vector2(0f, 0.5f);
            widgets.DayProgressFill = fill.AddComponent<Image>();
            widgets.DayProgressFill.raycastTarget = false;

            var controls = Panel(badge, "SpeedRow", new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.30f), Color.clear);
            var slots = (speedScales != null ? speedScales.Length : 0) + 1;
            var slotWidth = 1f / Mathf.Max(1, slots);

            widgets.PauseToggle = FlatButton(controls, "PauseToggle", "Pause", 0f, slotWidth, font, out var pauseImage, out var pauseLabel);
            widgets.PauseToggleLabel = pauseLabel;
            pauseImage.color = ButtonIdle;
            if (onTogglePause != null)
            {
                widgets.PauseToggle.onClick.AddListener(() => onTogglePause());
            }

            var buttons = new HudSpeedButton[speedScales != null ? speedScales.Length : 0];
            for (var i = 0; i < buttons.Length; i++)
            {
                var scale = speedScales[i];
                var text = SimulationControlPresenter.FormatSpeed(scale);
                var button = FlatButton(
                    controls, "Speed" + text, text, (i + 1) * slotWidth, slotWidth, font,
                    out var background, out var label);
                if (onSpeed != null)
                {
                    button.onClick.AddListener(() => onSpeed(scale));
                }

                buttons[i] = new HudSpeedButton
                {
                    Scale = scale,
                    Button = button,
                    Background = background,
                    Label = label
                };
            }

            widgets.SpeedButtons = buttons;
        }

        static void BuildCreatureCard(Transform parent, Font font, GameHudWidgets widgets)
        {
            var card = Panel(
                parent,
                "CreatureCard",
                new Vector2(0.012f, CardExpandedBottomY),
                new Vector2(0.262f, CardTopY),
                PanelColor);
            widgets.Card = card;

            var header = Panel(card, "Header", new Vector2(0f, 1f), new Vector2(1f, 1f), PanelAccent);
            header.offsetMin = new Vector2(0f, -HeaderHeightUnits);
            header.offsetMax = Vector2.zero;

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(header, false);
            var iconRect = iconGo.AddComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.04f, 0.16f);
            iconRect.anchorMax = new Vector2(0.04f, 0.16f);
            iconRect.pivot = new Vector2(0f, 0f);
            iconRect.sizeDelta = new Vector2(56f, 56f);
            widgets.Icon = iconGo.AddComponent<Image>();
            widgets.Icon.preserveAspect = true;
            widgets.Icon.raycastTarget = false;

            widgets.Title = Label(
                header, "Title", new Vector2(0.26f, 0.46f), new Vector2(0.97f, 0.92f),
                21, TextAnchor.LowerLeft, Color.white, font);
            widgets.Title.fontStyle = FontStyle.Bold;

            widgets.Subtitle = Label(
                header, "Subtitle", new Vector2(0.26f, 0.1f), new Vector2(0.97f, 0.46f),
                14, TextAnchor.UpperLeft, MutedText, font);

            var body = new GameObject("Body");
            body.transform.SetParent(card, false);
            var bodyRect = body.AddComponent<RectTransform>();
            bodyRect.anchorMin = Vector2.zero;
            bodyRect.anchorMax = Vector2.one;
            bodyRect.offsetMin = Vector2.zero;
            bodyRect.offsetMax = new Vector2(0f, -HeaderHeightUnits);
            widgets.CardBody = body;

            widgets.Status = Label(
                bodyRect, "Status", new Vector2(0.05f, 0.9f), new Vector2(0.95f, 0.975f),
                15, TextAnchor.MiddleLeft, new Color(0.85f, 0.88f, 0.92f, 1f), font);

            var meters = new HudMeterWidgets[MeterCount];
            const float meterTop = 0.875f;
            const float meterHeight = 0.093f;
            for (var i = 0; i < MeterCount; i++)
            {
                var top = meterTop - (i * meterHeight);
                meters[i] = Meter(bodyRect, i, top - meterHeight + 0.014f, top, font);
            }

            widgets.Meters = meters;

            widgets.Facts = Label(
                bodyRect, "Facts", new Vector2(0.05f, 0.02f), new Vector2(0.95f, 0.395f),
                13, TextAnchor.UpperLeft, MutedText, font);
        }

        static void BuildEcosystemLab(
            Transform parent,
            Font font,
            Action<CreatureRole, int> onPopulationChange,
            Action<EnvironmentalEventKind> onEnvironmentChange,
            GameHudWidgets widgets)
        {
            var panel = Panel(
                parent,
                "EcosystemLab",
                new Vector2(0.728f, 0.025f),
                new Vector2(0.988f, 0.805f),
                PanelColor);
            widgets.EcosystemLab = panel.gameObject;

            var header = Label(
                panel, "EcosystemHeader", new Vector2(0.045f, 0.925f), new Vector2(0.955f, 0.985f),
                20, TextAnchor.MiddleLeft, Color.white, font);
            header.text = "ECOSYSTEM LAB";
            header.fontStyle = FontStyle.Bold;

            widgets.PopulationTitle = Label(
                panel, "PopulationTitle", new Vector2(0.045f, 0.865f), new Vector2(0.955f, 0.925f),
                17, TextAnchor.MiddleLeft, new Color(0.82f, 0.90f, 1f, 1f), font);
            widgets.SpeciesBreakdown = Label(
                panel, "SpeciesBreakdown", new Vector2(0.045f, 0.715f), new Vector2(0.955f, 0.865f),
                14, TextAnchor.UpperLeft, MutedText, font);

            var seasonPanel = Panel(
                panel, "SeasonPanel", new Vector2(0.035f, 0.585f), new Vector2(0.965f, 0.705f), PanelAccent);
            widgets.SeasonLabel = Label(
                seasonPanel, "SeasonLabel", new Vector2(0.035f, 0.53f), new Vector2(0.965f, 0.96f),
                17, TextAnchor.MiddleLeft, Color.white, font);
            widgets.SeasonLabel.fontStyle = FontStyle.Bold;
            widgets.SeasonDetails = Label(
                seasonPanel, "SeasonDetails", new Vector2(0.035f, 0.18f), new Vector2(0.965f, 0.53f),
                12, TextAnchor.MiddleLeft, MutedText, font);
            var seasonTrack = Panel(
                seasonPanel, "SeasonTrack", new Vector2(0.035f, 0.08f), new Vector2(0.965f, 0.15f), TrackColor);
            var seasonFill = new GameObject("SeasonFill");
            seasonFill.transform.SetParent(seasonTrack, false);
            var seasonFillRect = seasonFill.AddComponent<RectTransform>();
            seasonFillRect.anchorMin = Vector2.zero;
            seasonFillRect.anchorMax = new Vector2(0f, 1f);
            seasonFillRect.offsetMin = Vector2.zero;
            seasonFillRect.offsetMax = Vector2.zero;
            seasonFillRect.pivot = new Vector2(0f, 0.5f);
            widgets.SeasonProgressFill = seasonFill.AddComponent<Image>();
            widgets.SeasonProgressFill.color = new Color(0.40f, 0.75f, 0.48f, 1f);
            widgets.SeasonProgressFill.raycastTarget = false;

            var populationHeader = Label(
                panel, "PopulationControlsHeader", new Vector2(0.045f, 0.535f), new Vector2(0.955f, 0.585f),
                13, TextAnchor.MiddleLeft, MutedText, font);
            populationHeader.text = "CHANGE POPULATION  (one animal per click)";

            var preyRow = Panel(panel, "PreyControls", new Vector2(0.035f, 0.475f), new Vector2(0.965f, 0.535f), Color.clear);
            var preyLabel = Label(
                preyRow, "Label", new Vector2(0f, 0f), new Vector2(0.42f, 1f),
                14, TextAnchor.MiddleLeft, Color.white, font);
            preyLabel.text = "Prey";
            widgets.RemoveHerbivore = FlatButton(preyRow, "RemovePrey", "-1", 0.44f, 0.26f, font, out _, out _);
            widgets.AddHerbivore = FlatButton(preyRow, "AddPrey", "+1", 0.72f, 0.26f, font, out _, out _);

            var predatorRow = Panel(panel, "PredatorControls", new Vector2(0.035f, 0.415f), new Vector2(0.965f, 0.475f), Color.clear);
            var predatorLabel = Label(
                predatorRow, "Label", new Vector2(0f, 0f), new Vector2(0.42f, 1f),
                14, TextAnchor.MiddleLeft, Color.white, font);
            predatorLabel.text = "Predators";
            widgets.RemovePredator = FlatButton(predatorRow, "RemovePredator", "-1", 0.44f, 0.26f, font, out _, out _);
            widgets.AddPredator = FlatButton(predatorRow, "AddPredator", "+1", 0.72f, 0.26f, font, out _, out _);

            AddPopulationListener(widgets.RemoveHerbivore, onPopulationChange, CreatureRole.Herbivore, -1);
            AddPopulationListener(widgets.AddHerbivore, onPopulationChange, CreatureRole.Herbivore, 1);
            AddPopulationListener(widgets.RemovePredator, onPopulationChange, CreatureRole.Predator, -1);
            AddPopulationListener(widgets.AddPredator, onPopulationChange, CreatureRole.Predator, 1);

            var environmentHeader = Label(
                panel, "EnvironmentHeader", new Vector2(0.045f, 0.36f), new Vector2(0.955f, 0.415f),
                13, TextAnchor.MiddleLeft, MutedText, font);
            environmentHeader.text = "CHANGE ENVIRONMENT";

            var eventArea = Panel(panel, "EnvironmentControls", new Vector2(0.035f, 0.105f), new Vector2(0.965f, 0.36f), Color.clear);
            var kinds = EventPanelPresenter.TriggerableKinds;
            widgets.EnvironmentButtons = new Button[kinds.Length];
            const int columns = 2;
            var rows = Mathf.CeilToInt(kinds.Length / (float)columns);
            for (var i = 0; i < kinds.Length; i++)
            {
                var kind = kinds[i];
                var row = i / columns;
                var column = i % columns;
                var rowTop = 1f - row / (float)rows;
                var rowBottom = 1f - (row + 1) / (float)rows;
                var rowPanel = Panel(
                    eventArea,
                    "EventSlot" + i,
                    new Vector2(column * 0.5f, rowBottom),
                    new Vector2((column + 1) * 0.5f, rowTop),
                    Color.clear);
                var button = FlatButton(
                    rowPanel,
                    kind.ToString(),
                    EventPanelPresenter.FormatDisplayName(kind),
                    0f,
                    1f,
                    font,
                    out _,
                    out var buttonLabel);
                buttonLabel.fontSize = 12;
                if (onEnvironmentChange != null)
                {
                    button.onClick.AddListener(() => onEnvironmentChange(kind));
                }
                else
                {
                    button.interactable = false;
                }

                widgets.EnvironmentButtons[i] = button;
            }

            widgets.ActiveEvents = Label(
                panel, "ActiveEvents", new Vector2(0.045f, 0.047f), new Vector2(0.955f, 0.105f),
                12, TextAnchor.MiddleLeft, MutedText, font);
            widgets.ActionFeedback = Label(
                panel, "ActionFeedback", new Vector2(0.045f, 0.005f), new Vector2(0.955f, 0.047f),
                12, TextAnchor.MiddleLeft, new Color(0.63f, 0.82f, 1f, 1f), font);
        }

        static void AddPopulationListener(
            Button button,
            Action<CreatureRole, int> callback,
            CreatureRole role,
            int delta)
        {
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
            if (widgets == null || widgets.Card == null)
            {
                return;
            }

            var card = widgets.Card;
            card.anchorMin = new Vector2(card.anchorMin.x, expanded ? CardExpandedBottomY : CardTopY);
            card.offsetMax = Vector2.zero;
            card.offsetMin = new Vector2(0f, expanded ? 0f : -HeaderHeightUnits);
            if (widgets.CardBody != null)
            {
                widgets.CardBody.SetActive(expanded);
            }
        }

        static HudMeterWidgets Meter(RectTransform parent, int index, float bottom, float top, Font font)
        {
            var rowGo = new GameObject("Meter" + index);
            rowGo.transform.SetParent(parent, false);
            var row = rowGo.AddComponent<RectTransform>();
            row.anchorMin = new Vector2(0.05f, bottom);
            row.anchorMax = new Vector2(0.95f, top);
            row.offsetMin = Vector2.zero;
            row.offsetMax = Vector2.zero;

            var label = Label(row, "Label", new Vector2(0f, 0.52f), new Vector2(0.35f, 1f),
                13, TextAnchor.LowerLeft, MutedText, font);
            var value = Label(row, "Value", new Vector2(0.35f, 0.52f), new Vector2(1f, 1f),
                13, TextAnchor.LowerRight, new Color(0.88f, 0.90f, 0.93f, 1f), font);

            var track = Panel(row, "Track", new Vector2(0f, 0.05f), new Vector2(1f, 0.45f), TrackColor);
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(track, false);
            var fillRect = fillGo.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            fillRect.pivot = new Vector2(0f, 0.5f);
            var fillImage = fillGo.AddComponent<Image>();
            fillImage.raycastTarget = false;

            return new HudMeterWidgets
            {
                Root = rowGo,
                Label = label,
                Value = value,
                Fill = fillRect,
                FillImage = fillImage
            };
        }

        /// <summary>Sets a left-anchored bar to a 0-1 fraction of its track.</summary>
        public static void ApplyFill(RectTransform fill, float normalized)
        {
            if (fill == null)
            {
                return;
            }

            var clamped = normalized < 0f ? 0f : normalized > 1f ? 1f : normalized;
            fill.anchorMax = new Vector2(clamped, 1f);
            fill.offsetMax = Vector2.zero;
            fill.offsetMin = Vector2.zero;
        }

        static RectTransform Panel(Transform parent, string name, Vector2 min, Vector2 max, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = color.a > 0.01f;
            return rect;
        }

        static Text Label(
            Transform parent,
            string name,
            Vector2 min,
            Vector2 max,
            int fontSize,
            TextAnchor anchor,
            Color color,
            Font font)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        static Button FlatButton(
            Transform parent,
            string name,
            string label,
            float anchorMinX,
            float width,
            Font font,
            out Image background,
            out Text text)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(anchorMinX, 0f);
            rect.anchorMax = new Vector2(anchorMinX + width, 1f);
            rect.offsetMin = new Vector2(2f, 2f);
            rect.offsetMax = new Vector2(-2f, -2f);
            background = go.AddComponent<Image>();
            background.color = ButtonIdle;
            var button = go.AddComponent<Button>();
            button.targetGraphic = background;

            var textGo = new GameObject("Label");
            textGo.transform.SetParent(go.transform, false);
            var textRect = textGo.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            text = textGo.AddComponent<Text>();
            text.font = font;
            text.fontSize = 14;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.text = label;
            text.raycastTarget = false;
            return button;
        }
    }
}
