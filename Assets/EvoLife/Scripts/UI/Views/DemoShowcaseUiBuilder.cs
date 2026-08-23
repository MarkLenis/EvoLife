using System;
using UnityEngine;
using UnityEngine.UI;

namespace EvoLife.UI
{
    public sealed class DemoShowcaseWidgets
    {
        public GameObject Root;
        public Text ChapterProgress;
        public Text ChapterTitle;
        public Text Explanation;
        public Text Story;
        public Text Why;
        public Text Lineage;
        public Text Charts;
        public Text EventBanner;
        public Text EventDeltas;
        public Text Status;
        public Button Back;
        public Button Next;
        public Button SkipIntro;
        public Button Sandbox;
        public Button ExperimentAction;
        public Text ExperimentActionLabel;
    }

    /// <summary>Runtime-built, resolution-independent UI for the professor-facing tour.</summary>
    public static class DemoShowcaseUiBuilder
    {
        static readonly Color Panel = new Color(0.025f, 0.04f, 0.055f, 0.91f);
        static readonly Color Accent = new Color(0.18f, 0.54f, 0.82f, 0.98f);
        static readonly Color Muted = new Color(0.72f, 0.79f, 0.84f, 1f);

        public static DemoShowcaseWidgets Build(
            Transform owner,
            Action back,
            Action next,
            Action skip,
            Action sandbox,
            Action experiment)
        {
            var root = new GameObject("ProfessorShowcase");
            root.transform.SetParent(owner, false);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 105;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            var w = new DemoShowcaseWidgets { Root = root };
            var ribbon = MakePanel(root.transform, "ChapterRibbon", new Vector2(0.285f, 0.80f), new Vector2(0.785f, 0.978f), Panel);
            w.ChapterProgress = MakeText(ribbon, "Progress", new Vector2(0.035f, 0.76f), new Vector2(0.38f, 0.96f), 14, Muted, TextAnchor.MiddleLeft);
            w.ChapterTitle = MakeText(ribbon, "Title", new Vector2(0.035f, 0.43f), new Vector2(0.96f, 0.80f), 27, Color.white, TextAnchor.MiddleLeft);
            w.ChapterTitle.fontStyle = FontStyle.Bold;
            w.Explanation = MakeText(ribbon, "Explanation", new Vector2(0.035f, 0.13f), new Vector2(0.96f, 0.46f), 15, Muted, TextAnchor.UpperLeft);

            var nav = MakePanel(ribbon, "Navigation", new Vector2(0.60f, 0.01f), new Vector2(0.97f, 0.20f), Color.clear);
            w.Back = MakeButton(nav, "Back", "Back", 0f, 0.30f, back, out _);
            w.Next = MakeButton(nav, "Next", "Next", 0.34f, 0.30f, next, out _);
            w.Sandbox = MakeButton(nav, "Sandbox", "Sandbox", 0.68f, 0.32f, sandbox, out _);
            w.SkipIntro = MakeButton(ribbon, "SkipIntro", "Skip intro", 0.035f, 0.18f, skip, out _);
            var skipRect = w.SkipIntro.GetComponent<RectTransform>();
            skipRect.anchorMin = new Vector2(0.035f, 0.01f); skipRect.anchorMax = new Vector2(0.20f, 0.20f);

            var story = MakePanel(root.transform, "AnimalStory", new Vector2(0.012f, 0.08f), new Vector2(0.278f, 0.55f), Panel);
            var storyHeader = MakeText(story, "Header", new Vector2(0.05f, 0.86f), new Vector2(0.95f, 0.97f), 19, Color.white, TextAnchor.MiddleLeft);
            storyHeader.text = "ANIMAL STORY"; storyHeader.fontStyle = FontStyle.Bold;
            w.Story = MakeText(story, "Story", new Vector2(0.05f, 0.39f), new Vector2(0.95f, 0.86f), 15, Muted, TextAnchor.UpperLeft);
            var whyPanel = MakePanel(story, "WhyPanel", new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.36f), new Color(0.09f, 0.19f, 0.25f, 0.92f));
            w.Why = MakeText(whyPanel, "Why", new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f), 16, new Color(0.65f, 0.9f, 1f), TextAnchor.MiddleLeft);

