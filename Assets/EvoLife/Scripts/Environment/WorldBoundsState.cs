using UnityEngine;

namespace EvoLife.Environment
{
    /// <summary>
    /// Deterministic planar playable-radius clamp. Does not enter observation vectors.
    /// Configured by resource/world layout; applied by locomotion.
    /// </summary>
    public static class WorldBoundsState
    {
        public static Vector3 Origin { get; private set; }

        public static float Radius { get; private set; }

        public static bool IsConfigured { get; private set; }

        public static void Configure(Vector3 origin, float radius)
        {
            Origin = origin;
            Radius = Mathf.Max(0f, radius);
            IsConfigured = Radius > 0f;
        }

        public static void Reset()
        {
            Origin = Vector3.zero;
            Radius = 0f;
            IsConfigured = false;
        }

        public static Vector3 ClampPlanar(Vector3 position)
        {
            if (!IsConfigured || Radius <= 0f)
            {
                return position;
            }

            var offsetX = position.x - Origin.x;
            var offsetZ = position.z - Origin.z;
            var sqr = offsetX * offsetX + offsetZ * offsetZ;
            var maxSqr = Radius * Radius;
            if (sqr <= maxSqr || sqr < 0.0000001f)
            {
                return position;
            }

            var scale = Radius / Mathf.Sqrt(sqr);
            return new Vector3(Origin.x + offsetX * scale, position.y, Origin.z + offsetZ * scale);
        }

        public static bool ContainsPlanar(Vector3 position)
        {
            if (!IsConfigured || Radius <= 0f)
            {
                return true;
            }

            var offsetX = position.x - Origin.x;
            var offsetZ = position.z - Origin.z;
            return offsetX * offsetX + offsetZ * offsetZ <= Radius * Radius + 0.0001f;
        }
    }
}
