using NUnit.Framework;
using UnityEngine;
using EvoLife.Common;
using EvoLife.Creatures;
using EvoLife.Environment;
using EvoLife.Genetics;
using EvoLife.Presentation;

namespace EvoLife.Tests
{
    public sealed class PresentationTests
    {
        [Test]
        public void PhenotypeVisualScale_ClampsAndRejectsNonFinite()
        {
            Assert.AreEqual(PhenotypeVisualScale.Neutral, PhenotypeVisualScale.ForBodySize(float.NaN));
            Assert.AreEqual(PhenotypeVisualScale.Neutral, PhenotypeVisualScale.ForBodySize(float.PositiveInfinity));
            Assert.AreEqual(PhenotypeVisualScale.Minimum, PhenotypeVisualScale.ForBodySize(0.1f));
            Assert.AreEqual(PhenotypeVisualScale.Maximum, PhenotypeVisualScale.ForBodySize(8f));
            Assert.AreEqual(1.1f, PhenotypeVisualScale.ForBodySize(1.1f), 0.0001f);
        }

        [Test]
        public void CreatureFactory_HerbivoreAndPredatorHaveRequiredDistinctComponents()
        {
            var herbivore = CreaturePresentationFactory.CreateTemplate(CreatureRole.Herbivore);
            var predator = CreaturePresentationFactory.CreateTemplate(CreatureRole.Predator);
            try
            {
                Assert.IsTrue(CreaturePresentationFactory.HasRequiredComponents(herbivore), string.Join(",", CreaturePresentationFactory.MissingRequirements(herbivore)));
                Assert.IsTrue(CreaturePresentationFactory.HasRequiredComponents(predator), string.Join(",", CreaturePresentationFactory.MissingRequirements(predator)));
                Assert.AreEqual(CreatureRole.Herbivore, herbivore.GetComponent<CreatureIdentity>().Role);
                Assert.AreEqual(CreatureRole.Predator, predator.GetComponent<CreatureIdentity>().Role);
                Assert.AreNotEqual(
                    herbivore.GetComponent<CreaturePresentation>().BodyColor,
                    predator.GetComponent<CreaturePresentation>().BodyColor);
                Assert.IsNotNull(herbivore.GetComponent<CapsuleCollider>());
                Assert.IsNotNull(predator.GetComponent<CapsuleCollider>());
                Assert.IsNull(herbivore.GetComponent<MeshCollider>());
                Assert.IsNull(predator.GetComponent<MeshCollider>());
                Assert.IsNotNull(herbivore.transform.Find(PresentationPrimitives.VisualRootName));
                Assert.Greater(herbivore.transform.Find(PresentationPrimitives.VisualRootName).childCount, 0);
                Assert.IsEmpty(
                    herbivore.transform.Find(PresentationPrimitives.VisualRootName).GetComponentsInChildren<Collider>(true));
                var animators = herbivore.transform.Find(PresentationPrimitives.VisualRootName)
                    .GetComponentsInChildren<Animator>(true);
                for (var i = 0; i < animators.Length; i++)
                {
                    Assert.IsFalse(animators[i].applyRootMotion);
                }

                var imported = herbivore.transform.Find(
                    PresentationPrimitives.VisualRootName + "/" + ImportedVisualUtility.ImportedModelName);
                if (imported != null)
                {
                    var renderers = imported.GetComponentsInChildren<Renderer>(true);
                    for (var rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
                    {
                        var materials = renderers[rendererIndex].sharedMaterials;
                        for (var materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                        {
                            Assert.IsNotNull(materials[materialIndex]);
                            Assert.AreEqual("EvoLife/StylizedImported", materials[materialIndex].shader.name);
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(herbivore);
                Object.DestroyImmediate(predator);
            }
        }

        [Test]
        public void PhenotypeVisual_ScalesChildNotRoot()
        {
            var go = CreaturePresentationFactory.CreateTemplate(CreatureRole.Herbivore);
            try
            {
                var genome = go.GetComponent<CreatureGenome>();
                genome.Initialize(Genome.FromTraitValues((TraitId.BodySize, 3f)));
                var visual = go.GetComponent<PhenotypeVisual>();
                visual.Apply();

                Assert.AreEqual(PhenotypeVisualScale.Maximum, visual.AppliedScale, 0.0001f);
                Assert.AreEqual(Vector3.one, go.transform.localScale);
                Assert.AreEqual(
                    new Vector3(PhenotypeVisualScale.Maximum, PhenotypeVisualScale.Maximum, PhenotypeVisualScale.Maximum),
                    visual.VisualRoot.localScale);
                Assert.AreEqual(0.34f, go.GetComponent<CapsuleCollider>().radius, 0.0001f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void EventVisualAdapter_DoesNotMutateResources()
        {
            var root = new GameObject("EventVisualAdapterTest");
            var plantGo = new GameObject("Plant");
            try
            {
                var plant = plantGo.AddComponent<PlantResource>();
                plant.Configure(20f, 20f, 0f);
                var events = root.AddComponent<EnvironmentalEventManager>();
                var adapter = root.AddComponent<EnvironmentalEventVisualAdapter>();
                adapter.EnableEffects = false;
                adapter.Bind(events);
                adapter.RefreshVisuals();

                Assert.AreEqual(20f, plant.AvailableAmount, 0.0001f);
                Assert.IsFalse(plant.IsDepleted);
                Assert.AreEqual(1f, adapter.LastLushness, 0.0001f);
                Assert.IsFalse(adapter.WildfireVisible);
            }
            finally
            {
                Object.DestroyImmediate(plantGo);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EventVisualAdapter_WildfireActivatesMeshBeacons()
        {
            var root = new GameObject("WildfireVisual");
            try
            {
                var events = root.AddComponent<EnvironmentalEventManager>();
                var adapter = root.AddComponent<EnvironmentalEventVisualAdapter>();
                adapter.EnableEffects = true;
                adapter.Bind(events);
                Assert.AreEqual(EnvironmentalEventTriggerResult.Started, events.TryTrigger(EnvironmentalEventKind.Wildfire));
                adapter.RefreshVisuals();
                Assert.IsTrue(adapter.WildfireVisible);
                Assert.Greater(adapter.ActiveEffectCount, 0);
                Assert.IsNotNull(root.transform.Find("EventEffects/WildfireEffects/Beacons"));
                Assert.IsNotNull(root.transform.Find("EventEffects/WildfireEffects/Beacons/MeshBeacon_0/Cluster_0/FireBed"));
                Assert.IsNull(root.transform.Find("EventEffects/WildfireEffects/Beacons/MeshBeacon_0/FireColumn"));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PresentationComponents_TolerateMissingOptionalReferences()
        {
            var root = new GameObject("PresentationMissingRefs");
            try
            {
                var lighting = root.AddComponent<DayNightLightingPresenter>();
                Assert.DoesNotThrow(() => lighting.OnDayNightUpdated(null));
                Assert.DoesNotThrow(() => lighting.OnDayNightUpdated(new DayNightCycle()));

                var adapter = root.AddComponent<EnvironmentalEventVisualAdapter>();
                adapter.EnableEffects = false;
                Assert.DoesNotThrow(() => adapter.RefreshVisuals());

                var builder = root.AddComponent<PresentationWorldBuilder>();
                Assert.DoesNotThrow(() => builder.Build());

                var plant = root.AddComponent<PlantPresentation>();
                Assert.DoesNotThrow(() => plant.EnsureVisuals());
                Assert.DoesNotThrow(() => plant.ApplyDepletion());

                var water = root.AddComponent<WaterPresentation>();
                Assert.DoesNotThrow(() => water.EnsureVisuals());
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DemoBiomeLayout_KeepsSpecializedZonesFirst()
        {
            var zones = DemoBiomeLayout.CreateZones();
            Assert.Greater(zones.Count, 3);
            Assert.AreEqual(BiomeKind.Forest, zones[0].Kind);
            for (var i = 0; i < zones.Count; i++)
            {
                Assert.AreNotEqual(BiomeKind.Grassland, zones[i].Kind);
            }

            var map = new BiomeMap();
            map.ReplaceZones(zones);
            Assert.AreEqual(BiomeKind.Forest, map.ResolveKind(DemoBiomeLayout.ForestCenter));
            Assert.AreEqual(BiomeKind.Wetland, map.ResolveKind(DemoBiomeLayout.WetlandCenter));
            Assert.AreEqual(BiomeKind.Rocky, map.ResolveKind(DemoBiomeLayout.RockyCenter));
            Assert.AreEqual(BiomeKind.Grassland, map.ResolveKind(Vector3.zero));
        }

        [Test]
        public void DemoWorldDecor_BuildsValleyDetailsAndLimitsCollidersToObstacleProxies()
        {
            var root = new GameObject("DecorTest");
            try
            {
                DemoWorldDecor.Build(root.transform);

                Assert.IsNotNull(root.transform.Find("ForestDecor"));
                Assert.IsNotNull(root.transform.Find("WetlandDecor"));
                Assert.IsNotNull(root.transform.Find("RockyDecor"));
                Assert.IsNotNull(root.transform.Find("GrasslandDecor"));
                Assert.IsNotNull(root.transform.Find("MountainBasin"));
                Assert.IsNotNull(root.transform.Find("PresentationDetails"));
                Assert.Greater(root.GetComponentsInChildren<Renderer>(true).Length, 0);
                var proxyRoot = root.transform.Find("LandmarkObstacleProxies");
                var rockyRoot = root.transform.Find("RockyDecor");
                Assert.IsNotNull(proxyRoot);
                Assert.IsNotNull(rockyRoot.Find("TerracedStoneShelves"));
                Assert.IsNotNull(rockyRoot.Find("WeatheredStoneArch"));
                Assert.IsNotNull(rockyRoot.Find("RockyLandmarks"));
                Assert.GreaterOrEqual(rockyRoot.GetComponentsInChildren<Collider>(true).Length, 5,
                    "The rocky biome should contain several readable landmark obstacles.");
                var colliders = root.GetComponentsInChildren<Collider>(true);
                Assert.Greater(colliders.Length, 0);
                for (var i = 0; i < colliders.Length; i++)
                {
                    Assert.IsTrue(
                        colliders[i].transform.IsChildOf(proxyRoot) || colliders[i].transform.IsChildOf(rockyRoot),
                        "Only intentional landmark obstacles may have colliders.");
                }

                var childCount = root.transform.childCount;
                var rendererCount = root.GetComponentsInChildren<Renderer>(true).Length;
                DemoWorldDecor.Build(root.transform);
                Assert.AreEqual(childCount, root.transform.childCount);
                Assert.AreEqual(rendererCount, root.GetComponentsInChildren<Renderer>(true).Length);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
