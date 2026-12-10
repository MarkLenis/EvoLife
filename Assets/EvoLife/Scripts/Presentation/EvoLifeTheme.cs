using UnityEngine;
using UnityEngine.UI;

namespace EvoLife.Presentation
{
    /// <summary>
    /// One visual language for every EvoLife screen. The start screen and the in-world
    /// simulation HUD both read their colours, type scale, and widget shapes from here so
    /// the two cannot drift apart. Layout and styling only: no screen owns simulation state.
    /// </summary>
    public static class EvoLifeTheme
    {
        // ---- Surfaces -------------------------------------------------------
        // Deep desaturated teal-black rather than neutral grey, so instrument chrome sits
        // on the green world without fighting it.
        public static readonly Color Scrim = new Color(0.023f, 0.047f, 0.051f, 0.78f);
        public static readonly Color Panel = new Color(0.051f, 0.090f, 0.098f, 0.92f);
        public static readonly Color PanelRaised = new Color(0.078f, 0.141f, 0.157f, 0.96f);
        public static readonly Color PanelInset = new Color(0.031f, 0.063f, 0.071f, 0.70f);
        public static readonly Color Divider = new Color(0.133f, 0.220f, 0.239f, 1f);

        /// <summary>Light ground for the EvoLife mark, which is drawn dark-on-white.</summary>
        public static readonly Color LogoPlate = new Color(0.965f, 0.976f, 0.969f, 1f);
        public static readonly Color Track = new Color(1f, 1f, 1f, 0.09f);

        // ---- Text -----------------------------------------------------------
        public static readonly Color TextPrimary = new Color(0.902f, 0.937f, 0.925f, 1f);
        public static readonly Color TextSecondary = new Color(0.576f, 0.663f, 0.655f, 1f);
        public static readonly Color TextMicro = new Color(0.424f, 0.518f, 0.510f, 1f);

        // ---- Accent (taken from the EvoLife mark: leaf green into circuit teal) ----
        public static readonly Color AccentGreen = new Color(0.310f, 0.706f, 0.467f, 1f);
        public static readonly Color AccentTeal = new Color(0.173f, 0.576f, 0.627f, 1f);
        public static readonly Color AccentGreenHot = new Color(0.404f, 0.808f, 0.557f, 1f);

        // ---- Controls -------------------------------------------------------
        public static readonly Color ButtonIdle = new Color(0.106f, 0.180f, 0.196f, 0.95f);
        public static readonly Color ButtonHover = new Color(0.145f, 0.243f, 0.259f, 1f);
        public static readonly Color ButtonActive = new Color(0.173f, 0.576f, 0.627f, 1f);
        public static readonly Color ButtonDisabled = new Color(0.078f, 0.118f, 0.129f, 0.75f);

        // ---- Semantic -------------------------------------------------------
        public static readonly Color Good = new Color(0.310f, 0.706f, 0.467f, 1f);
        public static readonly Color Caution = new Color(0.878f, 0.639f, 0.243f, 1f);
        public static readonly Color Critical = new Color(0.824f, 0.376f, 0.247f, 1f);
        public static readonly Color Info = new Color(0.361f, 0.604f, 0.820f, 1f);

        // ---- Type scale (canvas units at the 1920x1080 reference) ------------
        public const int Display = 34;
        public const int Title = 21;
        public const int Heading = 16;
        public const int Body = 14;
        public const int Small = 13;
        public const int Micro = 11;

        // ---- Metrics --------------------------------------------------------
        public const float ScreenMargin = 16f;
        public const float RailWidth = 360f;
        public const float PanelPadding = 12f;
        public const float RowGap = 6f;
        public const float CornerRadius = 6f;
        public const float ControlHeight = 26f;

        static Font cachedFont;
        static Sprite cachedRounded;
        static Sprite cachedRoundedSmall;
        static Sprite cachedSoftDisc;
        static Sprite cachedVignette;
        static Sprite cachedLogo;
        static bool logoProbed;

        /// <summary>
        /// Resolves the built-in UI face. Unity 6 renamed Arial.ttf to LegacyRuntime.ttf and
        /// throws on the old name, so probe both before falling back to an OS font.
        /// </summary>
        public static Font UiFont
        {
            get
            {
                if (cachedFont != null) return cachedFont;
                cachedFont = TryBuiltinFont("LegacyRuntime.ttf") ?? TryBuiltinFont("Arial.ttf");
                if (cachedFont == null) cachedFont = UnityEngine.Font.CreateDynamicFontFromOSFont("Arial", 14);
                return cachedFont;
            }
        }

