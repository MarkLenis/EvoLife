using NUnit.Framework;
using UnityEngine;
using EvoLife.AI;
using EvoLife.Common;
using EvoLife.Environment;

namespace EvoLife.Tests
{
    public sealed class EcosystemUpgradeTests
    {
        [Test]
        public void WaterAccessPoint_IsReachableAndOutsidePond()
        {
            var root = new GameObject("Water");
            try
            {
                var body = root.AddComponent<WaterBody>();
                body.Configure(2f, 0.5f);
                Assert.IsTrue(body.TryGetNearestAccessPoint(new Vector3(5f, 0f, 0f), out var access));
                Assert.IsFalse(body.ContainsWater(access));
                Assert.AreEqual(2.5f, access.x, 0.001f);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void WaterProjection_NeverLeavesLandAnimalInsideWater()
        {
            var root = new GameObject("Water");
            try
            {
                var body = root.AddComponent<WaterBody>();
                body.Configure(2f, 0.4f);
                var projected = WaterBody.ProjectOutsideWater(new Vector3(4f, 0f, 0f), Vector3.zero, 0.2f);
                Assert.IsFalse(body.ContainsWater(projected),
                    "projected=" + projected + " radius=" + body.WaterRadius + " active=" + WaterBody.IsInsideAny(projected));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void SeasonClock_AdvancesDeterministically()
        {
            var root = new GameObject("Seasons");
            try
            {
                var seasons = root.AddComponent<SeasonManager>();
                seasons.Configure(20f, SeasonKind.Spring);
                seasons.Tick(20f);
                Assert.AreEqual(SeasonKind.Summer, seasons.Season);
                Assert.AreEqual(0.25f, seasons.NormalizedYear, 0.001f);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void V3Schema_IsStableAndGoalConditioned()
        {
            Assert.AreEqual(72, CreatureObservationSchemaV3.Size);
            Assert.AreEqual(2, CreatureObservationSchemaV3.SemanticRevision);
            Assert.AreEqual(12, CreatureObservationSchemaV3.IntentCount);
            Assert.AreEqual(12, CreatureObservationSchemaV3.GroupCount);
            Assert.AreEqual(CreatureObservationSchema.Size, CreatureObservationSchemaV3.IndexIntent);
        }

        [Test]
        public void HerdFormationSlots_AreUniqueAndSpacedInRings()
        {
            var leader = SocialGroupMember.FormationOffsetForIndex(0, 2.4f);
            var first = SocialGroupMember.FormationOffsetForIndex(1, 2.4f);
            var second = SocialGroupMember.FormationOffsetForIndex(2, 2.4f);
            var outer = SocialGroupMember.FormationOffsetForIndex(7, 2.4f);

            Assert.AreEqual(Vector3.zero, leader);
            Assert.AreEqual(2.4f, first.magnitude, 0.001f);
            Assert.AreEqual(2.4f, second.magnitude, 0.001f);
            Assert.Greater(Vector3.Distance(first, second), 1.5f);
            Assert.AreEqual(4.8f, outer.magnitude, 0.001f);
        }

        [Test]
        public void ActionV3_RejectsBackwardLocomotion()
        {
            var actions = CreatureActionSchema.ClampCopy(new[] { -1f, 0.2f, 0.5f });
            Assert.AreEqual(0f, actions[CreatureActionSchema.IndexForward]);
        }

        [Test]
        public void PredationEcology_PrefersVulnerableIsolatedPrey()
        {
            var primeGrouped = PredationEcology.Vulnerability(
                healthRatio: 1f, energyRatio: 0.9f, hungerRatio: 0.1f,
                thirstRatio: 0.1f, ageRatio: 0.45f, isolationRatio: 0f);
            var weakIsolated = PredationEcology.Vulnerability(
                healthRatio: 0.45f, energyRatio: 0.2f, hungerRatio: 0.8f,
                thirstRatio: 0.6f, ageRatio: 0.85f, isolationRatio: 1f);

            Assert.Greater(weakIsolated, primeGrouped + 0.5f);
        }

        [Test]
        public void PredationEcology_WinterPromotesMoreHuntAttemptsThanSummer()
        {
            Assert.Less(
                PredationEcology.HuntHungerThreshold(SeasonKind.Winter),
                PredationEcology.HuntHungerThreshold(SeasonKind.Summer));
            Assert.Greater(
                PredationEcology.DetectionRange(SeasonKind.Winter),
                PredationEcology.DetectionRange(SeasonKind.Summer));
        }

        [Test]
        public void PredationEcology_CooperationImprovesButDoesNotOneShot()
        {
            var damage = PredationEcology.AttackDamage(12f, 1f, 3);
            Assert.Greater(damage, 12f);
            Assert.Less(damage, 25f);
        }

        [Test]
        public void CreatureVitals_BoundsExpressedMetabolismWithinSpeciesRange()
        {
            var root = new GameObject("BoundedMetabolism");
            var definition = ScriptableObject.CreateInstance<EvoLife.Creatures.SpeciesVitalsDefinition>();
            try
            {
                var vitals = root.AddComponent<EvoLife.Creatures.CreatureVitals>();
                vitals.Initialize(definition);
                vitals.ApplyPhenotypeModifiers(new ExtremeMetabolismPhenotype(3f));
                Assert.AreEqual(1.35f, vitals.Biology.Modifiers.HungerRateMultiplier, 0.001f);
                vitals.ApplyPhenotypeModifiers(new ExtremeMetabolismPhenotype(0.2f));
                Assert.AreEqual(0.65f, vitals.Biology.Modifiers.HungerRateMultiplier, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(definition);
            }
        }

        [Test]
        public void EcologicalArrival_ComesToRestInsideInteractionRange()
        {
            Assert.AreEqual(0f, EcologicalIntentController.ArrivalSpeed01(1.15f, 1.15f), 0.001f);
            Assert.AreEqual(0f, EcologicalIntentController.ArrivalSpeed01(0.5f, 1.15f), 0.001f);
            Assert.Greater(EcologicalIntentController.ArrivalSpeed01(2f, 1.15f), 0f);
            Assert.AreEqual(1f, EcologicalIntentController.ArrivalSpeed01(4f, 1.15f), 0.001f);
        }

        [Test]
        public void MigrationDestinations_SeparateIndependentHerds()
        {
            var first = EcologicalIntentController.MigrationGroupOffset(1, SeasonKind.Autumn);
            var second = EcologicalIntentController.MigrationGroupOffset(2, SeasonKind.Autumn);
            Assert.Greater(Vector3.Distance(first, second), 3f);
            Assert.GreaterOrEqual(first.magnitude, 6f);
            Assert.LessOrEqual(first.magnitude, 12.01f);
        }

        [Test]
        public void PredatorRisk_UsesHardBufferAlertBandAndActiveHuntDistance()
        {
            Assert.AreEqual(
                ThreatResponseKind.Flee,
                PredationEcology.ClassifyThreat(8.9f, activelyHunting: false, approaching: false));
            Assert.AreEqual(
                ThreatResponseKind.Alert,
                PredationEcology.ClassifyThreat(12f, activelyHunting: false, approaching: false));
            Assert.AreEqual(
                ThreatResponseKind.Flee,
                PredationEcology.ClassifyThreat(15f, activelyHunting: true, approaching: false));
            Assert.AreEqual(
                ThreatResponseKind.Alert,
                PredationEcology.ClassifyThreat(22f, activelyHunting: true, approaching: false));
            Assert.AreEqual(
                ThreatResponseKind.None,
                PredationEcology.ClassifyThreat(30f, activelyHunting: true, approaching: false));
        }

        [Test]
        public void PredatorRisk_MakesOccupiedResourcesMoreExpensive()
        {
            var safe = PredationEcology.ResourceRiskCost(30f, carcassNearby: false);
            var watched = PredationEcology.ResourceRiskCost(14f, carcassNearby: false);
            var occupied = PredationEcology.ResourceRiskCost(7f, carcassNearby: true);
            Assert.AreEqual(0f, safe);
            Assert.Greater(watched, safe);
            Assert.Greater(occupied, watched + 5000f);
        }

        [Test]
        public void SevereNeed_TradesSafetyForReachableFoodOrWater()
        {
            Assert.AreEqual(1f, PredationEcology.ResourceRiskWeight(0.3f), 0.001f);
            Assert.Less(PredationEcology.ResourceRiskWeight(0.8f), 0.5f);
            Assert.LessOrEqual(PredationEcology.ResourceRiskWeight(1f), 0.02f);
            Assert.AreEqual(1f, PredationEcology.VigilanceWeight(0.4f), 0.001f);
            Assert.LessOrEqual(PredationEcology.VigilanceWeight(0.95f), 0.1f);
        }

        [Test]
        public void PatrolRhythm_IsCrepuscularForHerbivoresAndNocturnalForPredators()
        {
            var deerNoon = EcologicalIntentController.PatrolRestBias(CreatureRole.Herbivore, 0.25f);
            var deerDawn = EcologicalIntentController.PatrolRestBias(CreatureRole.Herbivore, 0f);
            var wolfNoon = EcologicalIntentController.PatrolRestBias(CreatureRole.Predator, 0.25f);
            var wolfMidnight = EcologicalIntentController.PatrolRestBias(CreatureRole.Predator, 0.75f);
            Assert.Greater(deerNoon, deerDawn);
            Assert.Greater(wolfNoon, wolfMidnight);
        }

        [Test]
        public void CriticalHunger_ExpandsSearchAndAllowsBoundedEmergencyRetry()
        {
            var normalRange = PredationEcology.HuntSearchRange(SeasonKind.Spring, 0.4f);
            var criticalRange = PredationEcology.HuntSearchRange(SeasonKind.Spring, 1f);
            Assert.AreEqual(PredationEcology.DetectionRange(SeasonKind.Spring), normalRange, 0.001f);
            Assert.GreaterOrEqual(criticalRange, 150f);
            Assert.IsFalse(PredationEcology.CanStartHunt(0.6f, 10f));
            Assert.IsFalse(PredationEcology.CanStartHunt(1f, 35f));
            Assert.IsTrue(PredationEcology.CanStartHunt(1f, 20f));
        }

        [Test]
        public void HuntRecovery_StrengthensOnlyFailedOrCriticalHuntSteering()
        {
            Assert.AreEqual(0.25f, PredationEcology.HuntPlannerAuthority(
                AnimalIntentKind.Chase, 0.25f, 0.4f, 0f), 0.001f);
            Assert.Greater(PredationEcology.HuntPlannerAuthority(
                AnimalIntentKind.Chase, 0.25f, 1f, 0f), 0.85f);
            Assert.Greater(PredationEcology.HuntPlannerAuthority(
                AnimalIntentKind.Attack, 0.20f, 0.4f, 4f), 0.90f);
            Assert.AreEqual(0.35f, PredationEcology.HuntPlannerAuthority(
                AnimalIntentKind.Patrol, 0.35f, 1f, 5f), 0.001f);
            Assert.Greater(PredationEcology.MaximumHuntBoutSeconds, PredationEcology.MaximumChaseSeconds);
        }

        [Test]
        public void ShippingAuthority_LeavesTacticalHuntControlMostlyToPpo()
        {
            var profile = TacticalAuthorityProfile.CreateShipping();
            Assert.That(profile.ForIntent(AnimalIntentKind.Rest), Is.EqualTo(1f).Within(0.001f));
            Assert.That(profile.ForIntent(AnimalIntentKind.Stalk), Is.EqualTo(0.30f).Within(0.001f));
            Assert.That(profile.ForIntent(AnimalIntentKind.Chase), Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(profile.ForIntent(AnimalIntentKind.Attack), Is.EqualTo(0.20f).Within(0.001f));
            Assert.That(profile.ForIntent(AnimalIntentKind.Flee), Is.EqualTo(0.40f).Within(0.001f));
            profile.AdaptationBoost = 0.25f;
            Assert.That(profile.ForIntent(AnimalIntentKind.Chase), Is.EqualTo(0.50f).Within(0.001f));
        }

        [Test]
        public void V3Revision2_WritesGoalDirectionInAgentLocalSpace()
        {
            var ownerObject = new GameObject("local-observation-owner");
            try
            {
                ownerObject.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                var intent = new FixedIntent(new Vector3(10f, 0f, 0f));
                var source = new GoalConditionedObservationSource(
                    null, ownerObject.transform, intent, null, null, null, null, null, 20f);
                var observations = new float[CreatureObservationSchemaV3.Size];
                source.WriteObservations(observations);
                Assert.That(observations[CreatureObservationSchemaV3.IndexGoal], Is.EqualTo(0f).Within(0.001f));
                Assert.That(observations[CreatureObservationSchemaV3.IndexGoal + 1], Is.EqualTo(1f).Within(0.001f));
            }
            finally { Object.DestroyImmediate(ownerObject); }
        }

        [Test]
        public void PredatorRecovery_UsesDailySleepAndLongPostFeedCooldowns()
        {
            var dawnThreshold = PredationEcology.CircadianHuntHungerThreshold(SeasonKind.Spring, 0f);
            var noonThreshold = PredationEcology.CircadianHuntHungerThreshold(SeasonKind.Spring, 0.25f);
            var sleepStart = PredationEcology.ScheduledSleepStartNormalized(3, 1);
            var sleepDuration = PredationEcology.ScheduledSleepDurationSeconds(3, 1);
            var huntStart = PredationEcology.ScheduledHuntWindowStartNormalized(3, 1);
            var deerSleepStart = PredationEcology.ScheduledHerbivoreSleepStartNormalized(7, 1);
            var deerSleepDuration = PredationEcology.ScheduledHerbivoreSleepDurationSeconds(7, 1);

            Assert.Greater(noonThreshold, dawnThreshold);
            Assert.That(sleepStart, Is.InRange(0.18f, 0.28f));
            Assert.That(sleepDuration, Is.InRange(
                PredationEcology.DailySleepMinimumSeconds,
                PredationEcology.DailySleepMaximumSeconds));
            Assert.IsTrue(PredationEcology.IsPackHuntWindowOpen(3, 1, huntStart + 0.01f, 0.4f));
            Assert.IsFalse(PredationEcology.IsPackHuntWindowOpen(3, 1, 0.35f, 0.4f));
            Assert.IsTrue(PredationEcology.IsPackHuntWindowOpen(3, 1, 0.35f, 0.8f));
            Assert.That(deerSleepStart, Is.InRange(0.62f, 0.74f));
            Assert.That(PredationEcology.ScheduledHerbivoreDozeStartNormalized(7, 1), Is.InRange(0.22f, 0.34f));
            Assert.That(deerSleepDuration, Is.InRange(
                PredationEcology.HerbivoreSleepMinimumSeconds,
                PredationEcology.HerbivoreSleepMaximumSeconds));
            Assert.Greater(
                PredationEcology.SuccessfulHuntCooldownSeconds,
                PredationEcology.SimulatedDaySeconds * 0.5f);
            Assert.Greater(
                PredationEcology.SuccessfulHuntCooldownSeconds,
                PredationEcology.FailedHuntCooldownSeconds);
        }

        sealed class ExtremeMetabolismPhenotype : IReadOnlyPhenotype
        {
            public ExtremeMetabolismPhenotype(float metabolism) { MetabolismMultiplier = metabolism; }
            public float MaxSpeedMultiplier => 1f;
            public float SprintSpeedMultiplier => 1f;
            public float MetabolismMultiplier { get; }
            public float SensoryRangeMultiplier => 1f;
            public float ReproductionThresholdMultiplier => 1f;
            public float MaxEnergyMultiplier => 1f;
            public float MaxAgeMultiplier => 1f;
            public float BodySizeMultiplier => 1f;
            public float Aggression => 0.3f;
        }

        sealed class FixedIntent : IReadOnlyAnimalIntent
        {
            public FixedIntent(Vector3 goal) { GoalPosition = goal; }
            public AnimalIntentKind Intent => AnimalIntentKind.Migrate;
            public Vector3 GoalPosition { get; }
            public bool HasGoal => true;
            public float IntentAgeSeconds => 1f;
        }
    }
}
