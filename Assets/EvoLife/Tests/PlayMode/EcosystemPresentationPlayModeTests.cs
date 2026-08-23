using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EvoLife.Common;
using EvoLife.Creatures;
using EvoLife.Environment;
using EvoLife.Presentation;
using EvoLife.Simulation;
using EvoLife.UI;

namespace EvoLife.Tests
{
    public sealed class EcosystemPresentationPlayModeTests
    {
        [UnityTest]
        public IEnumerator CameraAnchor_EcologySnapsController()
        {
            var cameraGo = new GameObject("UiCamera");
            cameraGo.AddComponent<Camera>();
            var controller = cameraGo.AddComponent<DesktopCameraController>();
            var anchors = PresentationCameraAnchors.Ensure(null);
            yield return null;
            var ecology = GameObject.Find(PresentationCameraAnchors.Ecology);
            Assert.IsNotNull(ecology);
            controller.ApplyAnchor(ecology.transform);
            Assert.AreEqual(DesktopCameraMode.Free, controller.Mode);
            Assert.AreEqual(ecology.transform.position.y, cameraGo.transform.position.y, 0.01f);
            Object.Destroy(cameraGo);
            Object.Destroy(anchors.gameObject);
        }

        [UnityTest]
        public IEnumerator PresentationStart_CanSpawnSixtyFourHerbivoresAndEightPredators()
        {
            var objects = new List<GameObject>();
            var vitals = ScriptableObject.CreateInstance<SpeciesVitalsDefinition>();
            var config = ScriptableObject.CreateInstance<SimulationConfig>();
            config.SetInitialPopulation(64, 8);
            config.Ecosystem.MaxHerbivores = 80;
            config.Ecosystem.MaxPredators = 12;
            var root = new GameObject("PlayModeSpawn");
            objects.Add(root);
            var tracker = root.AddComponent<PopulationTracker>();
            var hub = root.AddComponent<CreatureLifecycleHub>();
            hub.Bind(tracker);
            var spawner = root.AddComponent<CreatureSpawner>();
            var prefab = CreaturePresentationFactory.CreateTemplate(CreatureRole.Herbivore);
            objects.Add(prefab);
            spawner.Configure(tracker, hub, vitals: vitals);
            var clusters = new List<FounderClusterSpec>();
            clusters.AddRange(EcosystemWorldLayout.CreateHerbivoreClusters(false));
            clusters.AddRange(EcosystemWorldLayout.CreatePredatorClusters(false));
            InitialPopulationSpawner.SpawnFounders(
                spawner,
                config,
                prefab,
                prefab,
                Vector3.zero,
                new System.Random(DeterministicSeeds.FounderPositions(3)),
                clusters);
            yield return null;
            Assert.AreEqual(64, tracker.HerbivoreCount);
            Assert.AreEqual(8, tracker.PredatorCount);
            for (var i = 0; i < objects.Count; i++)
            {
                if (objects[i] != null)
                {
                    Object.Destroy(objects[i]);
                }
            }

            Object.DestroyImmediate(vitals);
            Object.DestroyImmediate(config);
            var leftovers = Object.FindObjectsOfType<CreatureIdentity>();
            for (var i = 0; i < leftovers.Length; i++)
            {
                if (leftovers[i] != null)
                {
                    Object.Destroy(leftovers[i].gameObject);
                }
            }
        }
    }
}
