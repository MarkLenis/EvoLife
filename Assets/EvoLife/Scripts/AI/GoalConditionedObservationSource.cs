using UnityEngine;
using EvoLife.Common;
using EvoLife.Environment;

namespace EvoLife.AI
{
    /// <summary>Appends goal, locomotion, group, water, day, season and forage context to v2.</summary>
    public sealed class GoalConditionedObservationSource : IObservationSource
    {
        readonly IObservationSource legacy;
        readonly Transform owner;
        readonly IReadOnlyAnimalIntent intent;
        readonly ILocomotionTelemetry locomotion;
        readonly ISocialGroupView group;
        readonly IReadOnlyDayNightState dayNight;
        readonly IReadOnlySeasonState seasons;
        readonly IReadOnlyResourceCensus resources;
        readonly float worldRadius;

        public GoalConditionedObservationSource(IObservationSource legacySource, Transform ownerTransform,
            IReadOnlyAnimalIntent animalIntent, ILocomotionTelemetry locomotionTelemetry,
            ISocialGroupView socialGroup, IReadOnlyDayNightState dayNightState,
            IReadOnlySeasonState seasonState, IReadOnlyResourceCensus resourceCensus, float radius)
        {
            legacy = legacySource; owner = ownerTransform; intent = animalIntent; locomotion = locomotionTelemetry;
            group = socialGroup; dayNight = dayNightState; seasons = seasonState; resources = resourceCensus;
            worldRadius = Mathf.Max(1f, radius);
        }

        public int ObservationSize => CreatureObservationSchemaV3.Size;

        public void WriteObservations(float[] buffer)
        {
            if (buffer == null || buffer.Length < ObservationSize) return;
            for (var n = 0; n < buffer.Length; n++) buffer[n] = 0f;
            legacy?.WriteObservations(buffer);
            if (intent != null)
            {
                var intentIndex = (int)intent.Intent;
                if (intentIndex >= 0 && intentIndex < CreatureObservationSchemaV3.IntentCount)
                    buffer[CreatureObservationSchemaV3.IndexIntent + intentIndex] = 1f;
                if (intent.HasGoal && owner != null) WriteLocalDirection(buffer, CreatureObservationSchemaV3.IndexGoal, intent.GoalPosition - owner.position, worldRadius);
            }
            if (locomotion != null)
            {
                var i = CreatureObservationSchemaV3.IndexLocomotion;
                buffer[i] = Mathf.Clamp01(locomotion.ActualSpeed / 10f);
                buffer[i + 1] = Mathf.Clamp01(locomotion.DesiredSpeed / 10f);
                buffer[i + 2] = Mathf.Clamp(locomotion.Acceleration / 20f, -1f, 1f);
                buffer[i + 3] = Mathf.Clamp(locomotion.YawRateDegrees / 180f, -1f, 1f);
            }
            if (owner != null)
            {
                buffer[CreatureObservationSchemaV3.IndexWalkability] = WaterBody.IsInsideAny(owner.position) ? 1f : 0f;
                buffer[CreatureObservationSchemaV3.IndexWalkability + 1] = NearestShoreDistance(owner.position);
            }
            if (group != null && owner != null)
            {
                var i = CreatureObservationSchemaV3.IndexGroup;
                WriteLocalDirection(buffer, i, group.GroupCenter - owner.position, 20f);
                var localHeading = owner.InverseTransformDirection(group.GroupHeading);
                buffer[i + 3] = localHeading.x; buffer[i + 4] = localHeading.z;
                buffer[i + 5] = Mathf.Clamp01(group.NearbyMemberCount / 16f);
                var localNearest = owner.InverseTransformDirection(group.NearestMemberDirection);
                buffer[i + 6] = localNearest.x;
                buffer[i + 7] = localNearest.z;
                buffer[i + 8] = group.NearestMemberDistance < float.MaxValue
                    ? Mathf.Clamp01(group.NearestMemberDistance / 20f) : 1f;
                var localSeparation = owner.InverseTransformDirection(group.SeparationDirection);
                buffer[i + 9] = localSeparation.x;
                buffer[i + 10] = localSeparation.z;
                buffer[i + 11] = group.SeparationStrength;
            }
            var e = CreatureObservationSchemaV3.IndexEnvironment;
            var day = dayNight != null ? dayNight.NormalizedTimeOfDay : 0f;
            buffer[e] = Mathf.Sin(day * Mathf.PI * 2f); buffer[e + 1] = Mathf.Cos(day * Mathf.PI * 2f);
            if (seasons != null) buffer[e + 2 + (int)seasons.Season] = 1f;
            buffer[e + 6] = seasons != null ? seasons.TemperatureNormalized : 0.5f;
            buffer[e + 7] = resources != null ? Mathf.Clamp01(resources.PlantAbundance) : 0f;
        }

        void WriteLocalDirection(float[] buffer, int index, Vector3 delta, float range)
        {
            delta.y = 0f; var distance = delta.magnitude;
            if (distance > 0.001f) delta /= distance;
            if (owner != null) delta = owner.InverseTransformDirection(delta);
            buffer[index] = delta.x; buffer[index + 1] = delta.z; buffer[index + 2] = Mathf.Clamp01(distance / range);
        }

        static float NearestShoreDistance(Vector3 position)
        {
            var waters = Object.FindObjectsByType<WaterBody>(FindObjectsSortMode.None);
            var best = float.MaxValue;
            for (var i = 0; i < waters.Length; i++)
                if (waters[i].TryGetNearestAccessPoint(position, out var access)) best = Mathf.Min(best, Vector3.Distance(position, access));
            return best < float.MaxValue ? Mathf.Clamp01(best / 20f) : 1f;
        }
    }
}
