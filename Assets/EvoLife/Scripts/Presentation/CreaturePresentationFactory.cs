using System;
using System.Collections.Generic;
using UnityEngine;
using EvoLife.AI;
using EvoLife.Common;
using EvoLife.Creatures;
using EvoLife.Genetics;
using EvoLife.Simulation;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Builds a complete demo creature template. Visuals live under a child named Visual;
    /// simulation and AI scripts stay on the stable root.
    /// </summary>
    public static class CreaturePresentationFactory
    {
        public static readonly Type[] RequiredRootComponents =
        {
            typeof(CreatureIdentity),
            typeof(CreatureVitals),
            typeof(CreatureGenome),
            typeof(CreatureCapabilityMotor),
            typeof(CreatureBrain),
            typeof(PlanarMoveActionExecutor),
            typeof(SocialGroupMember),
            typeof(EcologicalIntentController),
            typeof(CarcassEmitter),
            typeof(EvoLifeCreatureAgent),
            typeof(CreatureReproductionBridge),
            typeof(Collider),
            typeof(Rigidbody),
            typeof(CreaturePresentation),
            typeof(CarcassPresentationEmitter),
            typeof(PhenotypeVisual),
            typeof(JuvenileVisualGrowth),
            typeof(JuvenileParentFollowPresenter)
        };

        public static GameObject CreateTemplate(CreatureRole role, Transform parent = null)
        {
            var name = role == CreatureRole.Predator ? "Predator" : "Herbivore";
            var root = new GameObject(name);
            // Configure the observation contract before the first OnEnable. ML-Agents
            // caches its vector sensor during Agent.LazyInitialize and cannot safely
            // change a legacy sensor to the presentation contract afterwards.
            root.SetActive(false);
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }

            var identity = root.AddComponent<CreatureIdentity>();
            identity.Assign(new CreatureId(0), role == CreatureRole.Predator ? "predator" : "herbivore", role);
            root.AddComponent<CreatureVitals>();
            root.AddComponent<CreatureGenome>();
            root.AddComponent<CreatureCapabilityMotor>();
            root.AddComponent<PlanarMoveActionExecutor>();
            root.AddComponent<SocialGroupMember>();
            root.AddComponent<EcologicalIntentController>();
            root.AddComponent<CarcassEmitter>();
            var brain = root.AddComponent<CreatureBrain>();
            var agent = root.AddComponent<EvoLifeCreatureAgent>();
            brain.SetObservationSchemaVersion(CreatureObservationSchemaV4.Version);
            agent.SetObservationContractSize(CreatureObservationSchemaV4.Size);
            root.AddComponent<CreatureReproductionBridge>();

            SimulationLayers.Apply(root, SimulationLayers.Creature);
            var collider = root.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 0.45f, 0f);
            collider.radius = role == CreatureRole.Predator ? 0.38f : 0.34f;
            collider.height = role == CreatureRole.Predator ? 1.1f : 0.95f;
            collider.direction = 1;

            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.constraints = RigidbodyConstraints.FreezePositionY
                | RigidbodyConstraints.FreezeRotationX
                | RigidbodyConstraints.FreezeRotationZ;

            var presentation = root.AddComponent<CreaturePresentation>();
            presentation.EnsureVisuals();
            root.AddComponent<CarcassPresentationEmitter>();
            root.AddComponent<PhenotypeVisual>();
            root.AddComponent<JuvenileVisualGrowth>();
            root.AddComponent<JuvenileParentFollowPresenter>();
            root.SetActive(true);
            return root;
        }

        public static IReadOnlyList<string> MissingRequirements(GameObject instance)
        {
            var missing = new List<string>();
            if (instance == null)
            {
                missing.Add("GameObject");
                return missing;
            }

            for (var i = 0; i < RequiredRootComponents.Length; i++)
            {
                var type = RequiredRootComponents[i];
                if (instance.GetComponent(type) == null)
                {
                    missing.Add(type.Name);
                }
            }

            var identity = instance.GetComponent<CreatureIdentity>();
            if (identity == null)
            {
                return missing;
            }

            var presentation = instance.GetComponent<CreaturePresentation>();
            if (presentation != null && presentation.Role != identity.Role && presentation.HasVisuals)
            {
                missing.Add("CreaturePresentation.Role mismatch");
            }

            var meshCollider = instance.GetComponent<MeshCollider>();
            if (meshCollider != null)
            {
                missing.Add("unexpected MeshCollider on root");
            }

            return missing;
        }

        public static bool HasRequiredComponents(GameObject instance) =>
            MissingRequirements(instance).Count == 0;
    }
}
