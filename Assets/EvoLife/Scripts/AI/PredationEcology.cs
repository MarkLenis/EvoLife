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
        // Stalking and positioning are not a chase. A pack may spend longer locating
        // and surrounding prey, while continuous high-effort chase remains bounded.
        public const float MaximumHuntBoutSeconds = 40f;
        public const float MaximumChaseSeconds = 14f;
        public const float FailedHuntRestSeconds = 12f;
        public const float FailedHuntCooldownSeconds = 42f;
        public const float SuccessfulFeedRestSeconds = 24f;
        public const float SuccessfulHuntCooldownSeconds = 96f;
        public const float PostFeedRetreatSeconds = 28f;
        public const float DailySleepMinimumSeconds = 20f;
        public const float DailySleepMaximumSeconds = 28f;
        public const float HerbivoreSleepMinimumSeconds = 12f;
        public const float HerbivoreSleepMaximumSeconds = 18f;
        public const float HerbivoreDozeMinimumSeconds = 6f;
        public const float HerbivoreDozeMaximumSeconds = 10f;
        public const float ScheduledHuntWindowNormalized = 0.10f;
        public const float CriticalHuntHungerThreshold = 0.72f;
        public const float EmergencyRetryHungerThreshold = 0.90f;
        public const float EmergencyRetryCooldownRemainingSeconds = 28f;
        public const float CriticalDetectionRange = 160f;
        public const float LocalCarcassSearchRange = 14f;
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

        /// <summary>
        /// Wolves can hunt at any time when need becomes critical, but ordinary new
        /// hunts are less likely around solar noon and remain concentrated around the
        /// dawn/dusk activity peaks represented by the compressed presentation day.
        /// </summary>
        public static float CircadianHuntHungerThreshold(SeasonKind season, float normalizedTime)
        {
            normalizedTime = Mathf.Repeat(normalizedTime, 1f);
            var distanceToNoon = Mathf.Abs(normalizedTime - 0.25f);
            distanceToNoon = Mathf.Min(distanceToNoon, 1f - distanceToNoon);
            var middayRestBias = Mathf.Clamp01(1f - distanceToNoon / 0.20f);
            return Mathf.Clamp01(HuntHungerThreshold(season) + middayRestBias * 0.22f);
        }

        /// <summary>Stable pack-level start time for one main rest bout per day.</summary>
        public static float ScheduledSleepStartNormalized(int packKey, int dayNumber)
        {
            return Mathf.Lerp(0.18f, 0.28f, StableUnit(packKey, dayNumber, 73));
        }

        /// <summary>Stable 4.4-6 hour equivalent rest bout in the 120-second day.</summary>
        public static float ScheduledSleepDurationSeconds(int packKey, int dayNumber)
        {
            return Mathf.Lerp(
                DailySleepMinimumSeconds,
                DailySleepMaximumSeconds,
                StableUnit(packKey, dayNumber, 131));
        }

        /// <summary>
        /// Deer are polyphasic rather than strictly nocturnal. This is the main visible
        /// herd bedding bout; short energy-driven rests can still occur at other times.
        /// </summary>
        public static float ScheduledHerbivoreSleepStartNormalized(int herdKey, int dayNumber)
        {
            return Mathf.Lerp(0.62f, 0.74f, StableUnit(herdKey, dayNumber, 157));
        }

        /// <summary>Stable daylight bedding opportunity, visible early in the demo.</summary>
        public static float ScheduledHerbivoreDozeStartNormalized(int herdKey, int dayNumber)
        {
            // Keep the opportunity within the specified 0.22-0.34 window while
            // leaving enough travel/lie-down time to show eight prone deer by 45s.
            return Mathf.Lerp(0.22f, 0.30f, StableUnit(herdKey, dayNumber, 149));
        }

        public static float ScheduledHerbivoreDozeDurationSeconds(int herdKey, int dayNumber)
        {
            return Mathf.Lerp(
                HerbivoreDozeMinimumSeconds,
                HerbivoreDozeMaximumSeconds,
                StableUnit(herdKey, dayNumber, 167));
        }

        public static float ScheduledHerbivoreSleepDurationSeconds(int herdKey, int dayNumber)
        {
            return Mathf.Lerp(
                HerbivoreSleepMinimumSeconds,
                HerbivoreSleepMaximumSeconds,
                StableUnit(herdKey, dayNumber, 173));
        }

        /// <summary>
        /// Spreads presentation packs across two crepuscular activity periods.
        /// A small day-specific jitter keeps the schedule organic without letting every
        /// pack begin a chase on the same simulation tick.
        /// </summary>
        public static float ScheduledHuntWindowStartNormalized(int packKey, int dayNumber)
        {
            var positivePackKey = packKey == int.MinValue ? int.MaxValue : Mathf.Abs(packKey);
            var slot = positivePackKey % 4;
            var baseStart = slot == 0 ? 0.015f
                : slot == 1 ? 0.135f
                : slot == 2 ? 0.485f
                : 0.605f;
            var jitter = Mathf.Lerp(-0.012f, 0.012f, StableUnit(packKey, dayNumber, 197));
            return Mathf.Clamp01(baseStart + jitter);
        }

        /// <summary>
        /// Ordinary hunts begin only in the pack's dawn/dusk window. Critical hunger is
        /// allowed to break the schedule so presentation pacing can never cause starvation.
        /// </summary>
        public static bool IsPackHuntWindowOpen(
            int packKey,
            int dayNumber,
            float normalizedTime,
            float hungerRatio)
        {
            if (hungerRatio >= CriticalHuntHungerThreshold) return true;
            var start = ScheduledHuntWindowStartNormalized(packKey, dayNumber);
            var time = Mathf.Repeat(normalizedTime, 1f);
            return time >= start && time <= start + ScheduledHuntWindowNormalized;
        }

        static float StableUnit(int first, int second, int salt)
        {
            var hash = unchecked(first * 73856093 ^ second * 19349663 ^ salt * 83492791);
            return (hash & 0x7fffffff) / (float)int.MaxValue;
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
        /// Healthy wolves hunt within their sensory neighbourhood. Severe hunger expands
        /// this to a pack-level search so a population split across biomes cannot starve
        /// merely because no deer entered the local 34-38 metre query radius.
        /// </summary>
        public static float HuntSearchRange(SeasonKind season, float hungerRatio)
        {
            var local = DetectionRange(season);
            var urgency = Mathf.InverseLerp(CriticalHuntHungerThreshold, 0.95f, Mathf.Clamp01(hungerRatio));
            return Mathf.Lerp(local, CriticalDetectionRange, urgency);
        }

        /// <summary>Starving wolves remember and scavenge available kills beyond local sensory range.</summary>
        public static float CarcassSearchRange(float hungerRatio)
        {
            var urgency = Mathf.InverseLerp(0.55f, 0.90f, Mathf.Clamp01(hungerRatio));
            return Mathf.Lerp(LocalCarcassSearchRange, CriticalDetectionRange, urgency);
        }

        /// <summary>Preserves a real failed-hunt break, but prevents a starving pack waiting all 42 seconds.</summary>
        public static bool CanStartHunt(float hungerRatio, float cooldownSeconds)
        {
            if (cooldownSeconds <= 0f) return true;
            return hungerRatio >= EmergencyRetryHungerThreshold
                && cooldownSeconds <= EmergencyRetryCooldownRemainingSeconds;
        }

        /// <summary>
        /// PPO keeps nominal tactical control. Critical need or a stalled approach
        /// progressively hands steering back to the deterministic goal follower.
        /// </summary>
        public static float HuntPlannerAuthority(
            AnimalIntentKind intent,
            float baseAuthority,
            float hungerRatio,
            float noProgressSeconds)
        {
            if (intent != AnimalIntentKind.Stalk
                && intent != AnimalIntentKind.Chase
                && intent != AnimalIntentKind.Attack)
                return Mathf.Clamp01(baseAuthority);

            var critical = Mathf.InverseLerp(
                CriticalHuntHungerThreshold,
                0.96f,
                Mathf.Clamp01(hungerRatio));
            var stalled = Mathf.InverseLerp(1.25f, 3f, Mathf.Max(0f, noProgressSeconds));
            var recovery = Mathf.Max(critical, stalled);
            var ceiling = intent == AnimalIntentKind.Stalk ? 0.82f
                : intent == AnimalIntentKind.Chase ? 0.90f
                : 0.96f;
            return Mathf.Max(
                Mathf.Clamp01(baseAuthority),
                Mathf.Lerp(Mathf.Clamp01(baseAuthority), ceiling, recovery));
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
