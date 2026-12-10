using System;
using System.Collections.Generic;
using UnityEngine;
using EvoLife.Common;

namespace EvoLife.Environment
{
    /// <summary>
    /// Canonical logical presentation/eval world. Training curriculum may keep a smaller
    /// world; this layout is owned by Environment so Presentation and Simulation can share it.
    /// Grassland is the default leftover, not a covering disc.
    /// </summary>
    public static class EcosystemWorldLayout
    {
        /// <summary>Shared founder-speed contract for presentation, training, and evaluation.</summary>
        public const float PresentationPredatorSpeedBias = 0.90f;
        public const float PlayableRadius = 72f;
        public const float VisualRadius = 95f;
        public const float EcologicalRimWidth = 12f;
        public const float WaterCenterJitter = 14f;
        public const float FoodPatchCenterJitter = 12f;
        public const float HerbivoreClusterJitter = 14f;
        public const float PredatorClusterJitter = 10f;
        public const float MinWaterSeparation = 8f;
        public const float MinPatchSeparation = 6f;
        public const float MinClusterSeparation = 10f;
        public const float MinPredatorHerbivoreStandoff = 20f;
        const int PlacementAttempts = 24;

        public static readonly Vector3 Origin = Vector3.zero;
        public static readonly Vector3 ForestCenter = new Vector3(-22f, 0f, 44f);
        public static readonly Vector3 WetlandCenter = new Vector3(-40f, 0f, -30f);
        public static readonly Vector3 RockyCenter = new Vector3(40f, 0f, -36f);

        public static float EcologicalInnerRadius => PlayableRadius - EcologicalRimWidth;

        public static IReadOnlyList<BiomeZone> CreateLobes()
        {
            return new List<BiomeZone>
            {
                Zone(BiomeKind.Forest, ForestCenter, 24.5f),
                Zone(BiomeKind.Forest, new Vector3(-44f, 0f, 28f), 19f),
                Zone(BiomeKind.Forest, new Vector3(6f, 0f, 52f), 17f),
                Zone(BiomeKind.Forest, new Vector3(-38f, 0f, 52f), 15f),
                Zone(BiomeKind.Wetland, WetlandCenter, 22.5f),
                Zone(BiomeKind.Wetland, new Vector3(-52f, 0f, -8f), 15f),
                Zone(BiomeKind.Wetland, new Vector3(-24f, 0f, -46f), 15f),
                Zone(BiomeKind.Rocky, RockyCenter, 20.5f),
                Zone(BiomeKind.Rocky, new Vector3(52f, 0f, -14f), 15f),
                Zone(BiomeKind.Rocky, new Vector3(22f, 0f, -50f), 15f)
            };
        }

        public static IReadOnlyList<WaterSiteSpec> WaterSites { get; } = new[]
        {
            WaterSiteSpec.Create("WetlandCoreA", new Vector3(-40f, 0f, -30f)),
            WaterSiteSpec.Create("WetlandCoreB", new Vector3(-32f, 0f, -40f)),
            WaterSiteSpec.Create("WetMeadow", new Vector3(-18f, 0f, -20f)),
            WaterSiteSpec.Create("ForestEdgeSpring", new Vector3(-18f, 0f, 30f)),
            WaterSiteSpec.Create("GrasslandWater", new Vector3(4f, 0f, 2f)),
            WaterSiteSpec.Create("RockySeam", new Vector3(22f, 0f, -24f)),
            WaterSiteSpec.Create("WetGrassConnector", new Vector3(-8f, 0f, -10f))
        };

