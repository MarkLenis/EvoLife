using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EvoLife.AI;
using EvoLife.Common;

namespace EvoLife.Tests
{
    public sealed class DemoNavigationPlayModeTests
    {
        [UnityTest]
        public IEnumerator DemoSweep_PreventsCrossingLandmarkObstacle()
        {
            var animal = new GameObject("DemoNavigationAnimal");
            animal.layer = SimulationLayers.Creature;
            var capsule = animal.AddComponent<CapsuleCollider>();
            capsule.radius = 0.42f; capsule.height = 1.4f; capsule.center = Vector3.up * 0.7f;
            var body = animal.AddComponent<Rigidbody>();
            body.isKinematic = true; body.useGravity = false;
            var movement = animal.AddComponent<PlanarMoveActionExecutor>();
            movement.ConfigureDemoNavigation(true, true);

            var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obstacle.name = "LandmarkObstacle";
            obstacle.layer = SimulationLayers.Decor;
            obstacle.transform.position = new Vector3(0f, 0.75f, 1.7f);
            obstacle.transform.localScale = new Vector3(2f, 1.5f, 0.8f);
            Physics.SyncTransforms();

            movement.ApplyActions(new[] { 1f, 0f, 0f });
            for (var i = 0; i < 35; i++) yield return new WaitForFixedUpdate();

            Assert.Less(animal.transform.position.z, 1.05f,
                "Demo sweep-and-slide must not move the capsule through a landmark.");
            Object.Destroy(animal);
            Object.Destroy(obstacle);
        }
    }
}
