using System.Collections;
using EvoLife.Environment;
using EvoLife.Presentation;
using EvoLife.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EvoLife.Tests
{
    public sealed class PresentationStartupTests
    {
        [UnityTest]
        public IEnumerator DelayedInteractivePolicySelectionBuildsWorldAndSpawnsFounders()
        {
            DemoLaunchState.ClearSelection();
            DemoLaunchState.ForceInteractiveSelectionForTests = true;
            var load = SceneManager.LoadSceneAsync("EvoLifeDemo", LoadSceneMode.Single);
            Assert.That(load, Is.Not.Null);
            yield return load;
            yield return null;

            var bootstrap = Object.FindFirstObjectByType<PresentationDemoBootstrap>();
            var resources = Object.FindFirstObjectByType<ResourceManager>();
            var world = Object.FindFirstObjectByType<PresentationWorldBuilder>();
            Assert.That(bootstrap, Is.Not.Null);
            Assert.That(resources, Is.Not.Null);
            Assert.That(world, Is.Not.Null);
            Assert.That(bootstrap.IsWired, Is.False, "Startup must wait for the visible policy selection.");
            Assert.That(resources.PlaceResourcesCallCount, Is.Zero, "Placeholder resources were placed before selection.");
            Assert.That(world.Built, Is.False, "Placeholder world was built before selection.");

            bootstrap.Wire();
            yield return null;

            var population = Object.FindFirstObjectByType<PopulationTracker>();
            Assert.That(bootstrap.IsWired, Is.True);
            Assert.That(population, Is.Not.Null);
            Assert.That(population.HerbivoreCount, Is.EqualTo(64));
            Assert.That(population.PredatorCount, Is.EqualTo(8));
            Assert.That(resources.PlaceResourcesCallCount, Is.EqualTo(1));
            Assert.That(resources.SpawnSettings.WorldRadius, Is.EqualTo(EcosystemWorldLayout.PlayableRadius));
            Assert.That(world.Built, Is.True);
            Assert.That(world.Ground.GroundCount, Is.GreaterThan(1));

            Time.timeScale = 1f;
            DemoLaunchState.ForceInteractiveSelectionForTests = false;
            DemoLaunchState.ClearSelection();
        }

        [UnityTest]
        public IEnumerator LearnedPpoSelection_UsesCompatibleModelsOrFallsBackWithoutBreakingWorld()
        {
            var catalog = EvoLife.AI.PresentationPolicyCatalog.LoadDefault();
            var modelsReady = catalog != null && catalog.IsReadyForInference(out _);
            DemoLaunchState.ClearSelection();
            DemoLaunchState.ForceInteractiveSelectionForTests = true;
            DemoLaunchState.Select(new EvoLife.AI.DemoLaunchOptions(
                EvoLife.AI.DemoPolicyMode.LearnedPpo,
                42,
                EvoLife.AI.DemoLaunchPurpose.Evaluation));

            var load = SceneManager.LoadSceneAsync("EvoLifeDemo", LoadSceneMode.Single);
            Assert.That(load, Is.Not.Null);
            yield return load;
            yield return null;

            var bootstrap = Object.FindFirstObjectByType<PresentationDemoBootstrap>();
            var population = Object.FindFirstObjectByType<PopulationTracker>();
            var world = Object.FindFirstObjectByType<PresentationWorldBuilder>();
            var agents = Object.FindObjectsByType<EvoLife.AI.EvoLifeCreatureAgent>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);

            Assert.That(bootstrap, Is.Not.Null);
            Assert.That(bootstrap.IsWired, Is.True);
            Assert.That(population, Is.Not.Null);
            Assert.That(population.HerbivoreCount, Is.EqualTo(64));
            Assert.That(population.PredatorCount, Is.EqualTo(8));
            Assert.That(world, Is.Not.Null);
            Assert.That(world.Built, Is.True);
            Assert.That(world.Ground.GroundCount, Is.GreaterThan(1));
            Assert.That(agents, Has.Length.EqualTo(72));
            foreach (var agent in agents)
            {
                if (modelsReady)
                {
                    Assert.That(agent.ConfiguredModelId, Is.Not.Empty,
                        agent.name + " did not receive a presentation model.");
                    Assert.That(agent.ControlEnabled, Is.True,
                        agent.name + " did not enable learned control.");
                }
                else
                {
                    Assert.That(agent.ConfiguredModelId, Is.Empty,
                        "A legacy semantic-revision model must not be silently loaded.");
                    Assert.That(agent.ControlEnabled, Is.False);
                }
            }

            Time.timeScale = 1f;
            DemoLaunchState.ForceInteractiveSelectionForTests = false;
            DemoLaunchState.ClearSelection();
        }
    }
}
