using NUnit.Framework;
using UnityEngine;
using EvoLife.AI;
using EvoLife.Common;
using EvoLife.Creatures;
using EvoLife.Simulation;

namespace EvoLife.Tests
{
    public sealed class TrainingRuntimeTests
    {
        [Test]
        public void LifecycleTick_AdvancesRegisteredCreatureBiology()
        {
            var root = new GameObject("LifecycleTickRoot");
            var creature = new GameObject("LifecycleTickCreature");
            var definition = ScriptableObject.CreateInstance<SpeciesVitalsDefinition>();
            try
            {
                var tracker = root.AddComponent<PopulationTracker>();
                var hub = root.AddComponent<CreatureLifecycleHub>();
                hub.Bind(tracker);
                var identity = creature.AddComponent<CreatureIdentity>();
                identity.Assign(new CreatureId(1), "herbivore", CreatureRole.Herbivore);
                var vitals = creature.AddComponent<CreatureVitals>();
                vitals.Initialize(definition);
                tracker.Register(identity.Id, identity.Role);
                hub.RegisterSpawned(creature);

                var before = vitals.Hunger;
                hub.Tick(1f);

                Assert.Greater(vitals.Hunger, before);
                Assert.Greater(vitals.Age, 0f);
            }
            finally
            {
                Object.DestroyImmediate(creature);
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(definition);
            }
        }

        [Test]
        public void PredatorKill_ReportsOutcomeWithoutInstantNutrition()
        {
            var predator = new GameObject("TrainingPredator");
            var prey = new GameObject("TrainingPrey");
            var definition = ScriptableObject.CreateInstance<SpeciesVitalsDefinition>();
            try
            {
                predator.transform.position = Vector3.zero;
                prey.transform.position = new Vector3(0f, 0f, 0.5f);
                SimulationLayers.Apply(predator, SimulationLayers.Creature);
                SimulationLayers.Apply(prey, SimulationLayers.Creature);
                predator.AddComponent<CapsuleCollider>();
                prey.AddComponent<CapsuleCollider>();

                var predatorIdentity = predator.AddComponent<CreatureIdentity>();
                predatorIdentity.Assign(new CreatureId(1), "predator", CreatureRole.Predator);
                var preyIdentity = prey.AddComponent<CreatureIdentity>();
                preyIdentity.Assign(new CreatureId(2), "herbivore", CreatureRole.Herbivore);
                var predatorVitals = predator.AddComponent<CreatureVitals>();
                var preyVitals = prey.AddComponent<CreatureVitals>();
                predatorVitals.Initialize(definition);
                preyVitals.Initialize(definition);
                predatorVitals.Tick(10f);
                var hungerBefore = predatorVitals.Hunger;

                var settings = ScriptedBaselineSettings.PredatorDefaults();
                settings.AttackDistance = 1f;
                settings.AttackDamage = 1000f;
                settings.PreyHungerRelief = 5f;
                settings.PreyEnergyGain = 5f;
                var interactor = new LocalCreatureInteractor(
                    predatorVitals,
                    predator.transform,
                    null,
                    predatorIdentity,
                    () => 12f,
                    settings);
                Physics.SyncTransforms();

                Assert.IsTrue(interactor.TryAttack());
                Assert.IsFalse(preyVitals.IsAlive);
                Assert.IsTrue(interactor.LastOutcome.Succeeded);
                Assert.IsTrue(interactor.LastOutcome.TargetKilled);
                Assert.AreEqual(hungerBefore, predatorVitals.Hunger, 0.0001f);
            }
            finally
            {
                Object.DestroyImmediate(predator);
                Object.DestroyImmediate(prey);
                Object.DestroyImmediate(definition);
            }
        }
    }
}
