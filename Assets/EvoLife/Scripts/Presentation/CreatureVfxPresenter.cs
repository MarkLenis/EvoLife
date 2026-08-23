using UnityEngine;
using EvoLife.Common;
using EvoLife.Creatures;

namespace EvoLife.Presentation
{
    /// <summary>Retained, low-cost feedback effects for demo creatures.</summary>
    public sealed class CreatureVfxPresenter : MonoBehaviour, ICreatureRetirementCue, IDemoNavigationCue
    {
        CreatureVitals vitals;
        IReadOnlyAnimalIntent intent;
        ILocomotionTelemetry locomotion;
        ParticleSystem action;
        ParticleSystem dust;
        ParticleSystem burst;
        AnimalIntentKind lastIntent = (AnimalIntentKind)255;
        float nextHitBurstAt;
        float nextNavigationCueAt;

        void Awake()
        {
            if (Application.isBatchMode) { enabled = false; return; }
            vitals = GetComponent<CreatureVitals>();
            intent = GetComponent<IReadOnlyAnimalIntent>();
            locomotion = GetComponent<ILocomotionTelemetry>();
            var root = new GameObject("CreatureEffects").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(0f, 0.2f, 0f);
            action = PresentationParticleFactory.Create(root, "ActionMotes",
                new Color(0.55f, 0.95f, 0.28f, 0.75f), 0f, 0.8f, 0.4f, 0.08f, 0.45f, 32, true);
            dust = PresentationParticleFactory.Create(root, "FootDust",
                new Color(0.55f, 0.44f, 0.28f, 0.48f), 0f, 0.7f, 0.5f, 0.10f, 0.32f, 24, false);
            burst = PresentationParticleFactory.Create(root, "FeedbackBurst",
                new Color(1f, 0.7f, 0.12f, 0.9f), 0f, 0.65f, 1.4f, 0.11f, 0.35f, 40, true);
            SetRate(action, 0f);
            SetRate(dust, 0f);
            SetRate(burst, 0f);
            if (vitals != null)
            {
                vitals.HealthChanged += OnHealthChanged;
                vitals.Died += OnDied;
            }
        }

        void Start()
        {
            SetBurstColor(new Color(0.55f, 0.9f, 1f, 0.9f));
            PresentationParticleFactory.Burst(burst, 12);
        }

        void OnDestroy()
        {
            if (vitals == null) return;
            vitals.HealthChanged -= OnHealthChanged;
            vitals.Died -= OnDied;
        }

        void Update()
        {
            if (intent != null)
            {
                var current = intent.Intent;
                var feeding = current == AnimalIntentKind.Forage || current == AnimalIntentKind.Feed;
                var drinking = current == AnimalIntentKind.Drink;
                SetRate(action, feeding || drinking ? 7f : 0f);
                if (feeding || drinking)
                {
                    var main = action.main;
                    main.startColor = drinking
                        ? new Color(0.24f, 0.72f, 1f, 0.78f)
                        : new Color(0.55f, 0.95f, 0.28f, 0.78f);
                }

                if (current != lastIntent && current == AnimalIntentKind.Attack)
                {
                    SetBurstColor(new Color(1f, 0.26f, 0.08f, 0.95f));
                    PresentationParticleFactory.Burst(burst, 10);
                }
                lastIntent = current;
            }

            SetRate(dust, locomotion != null && locomotion.ActualSpeed > 2.5f ? 9f : 0f);
        }

        void OnHealthChanged(HealthChangedEventArgs args)
        {
            if (args.Delta >= -0.01f || Time.unscaledTime < nextHitBurstAt) return;
            nextHitBurstAt = Time.unscaledTime + 0.25f;
            SetBurstColor(new Color(1f, 0.12f, 0.08f, 0.95f));
            PresentationParticleFactory.Burst(burst, 8);
        }

        void OnDied(CreatureDiedEventArgs _)
        {
            SetRate(action, 0f);
            SetRate(dust, 0f);
        }

        void SetBurstColor(Color color)
        {
            if (burst == null) return;
            var main = burst.main;
            main.startColor = color;
        }

        static void SetRate(ParticleSystem system, float rate)
        {
            if (system == null) return;
            var emission = system.emission;
            emission.rateOverTime = rate;
            if (rate > 0f && !system.isPlaying) system.Play(true);
            else if (rate <= 0f && system.isPlaying) system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        public void PlayRetirementCue()
        {
            if (Application.isBatchMode) return;
            var cueRoot = new GameObject("PopulationDeparture");
            cueRoot.transform.position = transform.position + Vector3.up * 0.35f;
            var cue = PresentationParticleFactory.Create(
                cueRoot.transform, "DepartureBurst", new Color(0.36f, 0.76f, 1f, 0.9f),
                0f, 1f, 1.5f, 0.13f, 0.45f, 30, true);
            SetRate(cue, 0f);
            PresentationParticleFactory.Burst(cue, 16);
            Destroy(cueRoot, 2f);
        }

        public void PlayObstacleAvoidanceCue(bool sharpTurn)
        {
            if (Application.isBatchMode || burst == null || Time.unscaledTime < nextNavigationCueAt) return;
            nextNavigationCueAt = Time.unscaledTime + 0.45f;
            SetBurstColor(sharpTurn
                ? new Color(1f, 0.72f, 0.22f, 0.82f)
                : new Color(0.72f, 0.58f, 0.32f, 0.68f));
            PresentationParticleFactory.Burst(burst, sharpTurn ? 5 : 3);
        }
    }
}
