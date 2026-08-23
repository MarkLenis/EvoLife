using NUnit.Framework;
using UnityEngine;
using EvoLife.AI;
using EvoLife.Common;
using EvoLife.UI;

namespace EvoLife.Tests
{
    public sealed class DemoShowcaseTests
    {
        [Test]
        public void ChapterFlow_ClampsAndMovesInOrder()
        {
            Assert.AreEqual(DemoChapter.AnimalIntelligence, DemoChapterFlow.Next(DemoChapter.LivingEcosystem));
            Assert.AreEqual(DemoChapter.RunSummary, DemoChapterFlow.Next(DemoChapter.RunSummary));
            Assert.AreEqual(DemoChapter.DisturbanceExperiment, DemoChapterFlow.Previous(DemoChapter.RunSummary));
            Assert.AreEqual(DemoChapter.LivingEcosystem, DemoChapterFlow.Previous(DemoChapter.LivingEcosystem));
        }

        [Test]
        public void AnimalWhy_ConnectsThirstToWaterDecision()
        {
            var snapshot = new SelectedCreatureSnapshot
            {
                HasSelection = true,
                Vitals = new StubVitalState { Thirst = 82f, MaxThirst = 100f },
                Intent = new IntentStub(AnimalIntentKind.Drink)
            };

            StringAssert.Contains("Thirst is 82%", AnimalStoryPresenter.Explain(snapshot));
            StringAssert.Contains("water", AnimalStoryPresenter.Explain(snapshot));
        }

        [Test]
        public void InterestingAnimalSelection_PrefersVisibleNonPatrolNeed()
        {
            var calm = AnimalStoryPresenter.InterestScore(
                new StubVitalState { IsAlive = true, Hunger = 5f, MaxHunger = 100f, Thirst = 5f, MaxThirst = 100f },
                new IntentStub(AnimalIntentKind.Patrol), null);
            var thirsty = AnimalStoryPresenter.InterestScore(
                new StubVitalState { IsAlive = true, Hunger = 5f, MaxHunger = 100f, Thirst = 80f, MaxThirst = 100f },
                new IntentStub(AnimalIntentKind.Drink), null);
            Assert.Greater(thirsty, calm);
        }

        [Test]
        public void EventImpact_ComparesAllVisibleBaselineFields()
        {
            var baseline = new DemoRunSnapshot { Prey = 20, Predators = 4, Births = 2, Deaths = 1, Carcasses = 1, PlantFood = 100f };
            var current = new DemoRunSnapshot { Prey = 17, Predators = 4, Births = 3, Deaths = 5, Carcasses = 3, PlantFood = 42f };
            var model = DemoEventImpactPresenter.Compare(baseline, current);
            Assert.AreEqual(-3, model.PreyDelta);
            Assert.AreEqual(1, model.BirthDelta);
            Assert.AreEqual(4, model.DeathDelta);
            Assert.AreEqual(2, model.CarcassDelta);
            Assert.AreEqual(-58f, model.PlantFoodDelta, 0.001f);
        }

        [Test]
        public void LineageComparison_ShowsInheritedTraitDirection()
        {
            var child = new SelectedCreatureSnapshot
            {
                HasSelection = true,
                Genome = new StubGenomeTraits(
                    (CanonicalTraitNames.BodySize, 1.4f),
                    (CanonicalTraitNames.BaseMovementSpeed, 2.2f),
                    (CanonicalTraitNames.MetabolismRate, 0.8f),
                    (CanonicalTraitNames.VisionRange, 12f))
            };
            var a = new StubGenomeTraits(
                (CanonicalTraitNames.BodySize, 1f),
                (CanonicalTraitNames.BaseMovementSpeed, 2f),
                (CanonicalTraitNames.MetabolismRate, 1f),
                (CanonicalTraitNames.VisionRange, 10f));
            var result = LineageComparisonPresenter.Build(child, a, a);
            StringAssert.Contains("Body size  ▲", result);
            StringAssert.Contains("Metabolism  ▼", result);
        }

        [Test]
        public void EscapeSteering_PrefersSafeRouteThatStillIncreasesDistance()
        {
            var candidates = new[] { Vector3.forward, Vector3.right, Vector3.left };
            var penalties = new[] { 20f, 0f, 4f };
            var chosen = DemoEscapeSteering.ChooseBestDirection(
                Vector3.zero, new Vector3(0f, 0f, -4f), candidates, penalties);
            Assert.AreEqual(Vector3.right, chosen);
            Assert.Greater(
                Vector3.Distance(chosen * 6f, new Vector3(0f, 0f, -4f)),
                Vector3.Distance(Vector3.zero, new Vector3(0f, 0f, -4f)));
        }

        sealed class IntentStub : IReadOnlyAnimalIntent
        {
            public IntentStub(AnimalIntentKind intent) { Intent = intent; }
            public AnimalIntentKind Intent { get; }
            public Vector3 GoalPosition => Vector3.forward;
            public bool HasGoal => true;
            public float IntentAgeSeconds => 1f;
        }
    }
}