        public static IReadOnlyList<FoodPatchSpec> FoodPatches { get; } = new[]
        {
            FoodPatchSpec.Create(BiomeKind.Grassland, new Vector3(0f, 0f, 0f), 10f, 28),
            FoodPatchSpec.Create(BiomeKind.Grassland, new Vector3(18f, 0f, 8f), 8f, 18),
            FoodPatchSpec.Create(BiomeKind.Grassland, new Vector3(-8f, 0f, -6f), 8f, 16),
            FoodPatchSpec.Create(BiomeKind.Grassland, new Vector3(12f, 0f, -14f), 8f, 16),
            FoodPatchSpec.Create(BiomeKind.Grassland, new Vector3(-14f, 0f, 10f), 8f, 16),
            FoodPatchSpec.Create(BiomeKind.Grassland, new Vector3(28f, 0f, 6f), 7f, 14),
            FoodPatchSpec.Create(BiomeKind.Grassland, new Vector3(8f, 0f, 22f), 7f, 14),
            FoodPatchSpec.Create(BiomeKind.Grassland, new Vector3(22f, 0f, 18f), 7f, 12),
            FoodPatchSpec.Create(BiomeKind.Grassland, new Vector3(-22f, 0f, 4f), 7f, 14),
            FoodPatchSpec.Create(BiomeKind.Grassland, new Vector3(6f, 0f, -24f), 7f, 12),
            FoodPatchSpec.Create(BiomeKind.Grassland, new Vector3(32f, 0f, -4f), 7f, 14),
            FoodPatchSpec.Create(BiomeKind.Forest, new Vector3(-18f, 0f, 42f), 8f, 26),
            FoodPatchSpec.Create(BiomeKind.Forest, new Vector3(-38f, 0f, 28f), 7f, 18),
            FoodPatchSpec.Create(BiomeKind.Forest, new Vector3(-8f, 0f, 50f), 7f, 16),
            FoodPatchSpec.Create(BiomeKind.Forest, new Vector3(-28f, 0f, 38f), 7f, 16),
            FoodPatchSpec.Create(BiomeKind.Forest, new Vector3(-14f, 0f, 32f), 6f, 12),
            FoodPatchSpec.Create(BiomeKind.Wetland, new Vector3(-42f, 0f, -24f), 7f, 14),
            FoodPatchSpec.Create(BiomeKind.Wetland, new Vector3(-28f, 0f, -34f), 6f, 12),
            FoodPatchSpec.Create(BiomeKind.Wetland, new Vector3(-18f, 0f, -22f), 6f, 10),
            FoodPatchSpec.Create(BiomeKind.Rocky, new Vector3(36f, 0f, -32f), 6f, 10),
            FoodPatchSpec.Create(BiomeKind.Rocky, new Vector3(48f, 0f, -18f), 5f, 6),
            FoodPatchSpec.Create(BiomeKind.Rocky, new Vector3(24f, 0f, -40f), 5f, 6)
        };

        public static IReadOnlyList<FounderClusterSpec> CreateHerbivoreClusters(bool fullLoadBenchmark)
        {
            return new[]
            {
                FounderClusterSpec.Create("CentralGrassland", CreatureRole.Herbivore, new Vector3(4f, 0f, 2f), 10f, fullLoadBenchmark ? 18 : 16),
                FounderClusterSpec.Create("EastGrassland", CreatureRole.Herbivore, new Vector3(28f, 0f, 6f), 10f, fullLoadBenchmark ? 14 : 12),
                FounderClusterSpec.Create("ForestEdgeMeadow", CreatureRole.Herbivore, new Vector3(-16f, 0f, 22f), 10f, fullLoadBenchmark ? 14 : 12),
                FounderClusterSpec.Create("WetMeadow", CreatureRole.Herbivore, new Vector3(-20f, 0f, -16f), 10f, fullLoadBenchmark ? 12 : 10),
                FounderClusterSpec.Create("SouthernGrassland", CreatureRole.Herbivore, new Vector3(6f, 0f, -22f), 9f, fullLoadBenchmark ? 12 : 8),
                FounderClusterSpec.Create("NorthEastTransition", CreatureRole.Herbivore, new Vector3(16f, 0f, 24f), 8f, fullLoadBenchmark ? 10 : 6)
            };
        }

        public static IReadOnlyList<FounderClusterSpec> CreatePredatorClusters(bool fullLoadBenchmark)
        {
            var packSize = fullLoadBenchmark ? 6 : 4;
            return new[]
            {
                FounderClusterSpec.Create("ForestPack", CreatureRole.Predator, new Vector3(-40f, 0f, 30f), 7f, packSize),
                FounderClusterSpec.Create("RockyPack", CreatureRole.Predator, new Vector3(34f, 0f, -34f), 7f, packSize)
            };
        }

        public static PlantSpawnSettings CreateSpawnSettings(int plantSeed)
        {
            return new PlantSpawnSettings
            {
                Seed = plantSeed,
                WorldRadius = PlayableRadius,
                DefaultDensity = BiomeMap.DefaultDensityFor(BiomeKind.Grassland),
                MinSeparation = 1.6f,
                DefaultCapacity = 20f,
                DefaultRemaining = 20f,
                DefaultRegenPerSecond = 0.5f,
                DefaultRegenDelaySeconds = 2f,
                MaxPlacementAttempts = 32
            };
        }

