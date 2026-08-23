using System;
using UnityEngine;
using EvoLife.Common;

namespace EvoLife.Environment
{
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
