using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using EvoLife.Common;
using EvoLife.Creatures;
using EvoLife.Environment;
using EvoLife.Genetics;
using EvoLife.Simulation;

namespace EvoLife.Tests
{
    public sealed class EcosystemWorldLayoutTests
    {
        [Test]
        public void PlayableRadius_IsCanonicalBasinSize()
        {
            Assert.AreEqual(72f, EcosystemWorldLayout.PlayableRadius, 0.001f);
            Assert.Greater(EcosystemWorldLayout.VisualRadius, EcosystemWorldLayout.PlayableRadius);
        }

        [Test]
        public void BiomeShares_StayWithinPresentationBands()
        {
            EcosystemWorldLayout.MeasureBiomeShares(8000, out var grassland, out var forest, out var wetland, out var rocky);
            Assert.GreaterOrEqual(grassland, 0.48f);
            Assert.LessOrEqual(grassland, 0.58f);
            Assert.GreaterOrEqual(forest, 0.18f);
            Assert.LessOrEqual(forest, 0.25f);
            Assert.GreaterOrEqual(wetland, 0.11f);
            Assert.LessOrEqual(wetland, 0.18f);
            Assert.GreaterOrEqual(rocky, 0.10f);
            Assert.LessOrEqual(rocky, 0.18f);
        }

        [Test]
        public void SeededLayout_IsDeterministicAndVariesBySeed()
        {
            var a = EcosystemWorldLayout.CreateSeededLayout(4, 4, 4, false);
            var b = EcosystemWorldLayout.CreateSeededLayout(4, 4, 4, false);
            var c = EcosystemWorldLayout.CreateSeededLayout(99, 99, 99, false);

            Assert.AreEqual(a.WaterSites.Count, b.WaterSites.Count);
            Assert.AreEqual(a.FoodPatches.Count, b.FoodPatches.Count);
            Assert.AreEqual(a.HerbivoreClusters.Count, b.HerbivoreClusters.Count);
            Assert.AreEqual(a.PredatorClusters.Count, b.PredatorClusters.Count);
            Assert.AreEqual(a.WaterSites[0].Position, b.WaterSites[0].Position);
            Assert.AreEqual(a.FoodPatches[0].Center, b.FoodPatches[0].Center);
            Assert.AreEqual(a.HerbivoreClusters[0].Center, b.HerbivoreClusters[0].Center);
            Assert.AreEqual(a.PredatorClusters[0].Center, b.PredatorClusters[0].Center);

            var differed = false;
            for (var i = 0; i < a.WaterSites.Count; i++)
            {
                if (a.WaterSites[i].Position != c.WaterSites[i].Position)
                {
                    differed = true;
                    break;
                }
            }

            for (var i = 0; !differed && i < a.FoodPatches.Count; i++)
            {
                if (a.FoodPatches[i].Center != c.FoodPatches[i].Center)
                {
                    differed = true;
                }
            }

            for (var i = 0; !differed && i < a.HerbivoreClusters.Count; i++)
            {
                if (a.HerbivoreClusters[i].Center != c.HerbivoreClusters[i].Center)
                {
                    differed = true;
                }
            }

            Assert.IsTrue(differed, "Different seeds should move at least one layout center.");

            var inner = EcosystemWorldLayout.EcologicalInnerRadius;
            for (var i = 0; i < a.WaterSites.Count; i++)
            {
                var planar = new Vector3(a.WaterSites[i].Position.x, 0f, a.WaterSites[i].Position.z);
                Assert.LessOrEqual(planar.magnitude, inner + 0.01f);
            }

            for (var i = 0; i < a.PredatorClusters.Count; i++)
            {
                var distance = EcosystemWorldLayout.NearestHerbivoreDistance(
                    a.PredatorClusters[i].Center,
                    a.HerbivoreClusters);
                Assert.GreaterOrEqual(distance, EcosystemWorldLayout.MinPredatorHerbivoreStandoff - 0.01f);
            }

            Assert.AreEqual(64, EcosystemWorldLayout.SumClusterCount(a.HerbivoreClusters));
            Assert.AreEqual(8, EcosystemWorldLayout.SumClusterCount(a.PredatorClusters));
        }

        [Test]
        public void FoodPatchesAndWater_AreAuthoredAndInRange()
        {
            Assert.GreaterOrEqual(EcosystemWorldLayout.FoodPatches.Count, 15);
            Assert.LessOrEqual(EcosystemWorldLayout.FoodPatches.Count, 22);
            var plants = EcosystemWorldLayout.SumPatchPlants();
            Assert.GreaterOrEqual(plants, 320);
            Assert.LessOrEqual(plants, 360);
            Assert.GreaterOrEqual(EcosystemWorldLayout.WaterSites.Count, 6);
            Assert.LessOrEqual(EcosystemWorldLayout.WaterSites.Count, 8);

            var wetlandWaters = 0;
            var map = new BiomeMap();
            map.ReplaceZones(EcosystemWorldLayout.CreateLobes());
            var inner = EcosystemWorldLayout.EcologicalInnerRadius;
            for (var i = 0; i < EcosystemWorldLayout.WaterSites.Count; i++)
            {
                var pos = EcosystemWorldLayout.WaterSites[i].Position;
                var planar = new Vector3(pos.x, 0f, pos.z);
                Assert.LessOrEqual(planar.magnitude, inner + 0.01f);
                if (map.ResolveKind(pos) == BiomeKind.Wetland)
                {
                    wetlandWaters++;
                }
            }

            Assert.Less(wetlandWaters, EcosystemWorldLayout.WaterSites.Count);
            Assert.Greater(wetlandWaters, 0);
        }

