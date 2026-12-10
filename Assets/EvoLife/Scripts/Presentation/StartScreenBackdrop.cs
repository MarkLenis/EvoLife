using UnityEngine;
using UnityEngine.UI;

namespace EvoLife.Presentation
{
    /// <summary>
    /// A living, out-of-focus backdrop for the start screen.
    /// <para>
    /// It deliberately does not render the simulation. The world cannot exist yet — the seed
    /// that generates it is still being chosen on this very screen, and the bootstrap keeps the
    /// world builder dormant until the viewer commits. So the backdrop paints the *idea* of the
    /// world instead: soft biome-coloured masses drifting past a camera that never quite
    /// focuses, with pollen motes rising through them.
    /// </para>
    /// <para>
    /// Everything here runs on unscaled time, because the start screen holds
    /// <see cref="Time.timeScale"/> at zero while it waits.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StartScreenBackdrop : MonoBehaviour
    {
        struct Drifter
        {
            public RectTransform Rect;
            public Vector2 Amplitude;
            public float SpeedX;
            public float SpeedY;
            public float PhaseX;
            public float PhaseY;
            public float BaseSize;
            public float PulseSpeed;
            public float PulsePhase;
            public float PulseAmount;
        }

        struct Mote
        {
            public RectTransform Rect;
            public float Rise;
            public float SwaySpeed;
            public float SwayAmount;
            public float Phase;
            public float StartY;
        }

        // Biome masses, in the same family as the world's grassland / forest / wetland / rocky.
        static readonly Color[] BiomeTints =
        {
            new Color(0.216f, 0.408f, 0.259f, 1f), // grassland
            new Color(0.109f, 0.259f, 0.196f, 1f), // forest
            new Color(0.113f, 0.318f, 0.325f, 1f), // wetland
            new Color(0.310f, 0.294f, 0.204f, 1f), // rocky shelf
            new Color(0.153f, 0.365f, 0.286f, 1f), // meadow
        };

        Drifter[] drifters;
        Mote[] motes;
        float elapsed;

        /// <summary>Builds the backdrop layers into a full-bleed rect and starts them moving.</summary>
        public static StartScreenBackdrop Create(Transform canvas, Color baseColor)
        {
            var layer = EvoLifeTheme.Stretch(canvas, "Backdrop", baseColor);
            var backdrop = layer.gameObject.AddComponent<StartScreenBackdrop>();
            backdrop.BuildLayers(layer);
            return backdrop;
        }

        void BuildLayers(RectTransform layer)
        {
            var random = new System.Random(20260825);

            drifters = new Drifter[7];
            for (var i = 0; i < drifters.Length; i++)
            {
                var tint = BiomeTints[i % BiomeTints.Length];
                var size = Next(random, 620f, 1120f);
                var rect = EvoLifeTheme.NewRect(layer, "Mass" + i);
                var anchor = new Vector2(Next(random, -0.05f, 1.05f), Next(random, -0.05f, 1.05f));
                rect.anchorMin = anchor;
                rect.anchorMax = anchor;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(size, size * Next(random, 0.62f, 0.94f));

                var image = rect.gameObject.AddComponent<Image>();
                image.sprite = EvoLifeTheme.SoftDisc;
                image.raycastTarget = false;
                image.color = new Color(tint.r, tint.g, tint.b, Next(random, 0.30f, 0.58f));

                drifters[i] = new Drifter
                {
                    Rect = rect,
                    Amplitude = new Vector2(Next(random, 40f, 130f), Next(random, 26f, 84f)),
                    SpeedX = Next(random, 0.045f, 0.115f),
                    SpeedY = Next(random, 0.035f, 0.095f),
                    PhaseX = Next(random, 0f, 6.28f),
                    PhaseY = Next(random, 0f, 6.28f),
                    BaseSize = size,
                    PulseSpeed = Next(random, 0.05f, 0.13f),
                    PulsePhase = Next(random, 0f, 6.28f),
                    PulseAmount = Next(random, 0.03f, 0.085f)
                };
            }

            motes = new Mote[26];
            for (var i = 0; i < motes.Length; i++)
            {
                var rect = EvoLifeTheme.NewRect(layer, "Mote" + i);
                var anchor = new Vector2(Next(random, 0.02f, 0.98f), Next(random, 0f, 1f));
                rect.anchorMin = anchor;
                rect.anchorMax = anchor;
                rect.pivot = new Vector2(0.5f, 0.5f);
                var size = Next(random, 3f, 8f);
                rect.sizeDelta = new Vector2(size, size);

                var image = rect.gameObject.AddComponent<Image>();
                image.sprite = EvoLifeTheme.SoftDisc;
                image.raycastTarget = false;
                var warm = Next(random, 0f, 1f) > 0.65f;
                var tint = warm ? EvoLifeTheme.AccentGreenHot : EvoLifeTheme.AccentTeal;
                image.color = new Color(tint.r, tint.g, tint.b, Next(random, 0.16f, 0.44f));

                motes[i] = new Mote
                {
                    Rect = rect,
                    Rise = Next(random, 9f, 26f),
                    SwaySpeed = Next(random, 0.25f, 0.7f),
                    SwayAmount = Next(random, 7f, 26f),
                    Phase = Next(random, 0f, 6.28f),
                    StartY = Next(random, 0f, 1200f)
                };
            }

            // Corner falloff, then a flat scrim so card text always clears its ground.
            // Stretch already paints an Image; a second one would fight it for the single
            // CanvasRenderer on this object, so reuse it rather than adding another.
            var vignette = EvoLifeTheme.Stretch(layer, "Vignette", Color.clear);
            var vignetteImage = vignette.gameObject.GetComponent<Image>();
            vignetteImage.sprite = EvoLifeTheme.Vignette;
            vignetteImage.color = new Color(0.012f, 0.027f, 0.031f, 0.92f);
            vignetteImage.raycastTarget = false;

            EvoLifeTheme.Stretch(layer, "Scrim", new Color(0.016f, 0.035f, 0.039f, 0.42f));
        }

        void OnEnable() => elapsed = 0f;

        void Update()
        {
            // Unscaled: the start screen pauses the simulation clock while it waits.
            elapsed += Time.unscaledDeltaTime;

            if (drifters != null)
            {
                for (var i = 0; i < drifters.Length; i++)
                {
                    var drifter = drifters[i];
                    if (drifter.Rect == null) continue;
                    drifter.Rect.anchoredPosition = new Vector2(
                        Mathf.Sin(elapsed * drifter.SpeedX + drifter.PhaseX) * drifter.Amplitude.x,
                        Mathf.Cos(elapsed * drifter.SpeedY + drifter.PhaseY) * drifter.Amplitude.y);

                    var pulse = 1f + Mathf.Sin(elapsed * drifter.PulseSpeed + drifter.PulsePhase) * drifter.PulseAmount;
                    drifter.Rect.localScale = new Vector3(pulse, pulse, 1f);
                }
            }

            if (motes == null) return;
            for (var i = 0; i < motes.Length; i++)
            {
                var mote = motes[i];
                if (mote.Rect == null) continue;
                var travelled = (mote.StartY + elapsed * mote.Rise) % 1200f;
                mote.Rect.anchoredPosition = new Vector2(
                    Mathf.Sin(elapsed * mote.SwaySpeed + mote.Phase) * mote.SwayAmount,
                    travelled - 600f);
            }
        }

        static float Next(System.Random random, float min, float max) =>
            min + (float)random.NextDouble() * (max - min);
    }
}
