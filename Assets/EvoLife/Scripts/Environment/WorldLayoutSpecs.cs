using System;
using System.Collections.Generic;
using UnityEngine;
using EvoLife.Common;

namespace EvoLife.Environment
{
    /// <summary>
    /// Seed-derived placement for water, food patches, and founder herds/packs.
    /// Biome lobe geometry stays fixed; only centers move.
    /// </summary>
    public sealed class SeededWorldLayout
    {
        public SeededWorldLayout(
            IReadOnlyList<WaterSiteSpec> waterSites,
            IReadOnlyList<FoodPatchSpec> foodPatches,
            IReadOnlyList<FounderClusterSpec> herbivoreClusters,
            IReadOnlyList<FounderClusterSpec> predatorClusters)
        {
            WaterSites = waterSites ?? Array.Empty<WaterSiteSpec>();
            FoodPatches = foodPatches ?? Array.Empty<FoodPatchSpec>();
            HerbivoreClusters = herbivoreClusters ?? Array.Empty<FounderClusterSpec>();
            PredatorClusters = predatorClusters ?? Array.Empty<FounderClusterSpec>();
        }

        public IReadOnlyList<WaterSiteSpec> WaterSites { get; }
        public IReadOnlyList<FoodPatchSpec> FoodPatches { get; }
        public IReadOnlyList<FounderClusterSpec> HerbivoreClusters { get; }
        public IReadOnlyList<FounderClusterSpec> PredatorClusters { get; }

        public IReadOnlyList<Vector3> WaterPositions()
        {
            var positions = new Vector3[WaterSites.Count];
            for (var i = 0; i < WaterSites.Count; i++)
            {
                positions[i] = WaterSites[i].Position;
            }

            return positions;
        }

        public IReadOnlyList<FounderClusterSpec> AllClusters()
        {
            var combined = new FounderClusterSpec[HerbivoreClusters.Count + PredatorClusters.Count];
            var written = 0;
            for (var i = 0; i < HerbivoreClusters.Count; i++)
            {
                combined[written++] = HerbivoreClusters[i];
            }

            for (var i = 0; i < PredatorClusters.Count; i++)
            {
                combined[written++] = PredatorClusters[i];
            }

            return combined;
        }
    }

    [Serializable]
    public sealed class FoodPatchSpec
    {
        public Vector3 Center;
        public float Radius;
        public int Count;
        public BiomeKind Biome;

        public static FoodPatchSpec Create(BiomeKind biome, Vector3 center, float radius, int count)
        {
            return new FoodPatchSpec
            {
                Biome = biome,
                Center = center,
                Radius = Mathf.Max(0f, radius),
                Count = Mathf.Max(0, count)
            };
        }
    }

    [Serializable]
    public sealed class WaterSiteSpec
    {
        public string Name;
        public Vector3 Position;

        public static WaterSiteSpec Create(string name, Vector3 position)
        {
            return new WaterSiteSpec
            {
                Name = string.IsNullOrEmpty(name) ? "Water" : name,
                Position = position
            };
        }
    }

    [Serializable]
    public sealed class FounderClusterSpec
    {
        public string Name;
        public CreatureRole Role;
        public Vector3 Center;
        public float Radius;
        public int Count;

        public static FounderClusterSpec Create(
            string name,
            CreatureRole role,
            Vector3 center,
            float radius,
            int count)
        {
            return new FounderClusterSpec
            {
                Name = string.IsNullOrEmpty(name) ? role.ToString() : name,
                Role = role,
                Center = center,
                Radius = Mathf.Max(0f, radius),
                Count = Mathf.Max(0, count)
            };
        }
    }
}