        [Test]
        public void FounderClusters_SumAndKeepPredatorStandoff()
        {
            var herbivores = EcosystemWorldLayout.CreateHerbivoreClusters(false);
            var predators = EcosystemWorldLayout.CreatePredatorClusters(false);
            Assert.AreEqual(64, EcosystemWorldLayout.SumClusterCount(herbivores));
            Assert.AreEqual(8, EcosystemWorldLayout.SumClusterCount(predators));
            Assert.AreEqual(80, EcosystemWorldLayout.SumClusterCount(EcosystemWorldLayout.CreateHerbivoreClusters(true)));
            Assert.AreEqual(12, EcosystemWorldLayout.SumClusterCount(EcosystemWorldLayout.CreatePredatorClusters(true)));
            var fullHerds = EcosystemWorldLayout.CreateHerbivoreClusters(true);
            for (var i = 0; i < fullHerds.Count; i++)
            {
                Assert.LessOrEqual(fullHerds[i].Count, 18, "Production founders must be distributed across herds.");
            }

            for (var i = 0; i < predators.Count; i++)
            {
                var distance = EcosystemWorldLayout.NearestHerbivoreDistance(predators[i].Center, herbivores);
                Assert.GreaterOrEqual(distance, 20f);
                Assert.LessOrEqual(distance, 32f);
            }
        }
    }

    public sealed class WorldBoundsStateTests
    {
        [TearDown]
        public void ResetBounds()
        {
            WorldBoundsState.Reset();
        }

        [Test]
        public void ClampPlanar_KeepsCreaturesInsideRadius()
        {
            WorldBoundsState.Configure(Vector3.zero, 28f);
            var outside = WorldBoundsState.ClampPlanar(new Vector3(100f, 1.5f, 0f));
            Assert.AreEqual(28f, new Vector3(outside.x, 0f, outside.z).magnitude, 0.02f);
            Assert.AreEqual(1.5f, outside.y, 0.0001f);
            Assert.IsTrue(WorldBoundsState.ContainsPlanar(new Vector3(10f, 0f, 10f)));
        }
    }

    public sealed class ResourcePlacementOverlapTests
    {
        [TearDown]
        public void ResetBounds()
        {
            WorldBoundsState.Reset();
        }

        [Test]
        public void OverlappingZones_DoNotDuplicatePlantPositions()
        {
            var objects = new List<GameObject>();
            try
            {
                var go = new GameObject("OverlapResources");
                objects.Add(go);
                var registry = go.AddComponent<ResourceRegistry>();
                var manager = go.AddComponent<ResourceManager>();
                var forest = BiomeZone.Create(BiomeKind.Forest, Vector3.zero, 6f, density: 0.08f, regen: 1.25f);
                var grass = BiomeZone.Create(BiomeKind.Grassland, Vector3.zero, 6f, density: 0.08f, regen: 1f);
                manager.Configure(
                    registry,
                    new PlantSpawnSettings { Seed = 9, WorldRadius = 6f, DefaultDensity = 0.04f, MinSeparation = 0.4f, MaxPlacementAttempts = 24 },
                    new[] { forest, grass },
                    waterCount: 0);
                manager.PlaceResources();

                var seen = new HashSet<string>();
                for (var i = 0; i < manager.Plants.Count; i++)
                {
                    var p = manager.Plants[i].Position;
                    var key = p.x.ToString("0.000") + "," + p.z.ToString("0.000");
                    Assert.IsTrue(seen.Add(key), "duplicate plant at " + key);
                }
            }
            finally
            {
                for (var i = 0; i < objects.Count; i++)
                {
                    if (objects[i] != null)
                    {
                        Object.DestroyImmediate(objects[i]);
                    }
                }

                WorldBoundsState.Reset();
            }
        }

