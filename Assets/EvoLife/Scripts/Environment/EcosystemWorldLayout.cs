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
        public const float PlayableRadius = 72f;
        public const float VisualRadius = 95f;
        public const float EcologicalRimWidth = 12f;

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
            var extra = fullLoadBenchmark ? 1 : 0;
            return new[]
            {
                FounderClusterSpec.Create("ForestEdge", CreatureRole.Predator, new Vector3(-40f, 0f, 36f), 8f, 2 + extra),
                FounderClusterSpec.Create("RockyFringe", CreatureRole.Predator, new Vector3(22f, 0f, -42f), 8f, 2 + extra),
                FounderClusterSpec.Create("WetlandSeam", CreatureRole.Predator, new Vector3(-42f, 0f, 4f), 8f, 2 + extra),
                FounderClusterSpec.Create("OuterGrassland", CreatureRole.Predator, new Vector3(40f, 0f, 28f), 8f, 2 + extra)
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
