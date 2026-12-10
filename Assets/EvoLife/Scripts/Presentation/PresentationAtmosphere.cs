using EvoLife.Common;
using UnityEngine;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Presentation-only sky and distance atmosphere. Biology remains driven by the
    /// environment systems; this component only mirrors the authoritative day cycle.
    /// </summary>
    public sealed class PresentationAtmosphere : MonoBehaviour, IDayNightLightingHook
    {
        [SerializeField] Light sun;

        Material runtimeSkybox;
        Material previousSkybox;
        bool previousFog;
        Color previousFogColor;
        FogMode previousFogMode;
        float previousFogStart;
        float previousFogEnd;
        bool capturedSettings;
        bool attemptedSkybox;
        float eventStress;

        public Material SkyboxMaterial => runtimeSkybox;
        public bool IsConfigured => runtimeSkybox != null;

        public void BindSun(Light light)
        {
            sun = light;
            EnsureSkybox();
            if (sun != null) RenderSettings.sun = sun;
        }

        public void SetEventStress(float stress)
        {
            eventStress = stress < 0f ? 0f : stress > 1f ? 1f : stress;
        }

        public void OnDayNightUpdated(IReadOnlyDayNightState state)
        {
            if (state == null) return;
            EnsureSkybox();

            var time = state.NormalizedTimeOfDay;
            var elevation = Mathf.Sin(time * Mathf.PI * 2f);
            var daylight = Mathf.Clamp01(elevation);
            // Shared with DayNightLightingPresenter so the disc and the key light agree.
            var sunDirection = DayNightLightingPresenter.SunSkyDirection(time);
            var moonDirection = DayNightLightingPresenter.MoonSkyDirection(time);
            var moonPresence = DayNightLightingPresenter.MoonPresence(time)
                * Mathf.Clamp01(moonDirection.y * 6f + 0.15f);
            // Warmth belongs to the horizon crossings, which are dawn (t = 0) and dusk
            // (t = 0.5) - the moments the disc is actually on the skyline. Measured as a
            // wrapped distance so the pre-dawn side of midnight warms up too.
            var horizonWarmth = Mathf.Clamp01(1f - HorizonProximity(time) * 7f);

            var nightSky = new Color(0.030f, 0.062f, 0.155f);
            var daySky = new Color(0.30f, 0.60f, 0.95f);
            var dawnSky = new Color(0.72f, 0.42f, 0.38f);
            var skyTint = Color.Lerp(nightSky, daySky, daylight);
            skyTint = Color.Lerp(skyTint, dawnSky, horizonWarmth * 0.42f);
            if (eventStress > 0f)
            {
                skyTint = Color.Lerp(skyTint, new Color(0.62f, 0.28f, 0.18f), eventStress * 0.42f);
            }

            var nightHaze = new Color(0.065f, 0.088f, 0.155f);
            var dayHaze = new Color(0.74f, 0.845f, 0.90f);
            var warmHaze = new Color(0.88f, 0.62f, 0.44f);
            var haze = Color.Lerp(nightHaze, dayHaze, daylight);
            haze = Color.Lerp(haze, warmHaze, horizonWarmth * 0.52f);
            if (eventStress > 0f)
            {
                haze = Color.Lerp(haze, new Color(0.52f, 0.36f, 0.24f), eventStress * 0.35f);
            }

            if (runtimeSkybox != null)
            {
                runtimeSkybox.SetColor("_TopColor", skyTint);
                runtimeSkybox.SetColor("_HorizonColor", haze);
                runtimeSkybox.SetColor(
                    "_GroundColor",
                    Color.Lerp(haze, new Color(0.12f, 0.16f, 0.18f), Mathf.Lerp(0.34f, 0.10f, daylight)));
                runtimeSkybox.SetColor("_SunColor", Color.Lerp(new Color(1f, 0.88f, 0.58f), new Color(1f, 0.58f, 0.32f), horizonWarmth));
                runtimeSkybox.SetColor("_CloudColor", Color.Lerp(new Color(0.24f, 0.27f, 0.38f), new Color(0.97f, 0.97f, 0.98f), daylight));
                runtimeSkybox.SetColor("_CloudShadowColor", Color.Lerp(new Color(0.17f, 0.20f, 0.30f), new Color(0.62f, 0.68f, 0.78f), daylight));
                runtimeSkybox.SetFloat("_CloudStrength", Mathf.Lerp(0.16f, 0.62f, daylight));
                runtimeSkybox.SetFloat("_HorizonGlow", Mathf.Lerp(0.10f, 0.34f, daylight) + horizonWarmth * 0.45f);
                runtimeSkybox.SetFloat("_StarStrength", 1f - daylight);
                runtimeSkybox.SetFloat("_Exposure", Mathf.Lerp(0.55f, 1.08f, daylight));
                // Taken from the cycle rather than the light transform: the disc then matches
                // the key light's bearing regardless of which hook the frame updated first.
                runtimeSkybox.SetVector("_SunDirection", sunDirection);
                // One disc at a time. 1 - moonPresence left both cores up on the night-to-day
                // cut: leftover sun coming back while the moon was still setting.
                var sunDisc = Mathf.SmoothStep(-0.04f, 0.03f, sunDirection.y);
                var moonDisc = moonPresence * Mathf.SmoothStep(-0.04f, 0.03f, moonDirection.y);
                moonDisc *= 1f - sunDisc;
                runtimeSkybox.SetFloat("_SunStrength", sunDisc);
                runtimeSkybox.SetVector("_MoonDirection", moonDirection);
                runtimeSkybox.SetColor("_MoonColor", new Color(0.82f, 0.87f, 1f));
                runtimeSkybox.SetFloat("_MoonStrength", moonDisc);
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = haze;
            // Haze must not start before the playable radius or it would wash out the animals
            // the demo is meant to be read from. It ends far past the ridge instead, so the
            // foothills and peaks keep enough colour to read as terrain rather than grey fog.
            RenderSettings.fogStartDistance = Mathf.Lerp(80f, 96f, daylight) - eventStress * 12f;
            RenderSettings.fogEndDistance = Mathf.Lerp(290f, 370f, daylight) - eventStress * 28f;
        }

        /// <summary>Distance in cycle fraction to the nearest horizon crossing, wrapped.</summary>
        static float HorizonProximity(float normalizedTimeOfDay)
        {
            var dawn = Mathf.Min(normalizedTimeOfDay, 1f - normalizedTimeOfDay);
            var dusk = Mathf.Abs(normalizedTimeOfDay - 0.5f);
            return Mathf.Min(dawn, dusk);
        }

        void EnsureSkybox()
        {
            if (runtimeSkybox != null || attemptedSkybox) return;
            attemptedSkybox = true;
            CapturePreviousSettings();
            var template = Resources.Load<Material>("Presentation/EvoLifeSkybox");
            var shader = template != null ? template.shader : Shader.Find("EvoLife/ProceduralSky");
            if (shader == null)
            {
                Debug.LogWarning("EvoLife procedural sky shader is unavailable; retaining the camera background.");
                return;
            }

            runtimeSkybox = template != null ? new Material(template) : new Material(shader);
            runtimeSkybox.name = "EvoLife Procedural Atmosphere (Runtime)";
            runtimeSkybox.hideFlags = HideFlags.HideAndDontSave;
            RenderSettings.skybox = runtimeSkybox;
        }

        void CapturePreviousSettings()
        {
            if (capturedSettings) return;
            capturedSettings = true;
            previousSkybox = RenderSettings.skybox;
            previousFog = RenderSettings.fog;
            previousFogColor = RenderSettings.fogColor;
            previousFogMode = RenderSettings.fogMode;
            previousFogStart = RenderSettings.fogStartDistance;
            previousFogEnd = RenderSettings.fogEndDistance;
        }

        void OnDestroy()
        {
            if (capturedSettings)
            {
                if (RenderSettings.skybox == runtimeSkybox) RenderSettings.skybox = previousSkybox;
                RenderSettings.fog = previousFog;
                RenderSettings.fogColor = previousFogColor;
                RenderSettings.fogMode = previousFogMode;
                RenderSettings.fogStartDistance = previousFogStart;
                RenderSettings.fogEndDistance = previousFogEnd;
            }

            if (runtimeSkybox == null) return;
            if (Application.isPlaying) Destroy(runtimeSkybox);
            else DestroyImmediate(runtimeSkybox);
        }
    }
}
