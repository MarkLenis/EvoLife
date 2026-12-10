using UnityEngine;
using UnityEngine.Rendering;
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
        [SerializeField] PresentationAtmosphere atmosphere;
        [SerializeField] Transform effectsRoot;
        [SerializeField] bool enableEffects = true;

        readonly Dictionary<EnvironmentalEventKind, GameObject> effectGroups =
            new Dictionary<EnvironmentalEventKind, GameObject>();
        bool subscribed;
        bool lastWildfire;
        bool lastDrought;
        bool lastHeat;
        bool lastBoom;
        bool lastDisease;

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
            BiomeGroundPresenter groundPresenter = null,
            PresentationAtmosphere atmospherePresenter = null,
            Transform presentationRoot = null)
        {
            Unsubscribe();
            events = eventManager;
            if (groundPresenter != null)
            {
                ground = groundPresenter;
            }

            if (atmospherePresenter != null)
            {
                atmosphere = atmospherePresenter;
            }

            Subscribe();
            RefreshVisuals();
        }

        void OnEnable() => Subscribe();

        void OnDisable() => Unsubscribe();

        void Update()
        {
            if (!enableEffects || events == null)
            {
                return;
            }

            var wildfire = events.HasActiveEvent(EnvironmentalEventKind.Wildfire);
            var drought = events.HasActiveEvent(EnvironmentalEventKind.Drought);
            var heat = events.HasActiveEvent(EnvironmentalEventKind.HeatWave);
            var boom = events.HasActiveEvent(EnvironmentalEventKind.FoodBoom);
            var disease = events.HasActiveEvent(EnvironmentalEventKind.DiseasePressure);
            if (wildfire == lastWildfire
                && drought == lastDrought
                && heat == lastHeat
                && boom == lastBoom
                && disease == lastDisease
                && !HasDestroyedGroups())
            {
                return;
            }

            RefreshVisuals();
        }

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

        bool HasDestroyedGroups()
        {
            foreach (var pair in effectGroups)
            {
                if (pair.Value == null)
                {
                    return true;
                }
            }

            return false;
        }

        public void RefreshVisuals()
        {
            var drought = events != null && events.HasActiveEvent(EnvironmentalEventKind.Drought);
            var wildfire = events != null && events.HasActiveEvent(EnvironmentalEventKind.Wildfire);
            var heat = events != null && events.HasActiveEvent(EnvironmentalEventKind.HeatWave);
            var boom = events != null && events.HasActiveEvent(EnvironmentalEventKind.FoodBoom);
            var disease = events != null && events.HasActiveEvent(EnvironmentalEventKind.DiseasePressure);
            lastWildfire = wildfire;
            lastDrought = drought;
            lastHeat = heat;
            lastBoom = boom;
            lastDisease = disease;

            LastLushness = 1f;
            if (drought)
            {
                LastLushness = Mathf.Min(LastLushness, 0.32f);
            }

            if (boom)
            {
                LastLushness = Mathf.Max(LastLushness, 1.18f);
            }

            if (ground != null)
            {
                ground.SetEventLushness(LastLushness);
                ground.SetScorch(wildfire ? 0.55f : 0f, null);
            }

            ApplyWaterState(drought);
            atmosphere?.SetEventStress(drought ? 0.35f : wildfire ? 0.72f : heat ? 0.25f : 0f);

            WildfireVisible = enableEffects && wildfire;
            if (!enableEffects)
            {
                return;
            }

            EnsureEffects();
            SetEffect(EnvironmentalEventKind.Wildfire, WildfireVisible);
            SetEffect(EnvironmentalEventKind.Drought, drought);
            SetEffect(EnvironmentalEventKind.HeatWave, heat);
            SetEffect(EnvironmentalEventKind.FoodBoom, boom);
            SetEffect(EnvironmentalEventKind.DiseasePressure, disease);
            if (WildfireVisible)
            {
                PlaceWildfireBeacons();
            }
        }

        void EnsureEffects()
        {
            if (HasDestroyedGroups())
            {
                effectGroups.Clear();
                if (effectsRoot != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(effectsRoot.gameObject);
                    }
                    else
                    {
                        DestroyImmediate(effectsRoot.gameObject);
                    }

                    effectsRoot = null;
                }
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
                    SimulationLayers.Apply(go, SimulationLayers.Decor);
                    effectsRoot = go.transform;
                }
            }

            if (effectGroups.Count > 0)
            {
                return;
            }

            BuildWildfire();
            BuildSimpleEvent(EnvironmentalEventKind.Drought, "DroughtDust",
                new Color(0.72f, 0.57f, 0.32f, 0.62f), 42f, 3.6f, 1.5f, 0.36f, false);
            BuildSimpleEvent(EnvironmentalEventKind.HeatWave, "HeatMotes",
                new Color(1f, 0.48f, 0.14f, 0.42f), 32f, 2.4f, 0.85f, 0.26f, true);
            BuildSimpleEvent(EnvironmentalEventKind.FoodBoom, "PollenAndLeaves",
                new Color(0.54f, 1f, 0.24f, 0.78f), 48f, 4.2f, 0.85f, 0.22f, true);
            BuildSimpleEvent(EnvironmentalEventKind.DiseasePressure, "DiseaseMotes",
                new Color(0.55f, 0.84f, 0.18f, 0.72f), 36f, 2.8f, 0.55f, 0.2f, true);
        }

        void BuildWildfire()
        {
            var group = CreateGroup(EnvironmentalEventKind.Wildfire, "WildfireEffects");
            group.SetActive(false);
        }

        void PlaceWildfireBeacons()
        {
            if (!effectGroups.TryGetValue(EnvironmentalEventKind.Wildfire, out var group) || group == null)
            {
                return;
            }

            var host = group.transform.Find("Beacons");
            if (host != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(host.gameObject);
                }
                else
                {
                    DestroyImmediate(host.gameObject);
                }
            }

            var root = new GameObject("Beacons");
            root.transform.SetParent(group.transform, false);
            var lobes = ResolveFireLobes();
            for (var i = 0; i < lobes.Count; i++)
            {
                BuildWildfireMeshBeacon(root.transform, lobes[i], i);
            }
        }

        static List<BiomeZone> ResolveFireLobes()
        {
            var lobes = new List<BiomeZone>(12)
            {
                BiomeZone.Create(BiomeKind.Grassland, Vector3.zero, 22f)
            };
            var zones = EcosystemWorldLayout.CreateLobes();
            for (var i = 0; i < zones.Count; i++)
            {
                var zone = zones[i];
                if (zone == null)
                {
                    continue;
                }

                lobes.Add(zone);
            }

            if (lobes.Count == 0)
            {
                lobes.Add(BiomeZone.Create(BiomeKind.Forest, DemoBiomeLayout.ForestCenter, 18f));
            }

            return lobes;
        }

        static void BuildWildfireMeshBeacon(Transform parent, BiomeZone lobe, int index)
        {
            var center = lobe != null ? lobe.Center : DemoBiomeLayout.ForestCenter;
            var radius = lobe != null ? Mathf.Max(12f, lobe.Radius) : 18f;
            var beaconRoot = new GameObject("MeshBeacon_" + index);
            beaconRoot.transform.SetParent(parent, false);
            beaconRoot.transform.position = new Vector3(center.x, 0f, center.z);
            SimulationLayers.Apply(beaconRoot, SimulationLayers.Decor);

            var beds = new List<Transform>(16);
            var flames = new List<Transform>(24);
            var smokes = new List<Transform>(24);
            var embers = new List<Transform>(24);
            var clusterCount = Mathf.Clamp(Mathf.RoundToInt(radius * 0.32f), 5, 8);
            for (var c = 0; c < clusterCount; c++)
            {
                var cluster = new GameObject("Cluster_" + c);
                cluster.transform.SetParent(beaconRoot.transform, false);
                cluster.transform.localPosition = ClusterOffset(index, c, clusterCount, radius * 0.68f);
                BuildFireCluster(cluster.transform, index, c, beds, flames, smokes, embers);
            }

            for (var p = 0; p < 3; p++)
            {
                var plume = CreateVfxQuad(
                    beaconRoot.transform, "Plume_" + p,
                    ClusterOffset(index, p + 3, 6, radius * 0.35f) + new Vector3(0f, 9.5f + p * 2.4f, 0f),
                    new Vector3(10.5f + p * 1.8f, 10.5f + p * 1.8f, 1f),
                    Quaternion.identity,
                    PresentationMaterials.SmokeSheet);
                smokes.Add(plume.transform);
            }

            var lightObject = new GameObject("FireLight");
            lightObject.transform.SetParent(beaconRoot.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, 4.2f, 0f);
            var fireLight = lightObject.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1f, 0.46f, 0.12f);
            fireLight.intensity = 7.4f;
            fireLight.range = Mathf.Clamp(radius * 1.05f, 16f, 28f);
            fireLight.shadows = LightShadows.None;

            var beacon = beaconRoot.AddComponent<WildfireMeshBeacon>();
            beacon.Configure(beds, flames, smokes, embers, fireLight);
        }

        static Vector3 ClusterOffset(int lobe, int cluster, int clusterCount, float radius)
        {
            var golden = 2.399963f;
            var ring = radius * Mathf.Sqrt((cluster + 0.35f) / clusterCount);
            var angle = cluster * golden + lobe * 0.63f;
            return new Vector3(Mathf.Cos(angle) * ring, 0f, Mathf.Sin(angle) * ring);
        }

        static void BuildFireCluster(
            Transform cluster,
            int lobe,
            int clusterIndex,
            List<Transform> beds,
            List<Transform> flames,
            List<Transform> smokes,
            List<Transform> embers)
        {
            var yaw = (lobe * 37 + clusterIndex * 51) % 360;
            var bedWidth = 3.6f + (clusterIndex % 3) * 0.55f;
            var bed = CreateVfxQuad(
                cluster, "FireBed",
                new Vector3(0f, 0.12f, 0f),
                new Vector3(bedWidth, bedWidth, 1f),
                Quaternion.Euler(90f, yaw, 0f),
                PresentationMaterials.FireBloom);
            beds.Add(bed.transform);

            var height = 5.2f + (clusterIndex % 4) * 0.45f;
            var tongue = CreateVfxQuad(
                cluster, "Flame_0",
                new Vector3(0f, height * 0.5f, 0f),
                new Vector3(1.45f, height, 1f),
                Quaternion.identity,
                PresentationMaterials.FireSheet);
            flames.Add(tongue.transform);

            var side = CreateVfxQuad(
                cluster, "Flame_1",
                new Vector3(0.55f, height * 0.38f, -0.2f),
                new Vector3(1.05f, height * 0.72f, 1f),
                Quaternion.identity,
                PresentationMaterials.FireSheet);
            flames.Add(side.transform);

            for (var i = 0; i < 3; i++)
            {
                var smoke = CreateVfxQuad(
                    cluster, "Smoke_" + i,
                    new Vector3((i - 1f) * 0.65f, 6.2f + i * 2.1f, 0.15f),
                    new Vector3(6.8f + i * 1.4f, 6.8f + i * 1.4f, 1f),
                    Quaternion.identity,
                    PresentationMaterials.SmokeSheet);
                smokes.Add(smoke.transform);
            }

            for (var i = 0; i < 3; i++)
            {
                var angle = yaw + i * 120f;
                var ember = CreateVfxQuad(
                    cluster, "Ember_" + i,
                    new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad) * 0.55f, 1.1f + i * 0.35f, Mathf.Sin(angle * Mathf.Deg2Rad) * 0.55f),
                    new Vector3(0.55f, 0.9f, 1f),
                    Quaternion.identity,
                    PresentationMaterials.FireSheet);
                embers.Add(ember.transform);
            }
        }

        static GameObject CreateVfxQuad(
            Transform parent,
            string name,
            Vector3 localPosition,
            Vector3 localScale,
            Quaternion localRotation,
            Material material)
        {
            var go = PresentationPrimitives.CreateChild(
                parent, name, PrimitiveType.Quad, localPosition, localScale, material);
            go.transform.localRotation = localRotation;
            MakeUnlitVfx(go);
            return go;
        }

        static void MakeUnlitVfx(GameObject go)
        {
            if (go == null)
            {
                return;
            }

            var renderer = go.GetComponent<Renderer>();
            if (renderer == null)
            {
                return;
            }

            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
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
            SimulationLayers.Apply(group, SimulationLayers.Decor);
            effectGroups[kind] = group;
            return group;
        }

        void SetEffect(EnvironmentalEventKind kind, bool active)
        {
            if (!effectGroups.TryGetValue(kind, out var group) || group == null)
            {
                return;
            }

            if (group.activeSelf != active)
            {
                group.SetActive(active);
            }

            PresentationParticleFactory.SetPlaying(group, active);
        }

        static void ApplyWaterState(bool drought)
        {
            var water = FindObjectsOfType<WaterPresentation>();
            for (var i = 0; i < water.Length; i++) water[i].SetDrought(drought);
        }
    }
}