            var lineage = MakePanel(root.transform, "LineageComparison", new Vector2(0.012f, 0.57f), new Vector2(0.278f, 0.88f), Panel);
            w.Lineage = MakeText(lineage, "Lineage", new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.94f), 15, Muted, TextAnchor.UpperLeft);

            var charts = MakePanel(root.transform, "LiveEvidence", new Vector2(0.29f, 0.018f), new Vector2(0.715f, 0.19f), Panel);
            w.Charts = MakeText(charts, "Charts", new Vector2(0.035f, 0.12f), new Vector2(0.965f, 0.92f), 16, Color.white, TextAnchor.MiddleLeft);

            var eventPanel = MakePanel(root.transform, "EventImpact", new Vector2(0.728f, 0.24f), new Vector2(0.988f, 0.74f), Panel);
            w.EventBanner = MakeText(eventPanel, "Banner", new Vector2(0.05f, 0.74f), new Vector2(0.95f, 0.95f), 20, new Color(1f, 0.63f, 0.26f), TextAnchor.MiddleLeft);
            w.EventBanner.fontStyle = FontStyle.Bold;
            w.EventDeltas = MakeText(eventPanel, "Deltas", new Vector2(0.05f, 0.33f), new Vector2(0.95f, 0.75f), 15, Muted, TextAnchor.UpperLeft);
            w.ExperimentAction = MakeButton(eventPanel, "ExperimentAction", "Start wildfire", 0.05f, 0.90f, experiment, out var actionLabel);
            var actionRect = w.ExperimentAction.GetComponent<RectTransform>();
            actionRect.anchorMin = new Vector2(0.05f, 0.15f); actionRect.anchorMax = new Vector2(0.95f, 0.29f);
            w.ExperimentActionLabel = actionLabel;
            w.Status = MakeText(eventPanel, "Status", new Vector2(0.05f, 0.03f), new Vector2(0.95f, 0.14f), 13, new Color(0.62f, 0.84f, 1f), TextAnchor.MiddleLeft);
            return w;
        }

        static RectTransform MakePanel(Transform parent, string name, Vector2 min, Vector2 max, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
            var image = go.AddComponent<Image>(); image.color = color;
            return rect;
        }

        static Text MakeText(Transform parent, string name, Vector2 min, Vector2 max, int size, Color color, TextAnchor anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = min; rect.anchorMax = max;
            rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
            var text = go.AddComponent<Text>();
            text.font = HudFont.Resolve(); text.fontSize = size; text.color = color;
            text.alignment = anchor; text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow; text.raycastTarget = false;
            return text;
        }

        static Button MakeButton(Transform parent, string name, string label, float left, float width, Action callback, out Text text)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(left, 0f); rect.anchorMax = new Vector2(left + width, 1f);
            rect.offsetMin = new Vector2(2f, 2f); rect.offsetMax = new Vector2(-2f, -2f);
            var image = go.AddComponent<Image>(); image.color = Accent;
            var button = go.AddComponent<Button>(); button.targetGraphic = image;
            var colors = button.colors; colors.highlightedColor = new Color(0.32f, 0.68f, 1f); colors.disabledColor = new Color(0.18f, 0.22f, 0.25f, 0.72f); button.colors = colors;
            text = MakeText(go.transform, "Label", Vector2.zero, Vector2.one, 14, Color.white, TextAnchor.MiddleCenter);
            text.text = label; text.fontStyle = FontStyle.Bold;
            if (callback != null) button.onClick.AddListener(() => callback());
            return button;
        }
    }
}
