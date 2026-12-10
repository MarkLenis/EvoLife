using System;
using UnityEngine;
using EvoLife.Common;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Shared stylized palette. Simulation biome kinds stay authoritative;
    /// these colors are presentation-only.
    /// </summary>
    public static class PresentationPalette
    {
        public static readonly Color Grassland = new Color(0.50f, 0.70f, 0.28f);
        public static readonly Color Forest = new Color(0.16f, 0.40f, 0.22f);
        public static readonly Color Wetland = new Color(0.22f, 0.49f, 0.40f);
        public static readonly Color Rocky = new Color(0.61f, 0.52f, 0.38f);
        public static readonly Color Water = new Color(0.06f, 0.48f, 0.70f, 0.92f);
        public static readonly Color PlantHealthy = new Color(0.30f, 0.74f, 0.24f);
        public static readonly Color PlantDepleted = new Color(0.55f, 0.42f, 0.22f);
        public static readonly Color Herbivore = new Color(0.76f, 0.58f, 0.38f);
        public static readonly Color HerbivoreAccent = new Color(0.88f, 0.72f, 0.48f);
        public static readonly Color Predator = new Color(0.28f, 0.16f, 0.12f);
        public static readonly Color PredatorAccent = new Color(0.62f, 0.28f, 0.18f);
        public static readonly Color Drought = new Color(0.72f, 0.62f, 0.32f);
        public static readonly Color Scorch = new Color(0.22f, 0.11f, 0.06f);
        public static readonly Color Wildfire = new Color(1f, 0.42f, 0.12f);
        public static readonly Color HeatWave = new Color(1f, 0.55f, 0.28f);
        public static readonly Color DayAmbient = new Color(0.62f, 0.72f, 0.82f);
        // Moonlit, not blacked out: the shadow side of a Kenney mesh has to keep enough
        // level to read as a silhouette while a lamp or a fire still has room to pop.
        public static readonly Color NightAmbient = new Color(0.19f, 0.22f, 0.32f);
        // Trilight gradient: open sky overhead, warm scatter at the horizon, earth bounce below.
        public static readonly Color DayAmbientSky = new Color(0.56f, 0.66f, 0.82f);
        public static readonly Color DayAmbientHorizon = new Color(0.66f, 0.70f, 0.68f);
        public static readonly Color DayAmbientGround = new Color(0.36f, 0.38f, 0.28f);
        public static readonly Color NightAmbientSky = new Color(0.20f, 0.25f, 0.40f);
        public static readonly Color NightAmbientGround = new Color(0.12f, 0.14f, 0.19f);

        public static Color ForBiome(BiomeKind kind)
        {
            switch (kind)
            {
                case BiomeKind.Grassland:
                    return Grassland;
                case BiomeKind.Forest:
                    return Forest;
                case BiomeKind.Wetland:
                    return Wetland;
                case BiomeKind.Rocky:
                    return Rocky;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unhandled BiomeKind.");
            }
        }

        public static Color ForRole(CreatureRole role)
        {
            switch (role)
            {
                case CreatureRole.Herbivore:
                    return Herbivore;
                case CreatureRole.Predator:
                    return Predator;
                default:
                    throw new ArgumentOutOfRangeException(nameof(role), role, "Unhandled CreatureRole.");
            }
        }

        public static Color AccentForRole(CreatureRole role)
        {
            switch (role)
            {
                case CreatureRole.Herbivore:
                    return HerbivoreAccent;
                case CreatureRole.Predator:
                    return PredatorAccent;
                default:
                    throw new ArgumentOutOfRangeException(nameof(role), role, "Unhandled CreatureRole.");
            }
        }
    }
}