        static Font TryBuiltinFont(string resourceName)
        {
            try { return Resources.GetBuiltinResource<Font>(resourceName); }
            catch (System.ArgumentException) { return null; }
        }

        /// <summary>
        /// The EvoLife mark, loaded from Resources so the standalone player carries it.
        /// Returns null when the artwork has not been imported; callers fall back to a
        /// drawn wordmark rather than showing an empty box.
        /// </summary>
        public static Sprite Logo
        {
            get
            {
                if (logoProbed) return cachedLogo;
                logoProbed = true;
                cachedLogo = Resources.Load<Sprite>("Presentation/UI/EvoLifeLogo");
                if (cachedLogo == null)
                {
                    var texture = Resources.Load<Texture2D>("Presentation/UI/EvoLifeLogo");
                    if (texture != null)
                    {
                        cachedLogo = Sprite.Create(
                            texture,
                            new Rect(0f, 0f, texture.width, texture.height),
                            new Vector2(0.5f, 0.5f),
                            100f);
                    }
                }

                return cachedLogo;
            }
        }

        // ---------------------------------------------------------------------
        // Rounded-rectangle sprites. Generated in code so the UI needs no imported
        // art and every panel, button, and bar shares the same corner language.
        // ---------------------------------------------------------------------

        public static Sprite RoundedPanel => cachedRounded != null
            ? cachedRounded
            : cachedRounded = BuildRounded(8);

        public static Sprite RoundedPill => cachedRoundedSmall != null
            ? cachedRoundedSmall
            : cachedRoundedSmall = BuildRounded(4);

        /// <summary>Soft-edged disc used for the out-of-focus backdrop blobs and motes.</summary>
        public static Sprite SoftDisc => cachedSoftDisc != null
            ? cachedSoftDisc
            : cachedSoftDisc = BuildRadial(128, false);

        /// <summary>Inverse radial: clear at the centre, opaque at the corners.</summary>
        public static Sprite Vignette => cachedVignette != null
            ? cachedVignette
            : cachedVignette = BuildRadial(192, true);

