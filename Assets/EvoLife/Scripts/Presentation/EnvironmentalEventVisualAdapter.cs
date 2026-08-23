using UnityEngine;
using System.Collections.Generic;
using EvoLife.Common;
using EvoLife.Environment;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Reads ecological event state and applies presentation-only cues.
    /// Never calls Environment mutation APIs or Simulation creature ports.
    /// </summary>
    public sealed class EnvironmentalEventVisualAdapter : MonoBehaviour
    {
        [SerializeField] EnvironmentalEventManager events;
        [SerializeField] BiomeGroundPresenter ground;
        [SerializeField] Transform effectsRoot;
        [SerializeField] bool enableEffects = true;

        readonly Dictionary<EnvironmentalEventKind, GameObject> effectGroups =
            new Dictionary<EnvironmentalEventKind, GameObject>();
        bool subscribed;

        public bool EnableEffects
        {
            get => enableEffects;
            set => enableEffects = value;
        }

        public float LastLushness { get; private set; } = 1f;
        public bool WildfireVisible { get; private set; }
        public int ActiveEffectCount
        {
            get
            {
                var count = 0;
                foreach (var pair in effectGroups)
                    if (pair.Value != null && pair.Value.activeSelf) count++;
                return count;
            }
        }

        public void Bind(
            EnvironmentalEventManager eventManager,
            BiomeGroundPresenter groundPresenter = null)
        {
            Unsubscribe();
            events = eventManager;
            if (groundPresenter != null)
            {
                ground = groundPresenter;
            }

            Subscribe();
            RefreshVisuals();
        }

        void OnEnable() => Subscribe();

        void OnDisable() => Unsubscribe();

        void Subscribe()
        {
            if (subscribed || events == null)
            {
                return;
            }

            events.EventStarted += OnEventChanged;
            events.EventEnded += OnEventChanged;
            subscribed = true;
        }

        void Unsubscribe()
        {
            if (!subscribed || events == null)
            {
                return;
            }

            events.EventStarted -= OnEventChanged;
            events.EventEnded -= OnEventChanged;
            subscribed = false;
        }

        void OnEventChanged(IReadOnlyEnvironmentalEvent _) => RefreshVisuals();

        public void RefreshVisuals()
        {
            var drought = events != null && events.HasActiveEvent(EnvironmentalEventKind.Drought);
            var wildfire = events != null && events.HasActiveEvent(EnvironmentalEventKind.Wildfire);
            var heat = events != null && events.HasActiveEvent(EnvironmentalEventKind.HeatWave);
            var boom = events != null && events.HasActiveEvent(EnvironmentalEventKind.FoodBoom);
            var disease = events != null && events.HasActiveEvent(EnvironmentalEventKind.DiseasePressure);

            LastLushness = 1f;
            if (drought)
            {
                LastLushness = Mathf.Min(LastLushness, 0.4f);
            }

            if (boom)
            {
                LastLushness = Mathf.Max(LastLushness, 1.12f);
            }

            if (ground != null)
            {
                ground.SetEventLushness(LastLushness);
            }
            ApplyWaterState(drought);

            WildfireVisible = enableEffects && !Application.isBatchMode && wildfire;
            EnsureEffects();
            SetEffect(EnvironmentalEventKind.Wildfire, WildfireVisible);
            SetEffect(EnvironmentalEventKind.Drought, enableEffects && drought);
            SetEffect(EnvironmentalEventKind.HeatWave, enableEffects && heat);
            SetEffect(EnvironmentalEventKind.FoodBoom, enableEffects && boom);
            SetEffect(EnvironmentalEventKind.DiseasePressure, enableEffects && disease);
        }

        void EnsureEffects()
        {
            if (!enableEffects || Application.isBatchMode)
            {
                return;
            }

            if (effectsRoot == null)
            {
                var found = transform.Find("EventEffects");
                if (found != null)
                {
                    effectsRoot = found;
                }
                else
                {
                    var go = new GameObject("EventEffects");
                    go.transform.SetParent(transform, false);
                    effectsRoot = go.transform;
                }
            }

            if (effectGroups.Count > 0) return;
            BuildWildfire();
            BuildSimpleEvent(EnvironmentalEventKind.Drought, "DroughtDust",
                new Color(0.72f, 0.57f, 0.32f, 0.55f), 30f, 3.2f, 1.4f, 0.32f, false);
            BuildSimpleEvent(EnvironmentalEventKind.HeatWave, "HeatMotes",
                new Color(1f, 0.48f, 0.14f, 0.36f), 22f, 2.2f, 0.7f, 0.23f, true);
            BuildSimpleEvent(EnvironmentalEventKind.FoodBoom, "PollenAndLeaves",
                new Color(0.54f, 1f, 0.24f, 0.7f), 34f, 3.8f, 0.7f, 0.18f, true);
            BuildSimpleEvent(EnvironmentalEventKind.DiseasePressure, "DiseaseMotes",
                new Color(0.55f, 0.84f, 0.18f, 0.62f), 26f, 2.4f, 0.45f, 0.16f, true);
        }

        void BuildWildfire()
        {
            var group = CreateGroup(EnvironmentalEventKind.Wildfire, "WildfireGlow");
            PresentationParticleFactory.Create(group.transform, "Flames",
                new Color(1f, 0.22f, 0.03f, 0.95f), 72f, 1.1f, 1.4f, 0.34f, 32f, 420, true);
            PresentationParticleFactory.Create(group.transform, "Embers",
                new Color(1f, 0.68f, 0.08f, 0.9f), 38f, 2.4f, 1.8f, 0.09f, 34f, 260, true);
            PresentationParticleFactory.Create(group.transform, "SmokePlumes",
                new Color(0.19f, 0.17f, 0.16f, 0.48f), 28f, 5.5f, 1.1f, 0.85f, 34f, 260, true);

            var random = new System.Random(8173);
            for (var i = 0; i < 10; i++)
            {
                var angle = (float)random.NextDouble() * Mathf.PI * 2f;
                var distance = Mathf.Lerp(8f, 36f, (float)random.NextDouble());
                PresentationPrimitives.CreateChild(
                    group.transform, "Scorch_" + i, PrimitiveType.Cylinder,
                    new Vector3(Mathf.Cos(angle) * distance, 0.035f, Mathf.Sin(angle) * distance),
                    new Vector3(1.8f, 0.015f, 1.8f), PresentationMaterials.Smoke);
            }

            group.SetActive(false);
        }

        void BuildSimpleEvent(
            EnvironmentalEventKind kind,
            string name,
            Color color,
            float rate,
            float lifetime,
            float speed,
            float size,
            bool rise)
        {
            var group = CreateGroup(kind, name);
            PresentationParticleFactory.Create(
                group.transform, name + "Particles", color, rate, lifetime, speed, size, 42f, 280, rise);
            group.SetActive(false);
        }

        GameObject CreateGroup(EnvironmentalEventKind kind, string name)
        {
            var group = new GameObject(name);
            group.transform.SetParent(effectsRoot, false);
            effectGroups[kind] = group;
            return group;
        }

        void SetEffect(EnvironmentalEventKind kind, bool active)
        {
            if (effectGroups.TryGetValue(kind, out var group))
                PresentationParticleFactory.SetPlaying(group, active && !Application.isBatchMode);
        }

        static void ApplyWaterState(bool drought)
        {
            var water = FindObjectsOfType<WaterPresentation>();
            for (var i = 0; i < water.Length; i++) water[i].SetDrought(drought);
        }
    }
}
