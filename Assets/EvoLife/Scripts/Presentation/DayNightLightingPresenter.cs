using UnityEngine;
using EvoLife.Common;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Optional day/night lighting sink. Simulation time remains on <c>DayNightManager</c>;
    /// Unity lights never drive biology.
    /// </summary>
    public sealed class DayNightLightingPresenter : MonoBehaviour, IDayNightLightingHook
    {
        /// <summary>Name of the runtime moon light, so light lookups can skip it.</summary>
        public const string MoonLightName = "PresentationMoon";

        const float SunYaw = -35f;
        // Roughly opposite the sun's bearing, offset so the two are not a mirror image.
        const float MoonYaw = 152f;
        // How far below the horizon the sun has to be before the moon is the full key.
        const float MoonHandoverElevation = 0.2f;

        [SerializeField] Light sun;
        [SerializeField] Light moon;
        [SerializeField] bool affectAmbient = true;
        [SerializeField] float dayIntensity = 1.34f;
        // The sun is effectively out after dusk; the moon carries the night.
        [SerializeField] float nightIntensity = 0.02f;
        // Low enough that a lamp or a fire still reads as the brightest thing in frame.
        [SerializeField] float moonIntensity = 0.36f;

        public Light Sun => sun;
        public Light Moon => moon;
        public float LastIntensity { get; private set; }
        public float LastMoonIntensity { get; private set; }

        /// <summary>
        /// Sun bearing for a normalized time of day. The pitch is the phase of the elevation
        /// curve, so the disc's height is exactly sin(t * 2pi): it rises at dawn (t = 0), sits
        /// at the zenith at noon (t = 0.25), touches the horizon at dusk (t = 0.5) and is
        /// underfoot at midnight (t = 0.75). Any other offset makes the sky lie about the hour.
        /// </summary>
        public static Quaternion SunRotation(float normalizedTimeOfDay) =>
            Quaternion.Euler(normalizedTimeOfDay * 360f, SunYaw, 0f);

        /// <summary>
        /// Direction from the viewer toward the sun, for the sky disc. Derived from the same
        /// rotation the key light uses so the disc cannot drift out of phase with the shadows,
        /// and so the sky does not depend on which presentation hook ran first this frame.
        /// </summary>
        public static Vector3 SunSkyDirection(float normalizedTimeOfDay) =>
            SunRotation(normalizedTimeOfDay) * Vector3.back;

        /// <summary>
        /// Moon bearing: rises at dusk (t = 0.5), highest at midnight (t = 0.75), sets at dawn.
        /// That puts the disc overhead exactly when the night key is strongest.
        /// </summary>
        public static Quaternion MoonRotation(float normalizedTimeOfDay) =>
            Quaternion.Euler((normalizedTimeOfDay * 360f) - 180f, MoonYaw, 0f);

        /// <summary>Direction from the viewer toward the moon, for the sky disc.</summary>
        public static Vector3 MoonSkyDirection(float normalizedTimeOfDay) =>
            MoonRotation(normalizedTimeOfDay) * Vector3.back;

        /// <summary>0 while the sun is up, 1 once it is well below the horizon.</summary>
        public static float MoonPresence(float normalizedTimeOfDay)
        {
            var elevation = Mathf.Sin(normalizedTimeOfDay * Mathf.PI * 2f);
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(-elevation / MoonHandoverElevation));
        }

        public void BindSun(Light light)
        {
            sun = light;
            ConfigurePresentationShadows();
            EnsureMoon();
        }

        public void OnDayNightUpdated(IReadOnlyDayNightState state)
        {
            if (state == null)
            {
                return;
            }

            var t = state.NormalizedTimeOfDay;
            var elevation = Mathf.Sin(t * Mathf.PI * 2f);
            var factor = Mathf.Clamp01(elevation);
            var moonFactor = MoonPresence(t);
            LastIntensity = Mathf.Lerp(nightIntensity, dayIntensity, factor);
            LastMoonIntensity = moonIntensity * moonFactor;
            var sunIsKey = elevation >= -0.02f;

            if (sun != null)
            {
                ConfigurePresentationShadows();
                sun.transform.rotation = SunRotation(t);
                sun.intensity = LastIntensity;
                // Warm at the horizon, neutral at noon. The old night-blue sun colour is gone:
                // the sun is off after dusk, so that cool tint was painting dusk as teal.
                sun.color = factor < 0.42f
                    ? Color.Lerp(new Color(1f, 0.72f, 0.48f), new Color(1f, 0.95f, 0.84f), factor / 0.42f)
                    : Color.Lerp(new Color(1f, 0.95f, 0.84f), new Color(1f, 0.97f, 0.91f), (factor - 0.42f) / 0.58f);
                // Off rather than dim. Exclusive with the moon: both keys on the dawn cut
                // read as two suns (two discs, two water speculars).
                sun.enabled = sunIsKey;
            }

            EnsureMoon();
            if (moon != null)
            {
                moon.transform.rotation = MoonRotation(t);
                moon.intensity = LastMoonIntensity;
                moon.enabled = !sunIsKey && moonFactor > 0.001f;
            }

            // URP takes RenderSettings.sun as the main light, and only the main directional
            // light casts shadows. Hand it over so the moon actually throws the night shadows.
            if (moon != null && sun != null)
            {
                RenderSettings.sun = sunIsKey ? sun : moon;
            }

            if (affectAmbient)
            {
                // A gradient rather than one flat colour: sky light from above, warm bounce at
                // the horizon, and darker ground return underneath. Low-poly animals and terrain
                // pick up far more form from this than from uniform fill.
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = Color.Lerp(
                    PresentationPalette.NightAmbientSky,
                    PresentationPalette.DayAmbientSky,
                    factor);
                RenderSettings.ambientEquatorColor = Color.Lerp(
                    PresentationPalette.NightAmbient,
                    PresentationPalette.DayAmbientHorizon,
                    factor);
                RenderSettings.ambientGroundColor = Color.Lerp(
                    PresentationPalette.NightAmbientGround,
                    PresentationPalette.DayAmbientGround,
                    factor);
                // Kept in sync so anything still reading the flat value matches the gradient.
                RenderSettings.ambientLight = Color.Lerp(
                    PresentationPalette.NightAmbient,
                    PresentationPalette.DayAmbient,
                    factor);
            }
        }

        void EnsureMoon()
        {
            if (moon != null) return;
            var host = new GameObject(MoonLightName) { hideFlags = HideFlags.DontSave };
            host.transform.SetParent(transform, false);
            moon = host.AddComponent<Light>();
            moon.type = LightType.Directional;
            // Cool, not blue-screen blue: enough tint to separate moonlight from a warm lamp.
            moon.color = new Color(0.62f, 0.72f, 1f);
            moon.intensity = 0f;
            moon.enabled = false;
            moon.shadows = LightShadows.Soft;
            // Softer and shallower than daylight; night shadows should suggest form, not carve it.
            moon.shadowStrength = 0.55f;
            moon.shadowBias = 0.045f;
            moon.shadowNormalBias = 0.32f;
            moon.shadowNearPlane = 0.12f;
        }

        void ConfigurePresentationShadows()
        {
            if (sun == null) return;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.88f;
            sun.shadowBias = 0.035f;
            sun.shadowNormalBias = 0.28f;
            sun.shadowNearPlane = 0.12f;
        }
    }
}
