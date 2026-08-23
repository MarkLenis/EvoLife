using UnityEngine;
using EvoLife.Common;
using EvoLife.Environment;

namespace EvoLife.AI
{
    /// <summary>Deterministic, demo-only post-policy escape route selection.</summary>
    public static class DemoEscapeSteering
    {
        static readonly float[] Angles = { 0f, -28f, 28f, -55f, 55f, -82f, 82f };
        static readonly RaycastHit[] Hits = new RaycastHit[8];
        static readonly Collider[] Crowd = new Collider[16];
        static readonly Vector3[] Candidates = new Vector3[Angles.Length];
        static readonly float[] Penalties = new float[Angles.Length];

        public static Vector3 ChooseRuntimeDirection(
            Transform animal,
            Vector3 threatPosition,
            float lookAhead = 7f)
        {
            if (animal == null) return Vector3.forward;
            var away = animal.position - threatPosition;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f) away = animal.forward;
            away.Normalize();
            for (var i = 0; i < Angles.Length; i++)
            {
                var candidate = Quaternion.Euler(0f, Angles[i], 0f) * away;
                Candidates[i] = candidate;
                Penalties[i] = 0f;
                var endpoint = animal.position + candidate * lookAhead;
                if ((WorldBoundsState.ClampPlanar(endpoint) - endpoint).sqrMagnitude > 0.01f) Penalties[i] += 8f;
                var projected = WaterBody.ProjectOutsideWater(animal.position, endpoint, 0.3f);
                if ((projected - endpoint).sqrMagnitude > 0.1f) Penalties[i] += 7f;
                var mask = (1 << SimulationLayers.WorldStatic) | (1 << SimulationLayers.Decor);
                var hitCount = Physics.SphereCastNonAlloc(
                    animal.position + Vector3.up * 0.55f, 0.42f, candidate,
                    Hits, lookAhead, mask, QueryTriggerInteraction.Ignore);
                for (var h = 0; h < hitCount; h++)
                    if (Hits[h].collider != null) Penalties[i] += 10f / Mathf.Max(0.5f, Hits[h].distance);
                var crowdCount = Physics.OverlapSphereNonAlloc(
                    endpoint + Vector3.up * 0.5f, 1.8f, Crowd,
                    SimulationLayers.CreatureMask, QueryTriggerInteraction.Ignore);
                Penalties[i] += Mathf.Max(0, crowdCount - 1) * 0.55f;
            }
            return ChooseBestDirection(animal.position, threatPosition, Candidates, Penalties);
        }

        public static Vector3 ChooseBestDirection(
            Vector3 origin,
            Vector3 threatPosition,
            Vector3[] candidates,
            float[] penalties)
        {
            if (candidates == null || candidates.Length == 0) return Vector3.forward;
            var best = candidates[0].normalized;
            var bestScore = float.MinValue;
            var count = penalties == null ? candidates.Length : Mathf.Min(candidates.Length, penalties.Length);
            for (var i = 0; i < count; i++)
            {
                var direction = candidates[i]; direction.y = 0f;
                if (direction.sqrMagnitude < 0.001f) continue;
                direction.Normalize();
                var future = origin + direction * 6f;
                var separationGain = Vector3.Distance(future, threatPosition)
                    - Vector3.Distance(origin, threatPosition);
                var score = separationGain - (penalties != null ? penalties[i] : 0f) - i * 0.002f;
                if (score > bestScore) { bestScore = score; best = direction; }
            }
            return best;
        }
    }
}
