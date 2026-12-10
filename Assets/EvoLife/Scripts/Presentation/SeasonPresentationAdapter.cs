using UnityEngine;
using EvoLife.Common;
using EvoLife.Environment;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Lightweight production-season presentation. Ecology remains authoritative in
    /// <see cref="SeasonManager"/>; this adapter only makes the state readable visually.
    /// </summary>
    public sealed class SeasonPresentationAdapter : MonoBehaviour
    {
        SeasonManager seasons;
        BiomeGroundPresenter ground;
        Light sun;
        ParticleSystem seasonParticles;
        SeasonKind applied = (SeasonKind)255;

        public void Bind(SeasonManager manager, BiomeGroundPresenter groundPresenter, Light sunlight)
        {
            seasons = manager;
            ground = groundPresenter;
            sun = sunlight;
            ApplyNow();
        }

        void Update()
        {
            if (seasons != null && seasons.Season != applied) ApplyNow();
        }

        public void ApplyNow()
        {
            if (seasons == null) return;
            applied = seasons.Season;
            var lushness = 1f;
            var ambient = new Color(0.55f, 0.62f, 0.70f);
            var sunlight = new Color(1f, 0.95f, 0.84f);
            var intensity = 1.15f;
            switch (applied)
            {
                case SeasonKind.Spring:
                    lushness = 1.22f;
                    ambient = new Color(0.54f, 0.70f, 0.66f);
                    break;
                case SeasonKind.Summer:
                    lushness = 1.05f;
                    sunlight = new Color(1f, 0.88f, 0.68f);
                    intensity = 1.32f;
                    break;
                case SeasonKind.Autumn:
                    lushness = 0.58f;
                    ambient = new Color(0.68f, 0.48f, 0.40f);
                    sunlight = new Color(1f, 0.62f, 0.36f);
                    intensity = 1.12f;
                    break;
                case SeasonKind.Winter:
                    lushness = 0.32f;
                    ambient = new Color(0.62f, 0.70f, 0.82f);
                    sunlight = new Color(0.72f, 0.84f, 1f);
                    intensity = 0.72f;
                    break;
            }
            ground?.SetSeasonLushness(lushness);
            RenderSettings.ambientLight = ambient;
            if (sun != null)
            {
                sun.color = sunlight;
                sun.intensity = intensity;
            }


            ApplySeasonParticles(applied);
        }

        void ApplySeasonParticles(SeasonKind season)
        {
            if (Application.isBatchMode) return;
            if (seasonParticles == null)
            {
                seasonParticles = PresentationParticleFactory.Create(
                    transform, "SeasonParticles", Color.white, 18f, 5f, 0.35f, 0.16f, 48f, 320, false);
            }

            var main = seasonParticles.main;
            var emission = seasonParticles.emission;
            switch (season)
            {
                case SeasonKind.Spring:
                    main.startColor = new Color(0.78f, 1f, 0.48f, 0.65f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
                    emission.rateOverTime = 28f;
                    break;
                case SeasonKind.Summer:
                    main.startColor = new Color(1f, 0.86f, 0.22f, 0.62f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
                    emission.rateOverTime = 16f;
                    break;
                case SeasonKind.Autumn:
                    main.startColor = new ParticleSystem.MinMaxGradient(
                        new Color(1f, 0.32f, 0.06f, 0.8f), new Color(0.72f, 0.52f, 0.08f, 0.8f));
                    main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
                    emission.rateOverTime = 34f;
                    break;
                case SeasonKind.Winter:
                    main.startColor = new Color(0.9f, 0.96f, 1f, 0.82f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
                    emission.rateOverTime = 48f;
                    break;
            }

            if (!seasonParticles.isPlaying) seasonParticles.Play(true);
        }
    }
}
