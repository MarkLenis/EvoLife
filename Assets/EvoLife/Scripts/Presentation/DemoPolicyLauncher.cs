using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using EvoLife.AI;

namespace EvoLife.Presentation
{
    public static class DemoLaunchState
    {
        public static bool HasSelection { get; private set; }
        public static DemoLaunchOptions Current { get; private set; } =
            new DemoLaunchOptions(DemoPolicyMode.ScriptedBaseline, 42, DemoLaunchPurpose.Showcase);
#if UNITY_EDITOR
        public static bool ForceInteractiveSelectionForTests { get; set; }
#endif

        /// <summary>
        /// True while the start screen owns the display. The HUD listens so the world
        /// chrome stays off the entry screen; UI must not be referenced from Presentation.
        /// </summary>
        public static bool StartScreenVisible { get; private set; }

        public static event Action<bool> StartScreenVisibilityChanged;

        public static void SetStartScreenVisible(bool value)
        {
            if (StartScreenVisible == value) return;
            StartScreenVisible = value;
            StartScreenVisibilityChanged?.Invoke(value);
        }

        public static void Select(DemoLaunchOptions options)
        {
            Current = options;
            HasSelection = true;
        }

        public static void ClearSelection()
        {
            Current = new DemoLaunchOptions(
                DemoPolicyMode.ScriptedBaseline,
                42,
                DemoLaunchPurpose.Showcase);
            HasSelection = false;
        }
    }

