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
                    lushness = 1.15f;
                    ambient = new Color(0.56f, 0.66f, 0.70f);
                    break;
                case SeasonKind.Summer:
                    lushness = 1f;
                    sunlight = new Color(1f, 0.91f, 0.75f);
                    intensity = 1.25f;
                    break;
                case SeasonKind.Autumn:
                    lushness = 0.72f;
                    ambient = new Color(0.62f, 0.54f, 0.48f);
                    sunlight = new Color(1f, 0.72f, 0.48f);
                    intensity = 1.05f;
                    break;
                case SeasonKind.Winter:
                    lushness = 0.42f;
                    ambient = new Color(0.58f, 0.64f, 0.72f);
                    sunlight = new Color(0.78f, 0.87f, 1f);
                    intensity = 0.82f;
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
                    emission.rateOverTime = 20f;
                    break;
                case SeasonKind.Summer:
                    main.startColor = new Color(1f, 0.86f, 0.22f, 0.62f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
                    emission.rateOverTime = 12f;
                    break;
                case SeasonKind.Autumn:
                    main.startColor = new ParticleSystem.MinMaxGradient(
                        new Color(1f, 0.32f, 0.06f, 0.8f), new Color(0.72f, 0.52f, 0.08f, 0.8f));
                    main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
                    emission.rateOverTime = 26f;
                    break;
                case SeasonKind.Winter:
                    main.startColor = new Color(0.9f, 0.96f, 1f, 0.82f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
                    emission.rateOverTime = 38f;
                    break;
            }

            if (!seasonParticles.isPlaying) seasonParticles.Play(true);
        }
    }
}
