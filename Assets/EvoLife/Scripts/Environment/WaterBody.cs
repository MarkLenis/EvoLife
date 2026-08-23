using System.Collections.Generic;
using UnityEngine;
using EvoLife.Common;

namespace EvoLife.Environment
{
    /// <summary>
    /// Logical non-walkable pond footprint. Land animals interact from a shoreline point;
    /// presentation geometry never determines water access or collision rules.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WaterBody : MonoBehaviour, IWaterAccessProvider
    {
        [SerializeField, Min(0.1f)] float radius = 1.3f;
        [SerializeField, Min(0.05f)] float shorelineClearance = 0.45f;

        static readonly HashSet<WaterBody> ActiveBodies = new HashSet<WaterBody>();

        public float WaterRadius => Mathf.Max(0.1f, radius);
        public float ShorelineClearance => Mathf.Max(0.05f, shorelineClearance);

        void Awake() => ActiveBodies.Add(this);

        void OnEnable() => ActiveBodies.Add(this);

        void OnDisable() => ActiveBodies.Remove(this);

        public void Configure(float waterRadius, float accessClearance = 0.45f)
        {
            ActiveBodies.Add(this);
            radius = Mathf.Max(0.1f, waterRadius);
            shorelineClearance = Mathf.Max(0.05f, accessClearance);
        }

        public bool ContainsWater(Vector3 position, float extraRadius = 0f)
        {
            var offset = position - transform.position;
            offset.y = 0f;
            var effectiveRadius = Mathf.Max(0f, WaterRadius + extraRadius);
            return offset.sqrMagnitude < effectiveRadius * effectiveRadius;
        }

        public bool TryGetNearestAccessPoint(Vector3 fromPosition, out Vector3 accessPoint)
        {
            var direction = fromPosition - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
            {
                direction = transform.forward;
                direction.y = 0f;
            }

            direction.Normalize();
            accessPoint = transform.position + direction * (WaterRadius + ShorelineClearance);
            accessPoint.y = fromPosition.y;
            return true;
        }

        public static Vector3 ProjectOutsideWater(Vector3 fromPosition, Vector3 candidate, float clearance)
        {
            foreach (var body in ActiveBodies)
            {
                if (body == null || !body.ContainsWater(candidate, clearance))
                {
                    continue;
                }

                var direction = candidate - body.transform.position;
                direction.y = 0f;
                if (direction.sqrMagnitude < 0.0001f)
                {
                    direction = fromPosition - body.transform.position;
                    direction.y = 0f;
                }

                if (direction.sqrMagnitude < 0.0001f)
                {
                    direction = Vector3.forward;
                }

                direction.Normalize();
                candidate = body.transform.position
                    + direction * (body.WaterRadius + Mathf.Max(0f, clearance) + 0.001f);
                candidate.y = fromPosition.y;
            }

            return candidate;
        }

        public static bool IsInsideAny(Vector3 position, float extraRadius = 0f)
        {
            foreach (var body in ActiveBodies)
            {
                if (body != null && body.ContainsWater(position, extraRadius)) return true;
            }
            return false;
        }
    }
}