        [Test]
        public void AuthoredLayout_PlacesDeterministicWaterAndPatchPlants()
        {
            var objects = new List<GameObject>();
            try
            {
                var a = CreateLayoutManager(objects, 4);
                var b = CreateLayoutManager(objects, 4);
                a.PlaceResources();
                b.PlaceResources();
                Assert.AreEqual(a.Waters.Count, b.Waters.Count);
                Assert.GreaterOrEqual(a.Waters.Count, 6);
                Assert.AreEqual(a.Waters[0].Position, b.Waters[0].Position);
                Assert.AreEqual(a.Plants.Count, b.Plants.Count);
                Assert.GreaterOrEqual(a.Plants.Count, 280);
                Assert.AreEqual(a.Plants[0].Position, b.Plants[0].Position);

                var other = CreateLayoutManager(objects, 99);
                other.PlaceResources();
                var layoutChanged = a.Waters[0].Position != other.Waters[0].Position
                    || a.Plants[0].Position != other.Plants[0].Position;
                Assert.IsTrue(layoutChanged, "Different master seeds should change water or plant placement.");
            }
            finally
            {
                for (var i = 0; i < objects.Count; i++)
                {
                    if (objects[i] != null)
                    {
                        Object.DestroyImmediate(objects[i]);
                    }
                }

                WorldBoundsState.Reset();
            }
        }

        static ResourceManager CreateLayoutManager(List<GameObject> objects, int masterSeed)
        {
            var go = new GameObject("LayoutResources");
            objects.Add(go);
            var registry = go.AddComponent<ResourceRegistry>();
            var manager = go.AddComponent<ResourceManager>();
            var layout = EcosystemWorldLayout.CreateSeededLayout(
                DeterministicSeeds.WaterPlacement(masterSeed),
                DeterministicSeeds.PlantPlacement(masterSeed),
                DeterministicSeeds.FounderPositions(masterSeed),
                fullLoadBenchmark: false);
            manager.Configure(
                registry,
                EcosystemWorldLayout.CreateSpawnSettings(DeterministicSeeds.PlantPlacement(masterSeed)),
                EcosystemWorldLayout.CreateLobes(),
                layout.WaterSites.Count,
                layout.WaterPositions(),
                layout.FoodPatches,
                DeterministicSeeds.WaterPlacement(masterSeed));
            return manager;
        }
    }

    public sealed class FounderClusterSpawnTests
    {
        [Test]
        public void ClusterSpawn_UsesIndependentRoleStreamsAndExpectedCounts()
        {
            var objects = new List<GameObject>();
            var vitals = ScriptableObject.CreateInstance<SpeciesVitalsDefinition>();
            var config = ScriptableObject.CreateInstance<SimulationConfig>();
            try
            {
                config.SetInitialPopulation(64, 8);
                var root = new GameObject("ClusterRoot");
                objects.Add(root);
                var tracker = root.AddComponent<PopulationTracker>();
                var hub = root.AddComponent<CreatureLifecycleHub>();
                hub.Bind(tracker);
                var spawner = root.AddComponent<CreatureSpawner>();
                var prefab = new GameObject("ClusterPrefab");
                objects.Add(prefab);
                prefab.AddComponent<CreatureIdentity>();
                prefab.AddComponent<CreatureVitals>();
                prefab.AddComponent<CreatureGenome>();
                spawner.Configure(tracker, hub, vitals: vitals);

                var clusters = new List<FounderClusterSpec>();
                clusters.AddRange(EcosystemWorldLayout.CreateHerbivoreClusters(false));
                clusters.AddRange(EcosystemWorldLayout.CreatePredatorClusters(false));
                InitialPopulationSpawner.SpawnFounders(
                    spawner,
                    config,
                    prefab,
                    prefab,
                    Vector3.zero,
                    new System.Random(DeterministicSeeds.FounderPositions(21)),
                    clusters);

                Assert.AreEqual(64, tracker.HerbivoreCount);
                Assert.AreEqual(8, tracker.PredatorCount);

                var identities = Object.FindObjectsOfType<CreatureIdentity>();
                for (var i = 0; i < identities.Length; i++)
                {
                    if (identities[i] == null || identities[i].Id.Value <= 0)
                    {
                        continue;
                    }

                    Assert.LessOrEqual(
                        new Vector3(identities[i].transform.position.x, 0f, identities[i].transform.position.z).magnitude,
                        EcosystemWorldLayout.PlayableRadius + 12f);
                }
            }
            finally
            {
                for (var i = 0; i < objects.Count; i++)
                {
                    if (objects[i] != null)
                    {
                        Object.DestroyImmediate(objects[i]);
                    }
                }

                Object.DestroyImmediate(vitals);
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void FounderPositionSeed_DoesNotFollowGenomeSeed()
        {
            Assert.AreNotEqual(
                DeterministicSeeds.FounderGenomes(42),
                DeterministicSeeds.FounderPositions(42));
            Assert.AreNotEqual(
                DeterministicSeeds.PlantPlacement(42),
                DeterministicSeeds.WaterPlacement(42));
            Assert.AreEqual(
                DeterministicSeeds.ResourceSpawn(42),
                DeterministicSeeds.PlantPlacement(42));
        }
    }

    public sealed class SimulationLayerContractTests
    {
        [Test]
        public void CreatureMask_IsDistinctFromResourceFallback()
        {
            Assert.AreNotEqual(SimulationLayers.CreatureFallback, SimulationLayers.ResourceNodeFallback);
            Assert.AreEqual(1 << SimulationLayers.CreatureFallback, SimulationLayers.CreatureMask & (1 << SimulationLayers.CreatureFallback));
        }
    }
}
