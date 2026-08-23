using UnityEngine;
using EvoLife.Common;

namespace EvoLife.AI
{
    /// <summary>
    /// Research-calibrated, unit-testable constants for the compressed wolf/deer ecology.
    /// The neural policy still controls tactical locomotion; these functions express the
    /// ecological preferences that would be impractical to relearn from a tiny arena.
    /// </summary>
    public static class PredationEcology
    {
        // The production day/night configuration uses 120 simulation seconds per day.
        public const float SimulatedDaySeconds = 120f;
        public const float CompressedYearSeconds = 1200f;
        public const float ReferenceDeerKillsPerPackDay = 0.68f;
        public const float ReferenceChaseSuccess = 0.20f;
        public const float ReferenceAnnualPredationLow = 0.15f;
        public const float ReferenceAnnualPredationHigh = 0.20f;
        public const float HardSafetyDistance = 9f;
        public const float PassiveAlertDistance = 14f;
        public const float ApproachingAlertDistance = 20f;
        public const float ActiveAlertDistance = 24f;
        public const float ApproachingFleeDistance = 12f;
        public const float ActiveFleeDistance = 16f;

        public static float HuntHungerThreshold(SeasonKind season)
        {
            switch (season)
            {
                case SeasonKind.Winter: return 0.16f;
                case SeasonKind.Autumn: return 0.19f;
                case SeasonKind.Spring: return 0.22f;
                case SeasonKind.Summer: return 0.25f;
                default: return 0.22f;
            }
        }

        public static float DetectionRange(SeasonKind season)
        {
            switch (season)
            {
                case SeasonKind.Winter: return 38f;
                case SeasonKind.Autumn: return 36f;
                default: return 34f;
            }
        }

        /// <summary>
        /// Scores the traits wild wolves commonly test for: poor condition, very young or
        /// senescent age, and separation from the herd. Prime, healthy, grouped adults score low.
        /// Inputs are normalized to [0,1].
        /// </summary>
        public static float Vulnerability(
            float healthRatio,
            float energyRatio,
            float hungerRatio,
            float thirstRatio,
            float ageRatio,
            float isolationRatio)
        {
            healthRatio = Mathf.Clamp01(healthRatio);
            energyRatio = Mathf.Clamp01(energyRatio);
            hungerRatio = Mathf.Clamp01(hungerRatio);
            thirstRatio = Mathf.Clamp01(thirstRatio);
            ageRatio = Mathf.Clamp01(ageRatio);
            isolationRatio = Mathf.Clamp01(isolationRatio);

            var juvenile = Mathf.Clamp01((0.18f - ageRatio) / 0.18f);
            var senescent = Mathf.Clamp01((ageRatio - 0.72f) / 0.28f);
            var ageRisk = Mathf.Max(juvenile, senescent);
            var poorCondition = (1f - healthRatio) * 0.36f
                + (1f - energyRatio) * 0.24f
                + hungerRatio * 0.12f
                + thirstRatio * 0.08f;

            return Mathf.Clamp01(0.06f + poorCondition + ageRisk * 0.12f + isolationRatio * 0.18f);
        }

        public static float AttackDamage(float baseDamage, float vulnerability, int nearbyPackMembers)
        {
            var conditionMultiplier = Mathf.Lerp(0.92f, 1.32f, Mathf.Clamp01(vulnerability));
            // Cooperation helps hold prey but has diminishing returns; it never makes a bite lethal.
            var cooperationMultiplier = 1f + Mathf.Clamp(nearbyPackMembers, 0, 3) * 0.07f;
            return Mathf.Max(0f, baseDamage) * conditionMultiplier * cooperationMultiplier;
        }

        public static float ThreatScore(float distance, bool activelyHunting, bool approaching)
        {
            distance = Mathf.Max(0f, distance);
            var hardSafety = distance <= HardSafetyDistance ? 220f : 0f;
            var active = activelyHunting ? 100f : 0f;
            var closing = approaching ? 30f : 0f;
            var proximity = Mathf.Max(0f, 32f - distance) * 3f;
            return hardSafety + active + closing + proximity;
        }

        public static ThreatResponseKind ClassifyThreat(float distance, bool activelyHunting, bool approaching)
        {
            if (distance <= HardSafetyDistance) return ThreatResponseKind.Flee;
            if (activelyHunting && distance <= ActiveFleeDistance) return ThreatResponseKind.Flee;
            if (approaching && distance <= ApproachingFleeDistance) return ThreatResponseKind.Flee;
            var alertDistance = activelyHunting
                ? ActiveAlertDistance
                : approaching ? ApproachingAlertDistance : PassiveAlertDistance;
            return distance <= alertDistance ? ThreatResponseKind.Alert : ThreatResponseKind.None;
        }

        public static float ResourceRiskCost(float nearestPredatorDistance, bool carcassNearby)
        {
            var cost = 0f;
            if (nearestPredatorDistance <= HardSafetyDistance) cost += 10000f;
            else if (nearestPredatorDistance < 22f)
                cost += (22f - nearestPredatorDistance) * 75f;
            if (carcassNearby) cost += 1800f;
            return cost;
        }

        /// <summary>
        /// A well-fed deer avoids risky feeding sites, while a severely hungry or thirsty
        /// animal progressively accepts exposure. Keeping risk at full strength at every
        /// need level caused long cross-map commutes and starvation beside abundant food.
        /// </summary>
        public static float ResourceRiskWeight(float needRatio)
        {
            needRatio = Mathf.Clamp01(needRatio);
            if (needRatio <= 0.45f) return 1f;
            if (needRatio >= 0.92f) return 0.015f;
            var urgency = Mathf.InverseLerp(0.45f, 0.92f, needRatio);
            urgency = urgency * urgency * (3f - 2f * urgency);
            return Mathf.Lerp(1f, 0.015f, urgency);
        }

        /// <summary>
        /// Passive vigilance yields progressively to critical hunger or thirst. Hard-safety
        /// and active-flight classifications remain authoritative and do not use this weight.
        /// </summary>
        public static float VigilanceWeight(float needRatio)
        {
            needRatio = Mathf.Clamp01(needRatio);
            if (needRatio <= 0.55f) return 1f;
            if (needRatio >= 0.90f) return 0.08f;
            var urgency = Mathf.InverseLerp(0.55f, 0.90f, needRatio);
            urgency = urgency * urgency * (3f - 2f * urgency);
            return Mathf.Lerp(1f, 0.08f, urgency);
        }

        public static bool IsAnnualPredationPlausible(float fraction) =>
            fraction >= ReferenceAnnualPredationLow && fraction <= ReferenceAnnualPredationHigh;
    }
}
