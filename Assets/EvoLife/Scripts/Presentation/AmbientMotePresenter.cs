using EvoLife.Common;
using UnityEngine;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Airborne motes that give close cameras a sense of atmosphere: pollen and dust by day,
    /// fireflies after dark. Purely decorative - no simulation entity, no resource, and no
    /// ecological signal. Emission fades out as the camera climbs so the overview map stays
    /// clean and the effect only appears when following an animal.
    /// </summary>
    public sealed class AmbientMotePresenter : MonoBehaviour, IDayNightLightingHook
    {
        const float FullEffectHeight = 8f;
        const float NoEffectHeight = 115f;

        ParticleSystem pollen;
        ParticleSystem fireflies;
        ParticleSystem overviewDust;
        Transform emitter;
        float daylight = 1f;

        public bool IsReady => pollen != null && fireflies != null && overviewDust != null;

        void Awake()
        {
            if (Application.isBatchMode) { enabled = false; return; }
            var host = new GameObject("AmbientMotes");
            host.transform.SetParent(transform, false);
            SimulationLayers.Apply(host, SimulationLayers.Decor);
            emitter = host.transform;

            pollen = PresentationParticleFactory.Create(
                emitter, "Pollen", new Color(0.98f, 0.95f, 0.72f, 0.42f),
                rate: 18f, lifetime: 9f, speed: 0.32f, size: 0.065f, radius: 13f,
                maxParticles: 220, rise: true);
            fireflies = PresentationParticleFactory.Create(
                emitter, "Fireflies", new Color(0.72f, 1f, 0.42f, 0.85f),
                rate: 14f, lifetime: 7f, speed: 0.24f, size: 0.14f, radius: 12f,
                maxParticles: 140, rise: true);
            overviewDust = PresentationParticleFactory.Create(
                emitter, "OverviewDust", new Color(0.92f, 0.88f, 0.72f, 0.22f),
                rate: 0f, lifetime: 12f, speed: 0.18f, size: 1.6f, radius: 38f,
                maxParticles: 90, rise: true);

            LiftEmissionShape(pollen, 26f, 5.5f);
            LiftEmissionShape(fireflies, 24f, 2.2f);
            LiftEmissionShape(overviewDust, 64f, 18f);
            pollen.Play(true);
            fireflies.Play(true);
            overviewDust.Play(true);
        }

        public void OnDayNightUpdated(IReadOnlyDayNightState state)
        {
            if (state == null) return;
            daylight = Mathf.Clamp01(Mathf.Sin(state.NormalizedTimeOfDay * Mathf.PI * 2f));
        }

        void LateUpdate()
        {
            if (!IsReady) return;
            var camera = Camera.main;
            if (camera == null) return;

            // Ride just ahead of the camera so motes are always where the viewer is looking,
            // but simulate in world space so they drift past rather than travelling with it.
            var forward = camera.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            emitter.position = camera.transform.position + forward.normalized * 11f;

            var proximity = 1f - Mathf.Clamp01(
                Mathf.InverseLerp(FullEffectHeight, NoEffectHeight, camera.transform.position.y));
            var overview = Mathf.Clamp01(
                Mathf.InverseLerp(55f, 105f, camera.transform.position.y));
            SetRate(pollen, 28f * proximity * daylight);
            SetRate(fireflies, 24f * proximity * (1f - daylight));
            SetRate(overviewDust, 14f * overview * daylight);
        }

        static void SetRate(ParticleSystem particles, float rate)
        {
            if (particles == null)
            {
                return;
            }

            var emission = particles.emission;
            emission.rateOverTime = Mathf.Max(0f, rate);
        }

        static void LiftEmissionShape(ParticleSystem particles, float width, float height)
        {
            // The factory emits from a ground-plane circle; raising it into a box fills the
            // air column the follow camera actually frames.
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(width, height, width);
            shape.rotation = Vector3.zero;
            shape.position = new Vector3(0f, height * 0.5f, 0f);
        }
    }
}