        /// <summary>
        /// Derives water, food-patch, and founder-cluster centers from independent seed streams
        /// while preserving authored counts, radii, names, and biome affinities.
        /// </summary>
        public static SeededWorldLayout CreateSeededLayout(
            int waterSeed,
            int plantSeed,
            int founderPositionSeed,
            bool fullLoadBenchmark)
        {
            var map = CreateBiomeMap();
            // Salt layout streams so patch/cluster centers do not consume the same
            // first draws as plant micro-placement / animal-in-cluster offsets.
            var waterRng = new System.Random(Derive(waterSeed, 701));
            var plantRng = new System.Random(Derive(plantSeed, 503));
            var founderRng = new System.Random(Derive(founderPositionSeed, 911));

            var placedWaters = new List<Vector3>(WaterSites.Count);
            var waters = new WaterSiteSpec[WaterSites.Count];
            for (var i = 0; i < WaterSites.Count; i++)
            {
                var template = WaterSites[i];
                var preferred = map.ResolveKind(template.Position);
                var position = SampleCenter(
                    template.Position,
                    WaterCenterJitter,
                    preferred,
                    map,
                    waterRng,
                    placedWaters,
                    MinWaterSeparation);
                waters[i] = WaterSiteSpec.Create(template.Name, position);
                placedWaters.Add(position);
            }

            var placedPatches = new List<Vector3>(FoodPatches.Count);
            var patches = new FoodPatchSpec[FoodPatches.Count];
            for (var i = 0; i < FoodPatches.Count; i++)
            {
                var template = FoodPatches[i];
                var position = SampleCenter(
                    template.Center,
                    FoodPatchCenterJitter,
                    template.Biome,
                    map,
                    plantRng,
                    placedPatches,
                    MinPatchSeparation);
                patches[i] = FoodPatchSpec.Create(template.Biome, position, template.Radius, template.Count);
                placedPatches.Add(position);
            }

            var herbivoreTemplates = CreateHerbivoreClusters(fullLoadBenchmark);
            var placedClusters = new List<Vector3>(herbivoreTemplates.Count + 2);
            var herbivores = new FounderClusterSpec[herbivoreTemplates.Count];
            for (var i = 0; i < herbivoreTemplates.Count; i++)
            {
                var template = herbivoreTemplates[i];
                var preferred = map.ResolveKind(template.Center);
                var position = SampleCenter(
                    template.Center,
                    HerbivoreClusterJitter,
                    preferred,
                    map,
                    founderRng,
                    placedClusters,
                    MinClusterSeparation);
                herbivores[i] = FounderClusterSpec.Create(
                    template.Name, template.Role, position, template.Radius, template.Count);
                placedClusters.Add(position);
            }

            var predatorTemplates = CreatePredatorClusters(fullLoadBenchmark);
            var predators = new FounderClusterSpec[predatorTemplates.Count];
            for (var i = 0; i < predatorTemplates.Count; i++)
            {
                var template = predatorTemplates[i];
                var preferred = map.ResolveKind(template.Center);
                var position = SamplePredatorCenter(
                    template.Center,
                    PredatorClusterJitter,
                    preferred,
                    map,
                    founderRng,
                    placedClusters,
                    herbivores);
                predators[i] = FounderClusterSpec.Create(
                    template.Name, template.Role, position, template.Radius, template.Count);
                placedClusters.Add(position);
            }

            return new SeededWorldLayout(waters, patches, herbivores, predators);
        }

        static BiomeMap CreateBiomeMap()
        {
            var map = new BiomeMap();
            map.ConfigureDefaults(
                BiomeKind.Grassland,
                BiomeMap.DefaultRegenFor(BiomeKind.Grassland),
                BiomeMap.DefaultTemperatureFor(BiomeKind.Grassland),
                BiomeMap.DefaultDensityFor(BiomeKind.Grassland));
            map.ReplaceZones(CreateLobes());
            return map;
        }

        static Vector3 SamplePredatorCenter(
            Vector3 anchor,
            float jitter,
            BiomeKind preferred,
            BiomeMap map,
            System.Random rng,
            List<Vector3> placed,
            IReadOnlyList<FounderClusterSpec> herbivores)
        {
            Vector3 best = ClampToInner(anchor);
            var bestDistance = NearestHerbivoreDistance(best, herbivores);
            var found = false;
            for (var attempt = 0; attempt < PlacementAttempts * 2; attempt++)
            {
                var radius = attempt < PlacementAttempts ? jitter : jitter * 1.75f;
                var candidate = SampleOffset(anchor, radius, rng);
                candidate = ClampToInner(candidate);
                if (!FarEnough(candidate, placed, MinClusterSeparation))
                {
                    continue;
                }

                var distance = NearestHerbivoreDistance(candidate, herbivores);
                if (distance < MinPredatorHerbivoreStandoff)
                {
                    if (!found || distance > bestDistance)
                    {
                        best = candidate;
                        bestDistance = distance;
                        found = true;
                    }

                    continue;
                }

                if (map.ResolveKind(candidate) == preferred || attempt >= PlacementAttempts)
                {
                    return candidate;
                }

                if (!found || distance > bestDistance)
                {
                    best = candidate;
                    bestDistance = distance;
                    found = true;
                }
            }

            return found ? best : ClampToInner(anchor);
        }