        static Sprite BuildRadial(int size, bool inverted)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = inverted ? "EvoLifeVignette" : "EvoLifeSoftDisc",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color32[size * size];
            var half = size * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = (x + 0.5f - half) / half;
                    var dy = (y + 0.5f - half) / half;
                    var radius = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha;
                    if (inverted)
                    {
                        alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.25f, radius));
                    }
                    else
                    {
                        // Squared falloff reads as genuine defocus rather than a hard disc.
                        var edge = Mathf.Clamp01(1f - radius);
                        alpha = edge * edge;
                    }

                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha) * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            var sprite = Sprite.Create(
                texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = texture.name + "Sprite";
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        static Sprite BuildRounded(int radius)
        {
            var size = radius * 2 + 2;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "EvoLifeRounded" + radius,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color32[size * size];
            var half = size * 0.5f;
            var inner = half - radius;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = Mathf.Abs(x + 0.5f - half) - inner;
                    var dy = Mathf.Abs(y + 0.5f - half) - inner;
                    var outside = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude;
                    var distance = outside + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
                    var alpha = Mathf.Clamp01(0.5f - distance);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            var sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
            sprite.name = "EvoLifeRoundedSprite" + radius;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        // ---------------------------------------------------------------------
        // Widget factory
        // ---------------------------------------------------------------------

        /// <summary>Creates a screen-space overlay canvas that scales from 1920x1080.</summary>
        public static GameObject CreateCanvas(Transform owner, string name, int sortingOrder)
        {
            var root = new GameObject(name);
            if (owner != null) root.transform.SetParent(owner, false);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();
            return root;
        }

        /// <summary>A panel pinned to one screen corner at a fixed canvas-unit size.</summary>
        public static RectTransform CornerPanel(
            Transform parent,
            string name,
            Vector2 corner,
            Vector2 offset,
            Vector2 size,
            Color color,
            bool rounded = true)
        {
            var rect = NewRect(parent, name);
            rect.anchorMin = corner;
            rect.anchorMax = corner;
            rect.pivot = corner;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
            Paint(rect, color, rounded);
            return rect;
        }

        /// <summary>A full-bleed layer filling its parent.</summary>
        public static RectTransform Stretch(Transform parent, string name, Color color, bool rounded = false)
        {
            var rect = NewRect(parent, name);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Paint(rect, color, rounded);
            return rect;
        }

        /// <summary>
        /// A horizontal band inside a fixed panel, measured in canvas units down from the
        /// panel's top edge. Stacking in pixels keeps the layout readable and predictable.
        /// </summary>
        public static RectTransform Row(
            Transform parent,
            string name,
            float top,
            float height,
            float inset = PanelPadding,
            Color color = default,
            bool rounded = false)
        {
            var rect = NewRect(parent, name);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -top);
            rect.sizeDelta = new Vector2(-inset * 2f, height);
            if (color.a > 0.001f) Paint(rect, color, rounded);
            return rect;
        }

        /// <summary>A horizontal slice of a row, positioned by normalized width.</summary>
        public static RectTransform Slice(Transform parent, string name, float x, float width, float gap = 3f)
        {
            var rect = NewRect(parent, name);
            rect.anchorMin = new Vector2(x, 0f);
            rect.anchorMax = new Vector2(x + width, 1f);
            rect.offsetMin = new Vector2(gap * 0.5f, 0f);
            rect.offsetMax = new Vector2(-gap * 0.5f, 0f);
            return rect;
        }

        public static Text Label(
            Transform parent,
            string name,
            int fontSize,
            Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft,
            bool bold = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var text = go.AddComponent<Text>();
            text.font = UiFont;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            if (bold) text.fontStyle = FontStyle.Bold;
            return text;
        }

        /// <summary>Uppercase section marker. Letter-spaced by hand because uGUI has no tracking.</summary>
        public static Text SectionLabel(Transform parent, string name, string content)
        {
            var text = Label(parent, name, Micro, TextMicro, TextAnchor.LowerLeft, true);
            text.text = Spaced(content);
            return text;
        }

        /// <summary>Fakes letter-spacing for small uppercase labels.</summary>
        public static string Spaced(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            var builder = new System.Text.StringBuilder(value.Length * 2);
            for (var i = 0; i < value.Length; i++)
            {
                builder.Append(char.ToUpperInvariant(value[i]));
                if (i < value.Length - 1) builder.Append(' ');
            }

            return builder.ToString();
        }

        public static Button CreateButton(
            Transform parent,
            string name,
            string label,
            int fontSize,
            out Image background,
            out Text text,
            bool primary = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            background = go.AddComponent<Image>();
            background.sprite = RoundedPill;
            background.type = Image.Type.Sliced;
            background.color = primary ? AccentGreen : ButtonIdle;

            var button = go.AddComponent<Button>();
            button.targetGraphic = background;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = primary ? new Color(1.08f, 1.08f, 1.08f, 1f) : new Color(1.35f, 1.35f, 1.35f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            var labelRect = NewRect(go.transform, "Label");
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            text = labelRect.gameObject.AddComponent<Text>();
            text.font = UiFont;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = primary ? new Color(0.04f, 0.12f, 0.08f, 1f) : TextPrimary;
            text.text = label;
            text.raycastTarget = false;
            if (primary) text.fontStyle = FontStyle.Bold;
            return button;
        }

        /// <summary>A left-anchored progress bar. Returns the fill so callers can size it.</summary>
        public static Image Bar(Transform parent, string name, float top, float height, Color fillColor, float inset = PanelPadding)
        {
            var track = Row(parent, name, top, height, inset, Track, true);
            var fillRect = NewRect(track, "Fill");
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            fillRect.pivot = new Vector2(0f, 0.5f);
            var fill = fillRect.gameObject.AddComponent<Image>();
            fill.sprite = RoundedPill;
            fill.type = Image.Type.Sliced;
            fill.color = fillColor;
            fill.raycastTarget = false;
            return fill;
        }

        /// <summary>A one-unit hairline used to separate sections inside a panel.</summary>
        public static void Rule(Transform parent, string name, float top, float inset = PanelPadding)
        {
            Row(parent, name, top, 1f, inset, Divider);
        }

        /// <summary>Sets a left-anchored bar to a 0-1 fraction of its track.</summary>
        public static void Fill(RectTransform fill, float normalized)
        {
            if (fill == null) return;
            var clamped = normalized < 0f ? 0f : normalized > 1f ? 1f : normalized;
            fill.anchorMax = new Vector2(clamped, 1f);
            fill.offsetMax = Vector2.zero;
            fill.offsetMin = Vector2.zero;
        }

        public static RectTransform NewRect(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<RectTransform>();
        }

        static void Paint(RectTransform rect, Color color, bool rounded)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = color.a > 0.01f;
            if (rounded)
            {
                image.sprite = RoundedPanel;
                image.type = Image.Type.Sliced;
            }
        }
    }
}
