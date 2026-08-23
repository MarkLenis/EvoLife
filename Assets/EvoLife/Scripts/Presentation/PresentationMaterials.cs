using UnityEngine;
using UnityEngine.Rendering;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Shared materials for the demo world. Uses EvoLife shaders when imported,
    /// otherwise Built-in Unlit/Color. Callers must assign <c>sharedMaterial</c>
    /// (never <c>material</c>) to avoid per-renderer instancing.
    /// </summary>
    public static class PresentationMaterials
    {
        const string ColorShader = "EvoLife/StylizedColor";
        const string WaterShader = "EvoLife/StylizedWater";
        const string FallbackShader = "Unlit/Color";

        static Material grassland;
        static Material forest;
        static Material wetland;
        static Material rocky;
        static Material water;
        static Material plantHealthy;
        static Material plantDepleted;
        static Material herbivore;
        static Material herbivoreAccent;
        static Material predator;
        static Material predatorAccent;
        static Material wildfire;
        static Material smoke;
        static Material path;
        static Material forestEdge;
        static Material wetlandEdge;
        static Material rockyEdge;
        static Material meadowLight;
        static Material meadowDark;
        static Material waterShore;
        static Material waterHighlight;
        static Material valleyBackdrop;
        static Material mountain;
        static Material mountainShadow;
        static Material snow;
        static Material rockyLight;
        static Material rockyDark;
        static Material lichen;
        static Material quartz;
        static Material rockyGravel;

        public static Material Grassland => grassland != null ? grassland : (grassland = CreateOpaque(PresentationPalette.Grassland));
        public static Material Forest => forest != null ? forest : (forest = CreateOpaque(PresentationPalette.Forest));
        public static Material Wetland => wetland != null ? wetland : (wetland = CreateOpaque(PresentationPalette.Wetland));
        public static Material Rocky => rocky != null ? rocky : (rocky = CreateOpaque(PresentationPalette.Rocky));
        public static Material Water => water != null ? water : (water = CreateWater(PresentationPalette.Water));
        public static Material PlantHealthy => plantHealthy != null ? plantHealthy : (plantHealthy = CreateOpaque(PresentationPalette.PlantHealthy));
        public static Material PlantDepleted => plantDepleted != null ? plantDepleted : (plantDepleted = CreateOpaque(PresentationPalette.PlantDepleted));
        public static Material Herbivore => herbivore != null ? herbivore : (herbivore = CreateOpaque(PresentationPalette.Herbivore));
        public static Material HerbivoreAccent => herbivoreAccent != null ? herbivoreAccent : (herbivoreAccent = CreateOpaque(PresentationPalette.HerbivoreAccent));
        public static Material Predator => predator != null ? predator : (predator = CreateOpaque(PresentationPalette.Predator));
        public static Material PredatorAccent => predatorAccent != null ? predatorAccent : (predatorAccent = CreateOpaque(PresentationPalette.PredatorAccent));
        public static Material Wildfire => wildfire != null ? wildfire : (wildfire = CreateOpaque(PresentationPalette.Wildfire));
        public static Material Smoke => smoke != null ? smoke : (smoke = CreateWater(new Color(0.35f, 0.32f, 0.3f, 0.35f)));
        public static Material Path => path != null ? path : (path = CreateOpaque(new Color(0.50f, 0.55f, 0.31f)));
        public static Material MeadowLight => meadowLight != null ? meadowLight : (meadowLight = CreateOpaque(new Color(0.59f, 0.76f, 0.32f)));
        public static Material MeadowDark => meadowDark != null ? meadowDark : (meadowDark = CreateOpaque(new Color(0.39f, 0.61f, 0.24f)));
        public static Material WaterShore => waterShore != null ? waterShore : (waterShore = CreateOpaque(new Color(0.40f, 0.59f, 0.42f)));
        public static Material WaterHighlight => waterHighlight != null ? waterHighlight : (waterHighlight = CreateOpaque(new Color(0.30f, 0.78f, 0.82f)));
        public static Material ValleyBackdrop => valleyBackdrop != null ? valleyBackdrop : (valleyBackdrop = CreateOpaque(new Color(0.17f, 0.30f, 0.18f)));
        public static Material Mountain => mountain != null ? mountain : (mountain = CreateOpaque(new Color(0.35f, 0.34f, 0.31f)));
        public static Material MountainShadow => mountainShadow != null ? mountainShadow : (mountainShadow = CreateOpaque(new Color(0.22f, 0.27f, 0.22f)));
        public static Material Snow => snow != null ? snow : (snow = CreateOpaque(new Color(0.86f, 0.91f, 0.90f)));
        public static Material RockyLight => rockyLight != null ? rockyLight : (rockyLight = CreateOpaque(new Color(0.68f, 0.59f, 0.44f)));
        public static Material RockyDark => rockyDark != null ? rockyDark : (rockyDark = CreateOpaque(new Color(0.37f, 0.34f, 0.30f)));
        public static Material Lichen => lichen != null ? lichen : (lichen = CreateOpaque(new Color(0.56f, 0.66f, 0.30f)));
        public static Material Quartz => quartz != null ? quartz : (quartz = CreateOpaque(new Color(0.55f, 0.72f, 0.82f)));
        public static Material RockyGravel => rockyGravel != null ? rockyGravel : (rockyGravel = CreateOpaque(new Color(0.49f, 0.45f, 0.37f)));

        public static Material BiomeEdge(EvoLife.Common.BiomeKind kind)
        {
            switch (kind)
            {
                case EvoLife.Common.BiomeKind.Forest:
                    return forestEdge != null ? forestEdge : (forestEdge = CreateOpaque(Color.Lerp(PresentationPalette.Grassland, PresentationPalette.Forest, 0.56f)));
                case EvoLife.Common.BiomeKind.Wetland:
                    return wetlandEdge != null ? wetlandEdge : (wetlandEdge = CreateOpaque(Color.Lerp(PresentationPalette.Grassland, PresentationPalette.Wetland, 0.58f)));
                case EvoLife.Common.BiomeKind.Rocky:
                    return rockyEdge != null ? rockyEdge : (rockyEdge = CreateOpaque(Color.Lerp(PresentationPalette.Grassland, PresentationPalette.Rocky, 0.62f)));
                default:
                    return Grassland;
            }
        }

        public static Material ForBiome(EvoLife.Common.BiomeKind kind)
        {
            switch (kind)
            {
                case EvoLife.Common.BiomeKind.Grassland:
                    return Grassland;
                case EvoLife.Common.BiomeKind.Forest:
                    return Forest;
                case EvoLife.Common.BiomeKind.Wetland:
                    return Wetland;
                case EvoLife.Common.BiomeKind.Rocky:
                    return Rocky;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(kind), kind, "Unhandled BiomeKind.");
            }
        }

        public static Material ForRole(EvoLife.Common.CreatureRole role)
        {
            switch (role)
            {
                case EvoLife.Common.CreatureRole.Herbivore:
                    return Herbivore;
                case EvoLife.Common.CreatureRole.Predator:
                    return Predator;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(role), role, "Unhandled CreatureRole.");
            }
        }

        public static Material AccentForRole(EvoLife.Common.CreatureRole role)
        {
            switch (role)
            {
                case EvoLife.Common.CreatureRole.Herbivore:
                    return HerbivoreAccent;
                case EvoLife.Common.CreatureRole.Predator:
                    return PredatorAccent;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(role), role, "Unhandled CreatureRole.");
            }
        }

        static Material CreateOpaque(Color color)
        {
            var shader = FindSupported(ColorShader, FallbackShader, "Sprites/Default", "Standard");
            return Finish(shader, color, true);
        }

        static Material CreateWater(Color color)
        {
            var shader = FindSupported(WaterShader, ColorShader, FallbackShader, "Sprites/Default");
            var material = Finish(shader, color, false);
            if (material != null && material.HasProperty("_EdgeColor"))
            {
                material.SetColor("_EdgeColor", new Color(0.32f, 0.82f, 0.82f, 0.78f));
            }
            return material;
        }

        static Shader FindSupported(params string[] names)
        {
            for (var i = 0; i < names.Length; i++)
            {
                var shader = Shader.Find(names[i]);
                if (shader != null && shader.isSupported) return shader;
            }
            return null;
        }

        static Material Finish(Shader shader, Color color, bool opaque)
        {
            if (shader == null)
            {
                return null;
            }

            var material = new Material(shader)
            {
                name = "EvoLifePresentation",
                hideFlags = HideFlags.HideAndDontSave,
                enableInstancing = true,
                color = color
            };
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (!opaque)
            {
                material.renderQueue = (int)RenderQueue.Transparent;
            }

            return material;
        }
    }
}
