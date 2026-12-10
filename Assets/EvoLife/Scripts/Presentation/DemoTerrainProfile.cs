using UnityEngine;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Deterministic height field for the decorative foothill ring that frames the valley.
    /// It returns exactly zero everywhere the simulation can reach, so creature placement,
    /// the planar ground collider, navigation, and every ecological contract keep the flat
    /// world they were written against. Only presentation meshes read this.
    /// </summary>
    public static class DemoTerrainProfile
    {
        /// <summary>Radius inside which the world stays perfectly flat. Covers the playable
        /// radius (72) and the widest biome lobe envelope (~80.5) with margin.</summary>
        public const float FlatRadius = 82f;

        /// <summary>Radius where the foothills have fully faded back to the flat plane.</summary>
        public const float OuterRadius = 152f;

        /// <summary>Peak foothill height at the crest of the ring.</summary>
        public const float CrestHeight = 14.5f;

        /// <summary>Subtle presentation-only undulation inside the flat simulation disc.</summary>
        public const float InteriorMaxHeight = 0.85f;

        public static float InteriorHeight(float x, float z)
        {
            var distance = Mathf.Sqrt(x * x + z * z);
            if (distance > FlatRadius * 0.98f)
            {
                return 0f;
            }

            var ripple = Mathf.Sin(x * 0.11f + 0.7f) * Mathf.Cos(z * 0.09f - 1.2f)
                + 0.55f * Mathf.Sin(x * 0.04f - z * 0.05f + 2.1f);
            var fade = 1f - Mathf.SmoothStep(FlatRadius * 0.72f, FlatRadius * 0.98f, distance);
            return InteriorMaxHeight * ripple * 0.35f * fade;
        }

        public static float Height(float x, float z)
        {
            var distance = Mathf.Sqrt(x * x + z * z);
            if (distance <= FlatRadius || distance >= OuterRadius)
            {
                return 0f;
            }

            // A single sine bump is tangent-flat at both ends, so the valley floor and the
            // far apron meet the ring without a visible crease.
            var span = Mathf.InverseLerp(FlatRadius, OuterRadius, distance);
            var bump = Mathf.Pow(Mathf.Sin(span * Mathf.PI), 1.15f);

            var angle = Mathf.Atan2(z, x);
            var ridges = 1f
                + Mathf.Sin(angle * 3f + 0.4f) * 0.30f
                + Mathf.Sin(angle * 7f - 1.1f) * 0.17f
                + Mathf.Sin(angle * 13f + 2.3f) * 0.08f;
            // Kept long-wavelength: a tight radial ripple aliases against the ring
            // tessellation and reads as corduroy from the overview camera.
            var swell = 1f + Mathf.Sin(distance * 0.075f + angle * 2f) * 0.07f;

            return CrestHeight * bump * Mathf.Max(0.18f, ridges) * swell;
        }

        public static float Height(Vector3 position) => Height(position.x, position.z);

        /// <summary>Places a decorative prop on the foothill surface.</summary>
        public static Vector3 Ground(Vector3 position)
        {
            return new Vector3(position.x, position.y + Height(position.x, position.z), position.z);
        }

        /// <summary>Normalized crest fraction, used to pick grass / scree / rock tinting.</summary>
        public static float CrestFraction(float height) => Mathf.Clamp01(height / CrestHeight);
    }
}
