using EvoLife.AI;
using EvoLife.Common;
using EvoLife.Creatures;
using NUnit.Framework;
using UnityEngine;

namespace EvoLife.Tests
{
    public sealed class CreatureSpatialIndexTests
    {
        [Test]
        public void QueryFiltersRadiusRoleAndSelfAcrossCellBoundaries()
        {
            var root = new GameObject("spatial-index-test");
            try
            {
                var self = Creature(root.transform, "self", Vector3.zero, CreatureRole.Herbivore);
                Creature(root.transform, "near predator", new Vector3(8.1f, 0f, 0f), CreatureRole.Predator);
                Creature(root.transform, "far predator", new Vector3(20f, 0f, 0f), CreatureRole.Predator);
                Creature(root.transform, "near herbivore", new Vector3(2f, 0f, 0f), CreatureRole.Herbivore);
                var index = new CreatureSpatialIndex(8f);
                foreach (Transform child in root.transform)
                    index.Register(child, child.GetComponent<CreatureIdentity>());
                index.Rebuild();

                var results = new SpatialCreature[4];
                var count = index.Query(Vector3.zero, 10f, results, CreatureRole.Predator, self);
                Assert.That(count, Is.EqualTo(1));
                Assert.That(results[0].Transform.name, Is.EqualTo("near predator"));
            }
            finally { Object.DestroyImmediate(root); }
        }

        static Transform Creature(Transform parent, string name, Vector3 position, CreatureRole role)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = position;
            var identity = go.AddComponent<CreatureIdentity>();
            identity.Assign(new CreatureId(name.GetHashCode()), name, role);
            return go.transform;
        }
    }
}