    /// <summary>
    /// The start screen: the EvoLife mark, a world seed, and one way in, over a living
    /// out-of-focus backdrop. Policy selection is resolved automatically — the learned policy
    /// runs when its model catalog is ready and the deterministic planner takes over when it
    /// is not, so the entry screen never asks the viewer to make an engineering decision.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class DemoPolicyLauncher : MonoBehaviour
    {
        static readonly Color Backdrop = new Color(0.031f, 0.055f, 0.059f, 1f);
        static readonly Color SeedWell = new Color(0.020f, 0.043f, 0.047f, 0.92f);

        const float CardWidth = 540f;
        const float BottomPad = 34f;
        const float Inset = 34f;

        PresentationDemoBootstrap bootstrap;
        PresentationPolicyCatalog catalog;
        GameObject root;
        InputField seedField;
        bool visible;
        bool pausedSimulation;
        int seed = 42;

        public void Configure(
            PresentationDemoBootstrap owner,
            PresentationPolicyCatalog policyCatalog,
            bool requireSelection)
        {
            bootstrap = owner;
            catalog = policyCatalog;
            seed = DemoLaunchState.HasSelection ? DemoLaunchState.Current.Seed : 42;
            EnsureBuilt();
            if (seedField != null) seedField.text = seed.ToString(CultureInfo.InvariantCulture);
            SetVisible(requireSelection);
            if (requireSelection)
            {
                pausedSimulation = true;
                Time.timeScale = 0f;
            }
        }

        void OnDestroy()
        {
            if (visible) DemoLaunchState.SetStartScreenVisible(false);
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8)) SetVisible(!visible);
            if (!visible) return;
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Launch();
        }

        void SetVisible(bool value)
        {
            visible = value;
            if (root != null) root.SetActive(value);
            DemoLaunchState.SetStartScreenVisible(value);
        }

        // -------------------------------------------------------------------------
        // Construction
        // -------------------------------------------------------------------------

        void EnsureBuilt()
        {
            if (root != null || Application.isBatchMode) return;

            root = EvoLifeTheme.CreateCanvas(transform, "EvoLifeStartScreen", 200);

            // The backdrop is decoration; the card is the only way into the simulation. Never
            // let a failure in the former prevent the latter from being built.
            try
            {
                StartScreenBackdrop.Create(root.transform, Backdrop);
            }
            catch (Exception error)
            {
                Debug.LogWarning("EvoLife start screen backdrop unavailable: " + error.Message);
                EvoLifeTheme.Stretch(root.transform, "Backdrop", Backdrop);
            }

            var card = EvoLifeTheme.CornerPanel(
                root.transform, "StartCard", new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(CardWidth, 360f), EvoLifeTheme.PanelRaised);

            var brandBottom = BuildBrand(card);
            EvoLifeTheme.Rule(card, "Rule", brandBottom + 24f, Inset);
            BuildSeed(card, brandBottom + 48f);
            var contentBottom = BuildStart(card, brandBottom + 166f);

            // Height follows the content, so the card stays correctly proportioned whether or
            // not the logo artwork is present. The card is centre-pivoted and its rows anchor
            // to the top edge, so resizing keeps everything in place.
            card.sizeDelta = new Vector2(CardWidth, contentBottom + BottomPad);

            EnsureEventSystem();
            root.SetActive(false);
        }

        /// <summary>Returns the y offset just below the brand block.</summary>
        float BuildBrand(RectTransform card)
        {
            var logo = EvoLifeTheme.Logo;
            if (logo != null)
            {
                // The mark is drawn dark-on-white, so it gets a light plate and stays legible
                // whether the PNG ships transparent or with its own white ground.
                var plate = EvoLifeTheme.NewRect(card, "LogoPlate");
                plate.anchorMin = new Vector2(0.5f, 1f);
                plate.anchorMax = new Vector2(0.5f, 1f);
                plate.pivot = new Vector2(0.5f, 1f);
                plate.anchoredPosition = new Vector2(0f, -30f);
                plate.sizeDelta = new Vector2(324f, 96f);
                var plateImage = plate.gameObject.AddComponent<Image>();
                plateImage.sprite = EvoLifeTheme.RoundedPanel;
                plateImage.type = Image.Type.Sliced;
                plateImage.color = EvoLifeTheme.LogoPlate;
                plateImage.raycastTarget = false;

                var mark = EvoLifeTheme.NewRect(plate, "Mark");
                mark.anchorMin = Vector2.zero;
                mark.anchorMax = Vector2.one;
                mark.offsetMin = new Vector2(18f, 12f);
                mark.offsetMax = new Vector2(-18f, -12f);
                var image = mark.gameObject.AddComponent<Image>();
                image.sprite = logo;
                image.preserveAspect = true;
                image.raycastTarget = false;
                return 126f;
            }

            var wordmark = EvoLifeTheme.Label(
                EvoLifeTheme.Row(card, "Wordmark", 34f, 60f, Inset),
                "Text", 52, EvoLifeTheme.TextPrimary, TextAnchor.MiddleCenter, true);
            wordmark.text = "EvoLife";
            return 100f;
        }

        void BuildSeed(RectTransform card, float top)
        {
            var caption = EvoLifeTheme.Label(
                EvoLifeTheme.Row(card, "SeedCaption", top, 16f, Inset),
                "Text", EvoLifeTheme.Micro, EvoLifeTheme.TextMicro, TextAnchor.MiddleCenter, true);
            caption.text = EvoLifeTheme.Spaced("World seed");

            var row = EvoLifeTheme.Row(card, "SeedRow", top + 24f, 60f, Inset);

            var well = EvoLifeTheme.Slice(row, "SeedWell", 0f, 0.60f, 10f);
            var wellImage = well.gameObject.AddComponent<Image>();
            wellImage.sprite = EvoLifeTheme.RoundedPanel;
            wellImage.type = Image.Type.Sliced;
            wellImage.color = SeedWell;

            var textRect = EvoLifeTheme.NewRect(well, "Text");
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(16f, 0f);
            textRect.offsetMax = new Vector2(-16f, 0f);
            var text = textRect.gameObject.AddComponent<Text>();
            text.font = EvoLifeTheme.UiFont;
            text.fontSize = 38;
            text.fontStyle = FontStyle.Bold;
            text.color = EvoLifeTheme.TextPrimary;
            text.alignment = TextAnchor.MiddleCenter;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;

            seedField = well.gameObject.AddComponent<InputField>();
            seedField.textComponent = text;
            seedField.targetGraphic = wellImage;
            seedField.contentType = InputField.ContentType.IntegerNumber;
            seedField.characterLimit = 9;
            seedField.text = seed.ToString(CultureInfo.InvariantCulture);
            seedField.onValueChanged.AddListener(OnSeedChanged);

            var randomize = EvoLifeTheme.CreateButton(
                EvoLifeTheme.Slice(row, "Randomize", 0.62f, 0.38f, 10f),
                "RandomizeSeed", EvoLifeTheme.Spaced("Randomize"), EvoLifeTheme.Micro,
                out var background, out _);
            background.color = EvoLifeTheme.ButtonIdle;
            randomize.onClick.AddListener(RandomizeSeed);
        }

        /// <summary>Returns the y offset of the bottom of the last element.</summary>
        float BuildStart(RectTransform card, float top)
        {
            var start = EvoLifeTheme.CreateButton(
                EvoLifeTheme.Row(card, "StartRow", top, 58f, Inset),
                "StartSimulation", EvoLifeTheme.Spaced("Start simulation"), 20,
                out var background, out _, true);
            background.color = EvoLifeTheme.AccentGreen;
            start.onClick.AddListener(Launch);
            return top + 58f;
        }

        // -------------------------------------------------------------------------
        // Behaviour
        // -------------------------------------------------------------------------

        void OnSeedChanged(string value)
        {
            if (int.TryParse(value, out var parsed)) seed = parsed;
        }

        void RandomizeSeed()
        {
            seed = UnityEngine.Random.Range(1, 100000);
            if (seedField != null) seedField.text = seed.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Learned policy when its models are ready, deterministic planner otherwise.</summary>
        DemoPolicyMode ResolvePolicy()
        {
            return catalog != null && catalog.IsReadyForInference(out _)
                ? DemoPolicyMode.LearnedPpo
                : DemoPolicyMode.ScriptedBaseline;
        }

        void Launch()
        {
            DemoLaunchState.Select(new DemoLaunchOptions(ResolvePolicy(), seed, DemoLaunchPurpose.Showcase));
            SetVisible(false);
            if (pausedSimulation && bootstrap != null && !bootstrap.IsWired)
            {
                pausedSimulation = false;
                Time.timeScale = 1f;
                bootstrap.Wire();
                return;
            }

            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }
    }
}