        static Vector3 SampleCenter(
            Vector3 anchor,
            float jitter,
            BiomeKind preferred,
            BiomeMap map,
            System.Random rng,
            List<Vector3> placed,
            float minSeparation)
        {
            Vector3 best = ClampToInner(anchor);
            var found = false;
            for (var attempt = 0; attempt < PlacementAttempts; attempt++)
            {
                var candidate = SampleOffset(anchor, jitter, rng);
                candidate = ClampToInner(candidate);
                if (!FarEnough(candidate, placed, minSeparation))
                {
                    continue;
                }

                if (map.ResolveKind(candidate) == preferred)
                {
                    return candidate;
                }

                if (!found)
                {
                    best = candidate;
                    found = true;
                }
            }

            return found ? best : ClampToInner(anchor);
        }

        static Vector3 SampleOffset(Vector3 anchor, float jitter, System.Random rng)
        {
            var angle = rng.NextDouble() * Math.PI * 2.0;
            var distance = Math.Sqrt(rng.NextDouble()) * jitter;
            return new Vector3(
                anchor.x + (float)(Math.Cos(angle) * distance),
                0f,
                anchor.z + (float)(Math.Sin(angle) * distance));
        }

        static Vector3 ClampToInner(Vector3 position)
        {
            var planar = new Vector3(position.x, 0f, position.z);
            var limit = EcologicalInnerRadius;
            if (planar.sqrMagnitude <= limit * limit)
            {
                return planar;
            }

            return planar.normalized * limit;
        }

        static bool FarEnough(Vector3 candidate, List<Vector3> placed, float minSeparation)
        {
            var minSqr = minSeparation * minSeparation;
            for (var i = 0; i < placed.Count; i++)
            {
                var delta = candidate - placed[i];
                delta.y = 0f;
                if (delta.sqrMagnitude < minSqr)
                {
                    return false;
                }
            }

            return true;
        }

        static int Derive(int seed, int salt)
        {
            unchecked
            {
                return (seed * 397) ^ salt;
            }
        }

        public static int SumPatchPlants()
        {
            var total = 0;
            for (var i = 0; i < FoodPatches.Count; i++)
            {
                total += FoodPatches[i].Count;
            }

            return total;
        }

        public static int SumClusterCount(IReadOnlyList<FounderClusterSpec> clusters)
        {
            var total = 0;
            if (clusters == null)
            {
                return 0;
            }

            for (var i = 0; i < clusters.Count; i++)
            {
                if (clusters[i] != null)
                {
                    total += clusters[i].Count;
                }
            }

            return total;
        }

        public static void MeasureBiomeShares(
            int samples,
            out float grassland,
            out float forest,
            out float wetland,
            out float rocky)
        {
            var map = new BiomeMap();
            map.ConfigureDefaults(
                BiomeKind.Grassland,
                BiomeMap.DefaultRegenFor(BiomeKind.Grassland),
                BiomeMap.DefaultTemperatureFor(BiomeKind.Grassland),
                BiomeMap.DefaultDensityFor(BiomeKind.Grassland));
            map.ReplaceZones(CreateLobes());

            var counts = new int[4];
            var rng = new System.Random(7);
            var accepted = 0;
            var radius = PlayableRadius;
            while (accepted < samples)
            {
                var angle = rng.NextDouble() * System.Math.PI * 2.0;
                var distance = System.Math.Sqrt(rng.NextDouble()) * radius;
                var position = new Vector3(
                    (float)(System.Math.Cos(angle) * distance),
                    0f,
                    (float)(System.Math.Sin(angle) * distance));
                var kind = map.ResolveKind(position);
                counts[(int)kind]++;
                accepted++;
            }

            grassland = counts[(int)BiomeKind.Grassland] / (float)samples;
            forest = counts[(int)BiomeKind.Forest] / (float)samples;
            wetland = counts[(int)BiomeKind.Wetland] / (float)samples;
            rocky = counts[(int)BiomeKind.Rocky] / (float)samples;
        }

        public static float NearestHerbivoreDistance(Vector3 predatorCenter, IReadOnlyList<FounderClusterSpec> herbivores)
        {
            var best = float.MaxValue;
            for (var i = 0; i < herbivores.Count; i++)
            {
                var herd = herbivores[i];
                if (herd == null)
                {
                    continue;
                }

                var delta = predatorCenter - herd.Center;
                delta.y = 0f;
                var mag = delta.magnitude;
                if (mag < best)
                {
                    best = mag;
                }
            }

            return best;
        }

        static BiomeZone Zone(BiomeKind kind, Vector3 center, float radius)
        {
            return BiomeZone.Create(
                kind,
                center,
                radius,
                BiomeMap.DefaultDensityFor(kind),
                BiomeMap.DefaultRegenFor(kind),
                BiomeMap.DefaultTemperatureFor(kind));
        }
    }
}
