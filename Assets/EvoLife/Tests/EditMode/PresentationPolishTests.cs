using System.Collections.Generic;
using System.IO;
using System.Linq;
using EvoLife.AI;
using EvoLife.Common;
using EvoLife.Environment;
using EvoLife.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EvoLife.Tests
{
    public sealed class PresentationPolishTests
    {
        [TestCase("Assets/EvoLife/Prefabs/Creatures/Herbivore.prefab")]
        [TestCase("Assets/EvoLife/Prefabs/Creatures/Predator.prefab")]
        public void CreaturePrefabsMatchRuntimeRequirements(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, path);
            Assert.That(CreaturePresentationFactory.MissingRequirements(prefab), Is.Empty);
        }

        [TestCase("Assets/EvoLife/Prefabs/Creatures/Herbivore.prefab")]
        [TestCase("Assets/EvoLife/Prefabs/Creatures/Predator.prefab")]
        public void CreaturePrefabsAdvertiseRevisionTwoObservationContractBeforeEnable(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var agent = prefab.GetComponent<EvoLifeCreatureAgent>();
            Assert.That(agent, Is.Not.Null, path);
            Assert.That(agent.ObservationSize, Is.EqualTo(CreatureObservationSchemaV3.Size), path);
            var brain = prefab.GetComponent<CreatureBrain>();
            Assert.That(brain, Is.Not.Null, path);
            var serializedBrain = new SerializedObject(brain);
            Assert.That(
                serializedBrain.FindProperty("observationSchemaVersion").intValue,
                Is.EqualTo(3),
                "CreatureBrain.Awake must bind the revision-2 source before Agent.OnEnable caches its sensor.");
        }

        [TestCase("Assets/EvoLife/Animations/Imported/Deer.controller")]
        [TestCase("Assets/EvoLife/Animations/Imported/Wolf.controller")]
        public void AnimalControllersExposeEveryPresentationState(string path)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            Assert.That(controller, Is.Not.Null, path);
            var parameters = new HashSet<string>(controller.parameters.Select(parameter => parameter.name));
            CollectionAssert.IsSubsetOf(
                new[] { "Speed", "LocomotionRate", "TurnRate", "Moving", "Intent", "Feeding", "Drinking", "Resting", "SleepPhase", "SleepMotionRate", "Fleeing", "Attack", "Hit", "Death" },
                parameters);
            var states = new HashSet<string>(controller.layers[0].stateMachine.states.Select(child => child.state.name));
            CollectionAssert.IsSubsetOf(
                new[] { "Locomotion", "Feeding", "Drinking", "LieDown", "SleepLoop", "Wake", "Attack", "Hit", "Death" },
                states);
        }

        [TestCase("Assets/EvoLife/Animations/Imported/Deer.controller")]
        [TestCase("Assets/EvoLife/Animations/Imported/Wolf.controller")]
        public void SleepingStateUsesDedicatedProneSequence(string path)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            var states = controller.layers[0].stateMachine.states
                .Select(child => child.state)
                .ToDictionary(state => state.name);
            Assert.That(states["LieDown"].motion, Is.Not.Null);
            Assert.That(states["SleepLoop"].motion, Is.Not.Null);
            Assert.That(states["Wake"].motion, Is.Not.Null);
            Assert.That(states["SleepLoop"].motion.name, Does.Contain("SleepLoop"));
            Assert.That(AnimationUtility.GetAnimationClipSettings((AnimationClip)states["SleepLoop"].motion).loopTime, Is.True);
            Assert.That(AnimationUtility.GetAnimationClipSettings((AnimationClip)states["LieDown"].motion).loopTime, Is.False);
            Assert.That(AnimationUtility.GetAnimationClipSettings((AnimationClip)states["Wake"].motion).loopTime, Is.False);
            Assert.That(states["Wake"].speedParameterActive, Is.True);
            Assert.That(states["Wake"].speedParameter, Is.EqualTo("SleepMotionRate"));
        }

        [TestCase("Assets/EvoLife/Animations/Imported/Deer.controller")]
        [TestCase("Assets/EvoLife/Animations/Imported/Wolf.controller")]
        public void SleepClipsPreserveRigScaleAndKeepAnimatorRootPlanted(string path)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            var states = controller.layers[0].stateMachine.states
                .Select(child => child.state)
                .ToDictionary(state => state.name);

            foreach (var stateName in new[] { "LieDown", "SleepLoop", "Wake" })
            {
                var clip = (AnimationClip)states[stateName].motion;
                var bindings = AnimationUtility.GetCurveBindings(clip);
                Assert.That(bindings.Any(binding => binding.propertyName.Contains("m_LocalScale")), Is.False,
                    $"{clip.name} must preserve authored scale.");
                Assert.That(bindings.Any(binding =>
                    string.IsNullOrEmpty(binding.path) || binding.path == "AnimalArmature"), Is.False,
                    $"{clip.name} must not animate the Animator/simulation root.");
            }

            var hold = (AnimationClip)states["SleepLoop"].motion;
            Assert.That(hold.length, Is.EqualTo(4f).Within(0.01f));
            var animatedHoldCurves = 0;
            foreach (var binding in AnimationUtility.GetCurveBindings(hold))
            {
                var keys = AnimationUtility.GetEditorCurve(hold, binding).keys;
                Assert.That(keys.Last().time, Is.LessThanOrEqualTo(hold.length + 0.001f),
                    $"{hold.name} curve {binding.path}/{binding.propertyName} extends past the loop duration.");
                var distinctValues = keys.Select(key => key.value).Distinct().Count();
                if (binding.path == "AnimalArmature/Body" && binding.propertyName == "m_LocalPosition.z")
                {
                    Assert.That(distinctValues, Is.GreaterThan(1), $"{hold.name} must retain its breathing motion.");
                    Assert.That(keys.Max(key => key.value) - keys.Min(key => key.value), Is.LessThanOrEqualTo(0.00008f),
                        $"{hold.name} breathing must remain subtle and cannot lift the animal off the ground.");
                    animatedHoldCurves++;
                }
                else
                {
                    Assert.That(distinctValues, Is.EqualTo(1),
                        $"{hold.name} planted curve {binding.path}/{binding.propertyName} must not drift.");
                }
            }
            Assert.That(animatedHoldCurves, Is.EqualTo(1));
        }

        [TestCase("Assets/EvoLife/Animations/Imported/Deer.controller")]
        [TestCase("Assets/EvoLife/Animations/Imported/Wolf.controller")]
        public void SleepClipsCarryTheIkFeetWithTheFoldedLegs(string path)
        {
            // Hooves and paws hang off IK targets parented to AnimalArmature rather than
            // off the leg chain, so a clip that only rotates the legs leaves the feet
            // planted in the standing pose and the skin stretches into spider legs. Every
            // sleep clip has to drive those four bones by position, not just rotation.
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            var states = controller.layers[0].stateMachine.states
                .Select(child => child.state)
                .ToDictionary(state => state.name);
            var footBones = new[]
            {
                "AnimalArmature/IKFrontLeg.L", "AnimalArmature/IKFrontLeg.R",
                "AnimalArmature/IKBackLeg.L", "AnimalArmature/IKBackLeg.R",
            };

            foreach (var stateName in new[] { "LieDown", "SleepLoop", "Wake" })
            {
                var clip = (AnimationClip)states[stateName].motion;
                var bindings = AnimationUtility.GetCurveBindings(clip);
                foreach (var footBone in footBones)
                {
                    Assert.That(
                        bindings.Any(binding =>
                            binding.path == footBone && binding.propertyName.StartsWith("m_LocalPosition")),
                        Is.True,
                        $"{clip.name} must move {footBone} so the foot follows its ankle.");
                }
            }
        }

        [TestCase(
            "Assets/EvoLife/Prefabs/Presentation/Imported/HerbivoreImported.prefab",
            "Assets/EvoLife/Animations/Imported/Deer_LieDown.anim")]
        [TestCase(
            "Assets/EvoLife/Prefabs/Presentation/Imported/PredatorImported.prefab",
            "Assets/EvoLife/Animations/Imported/Wolf_LieDown.anim")]
        public void SleepClipPositionsUseImportedRigUnits(string prefabPath, string clipPath)
        {
            // The bake works in the FBX's own space, but Unity imports these rigs mirrored
            // in X and at a hundredth of the file's units. LieDown opens on the standing
            // pose, so every first position key must equal that bone's own rest
            // localPosition; unconverted values would throw the IK feet metres away and
            // drag the leg mesh out with them.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            Assert.That(prefab, Is.Not.Null, prefabPath);
            Assert.That(clip, Is.Not.Null, clipPath);

            var instance = Object.Instantiate(prefab);
            try
            {
                var animator = instance.GetComponentInChildren<Animator>(true);
                Assert.That(animator, Is.Not.Null, $"{prefabPath} must carry an Animator.");
                var checkedCurves = 0;
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                {
                    if (!binding.propertyName.StartsWith("m_LocalPosition")) continue;
                    var bone = animator.transform.Find(binding.path);
                    Assert.That(bone, Is.Not.Null, $"{clip.name} targets missing bone {binding.path}.");
                    var rest = bone.localPosition;
                    var expected = binding.propertyName.EndsWith(".x") ? rest.x
                        : binding.propertyName.EndsWith(".y") ? rest.y
                        : rest.z;
                    var actual = AnimationUtility.GetEditorCurve(clip, binding).keys[0].value;
                    Assert.That(actual, Is.EqualTo(expected).Within(0.0005f),
                        $"{clip.name} {binding.path}/{binding.propertyName} must start from the rest pose.");
                    checkedCurves++;
                }

                Assert.That(checkedCurves, Is.EqualTo(15),
                    $"{clip.name} should position Body plus the four IK foot bones.");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [TestCase(
            "Assets/EvoLife/Prefabs/Presentation/Imported/HerbivoreImported.prefab",
            "Assets/EvoLife/Animations/Imported/Deer_LieDown.anim")]
        [TestCase(
            "Assets/EvoLife/Prefabs/Presentation/Imported/PredatorImported.prefab",
            "Assets/EvoLife/Animations/Imported/Wolf_LieDown.anim")]
        public void LieDownClipActuallySettlesTheTorsoOntoTheGround(string prefabPath, string clipPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            var instance = Object.Instantiate(prefab);
            try
            {
                var animator = instance.GetComponentInChildren<Animator>(true);
                var body = animator.transform.Find("AnimalArmature/Body");
                Assert.That(body, Is.Not.Null);

                clip.SampleAnimation(animator.gameObject, 0f);
                var awakeBodyY = body.position.y;
                clip.SampleAnimation(animator.gameObject, clip.length);
                var proneBodyY = body.position.y;

                Assert.That(awakeBodyY - proneBodyY, Is.GreaterThan(0.65f),
                    $"{clip.name} must lower the torso, not leave a folded animal suspended from its feet.");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void BehaviorTelemetrySeparatesRoleFailuresAndFailureReasons()
        {
            CreatureInteractionTelemetry.Reset();
            CreatureInteractionTelemetry.Record(
                CreatureRole.Herbivore,
                CreatureActionSchema.InteractionEat,
                false,
                false,
                InteractionFailureReason.NoTarget);
            CreatureInteractionTelemetry.Record(
                CreatureRole.Predator,
                CreatureActionSchema.InteractionAttack,
                false,
                false,
                InteractionFailureReason.OutOfRange);

            Assert.That(CreatureInteractionTelemetry.HerbivoreInteractionAttempts, Is.EqualTo(1));
            Assert.That(CreatureInteractionTelemetry.PredatorInteractionAttempts, Is.EqualTo(1));
            Assert.That(CreatureInteractionTelemetry.HerbivoreInteractionFailures, Is.EqualTo(1));
            Assert.That(CreatureInteractionTelemetry.PredatorInteractionFailures, Is.EqualTo(1));
            Assert.That(CreatureInteractionTelemetry.GetFailureCount(InteractionFailureReason.NoTarget), Is.EqualTo(1));
            Assert.That(CreatureInteractionTelemetry.GetFailureCount(InteractionFailureReason.OutOfRange), Is.EqualTo(1));
            CreatureInteractionTelemetry.Reset();
        }

        [TestCase("Assets/EvoLife/Animations/Imported/Deer.controller", 2.6f, 6.6f)]
        [TestCase("Assets/EvoLife/Animations/Imported/Wolf.controller", 2.3f, 5.8f)]
        public void LocomotionBlendUsesSpeciesStrideCalibration(
            string path,
            float expectedWalk,
            float expectedRun)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            var locomotion = controller.layers[0].stateMachine.states
                .Select(child => child.state)
                .Single(state => state.name == "Locomotion");
            Assert.That(locomotion.speedParameterActive, Is.True);
            Assert.That(locomotion.speedParameter, Is.EqualTo("LocomotionRate"));
            Assert.That(
                controller.parameters.Single(parameter => parameter.name == "LocomotionRate").defaultFloat,
                Is.EqualTo(1f));
            var blend = locomotion.motion as BlendTree;
            Assert.That(blend, Is.Not.Null);
            Assert.That(blend.children[1].threshold, Is.EqualTo(expectedWalk).Within(0.001f));
            Assert.That(blend.children[2].threshold, Is.EqualTo(expectedRun).Within(0.001f));
        }

        [TestCase("Assets/EvoLife/ThirdParty/Quaternius/UltimateAnimatedAnimalPack/FBX/Deer.fbx")]
        [TestCase("Assets/EvoLife/ThirdParty/Quaternius/UltimateAnimatedAnimalPack/FBX/Wolf.fbx")]
        public void ImportedDeathClipIsTerminalAndNonLooping(string path)
        {
            var deathClips = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .Where(clip => !clip.name.StartsWith("__preview__", System.StringComparison.Ordinal)
                    && clip.name.IndexOf("death", System.StringComparison.OrdinalIgnoreCase) >= 0)
                .ToArray();
            Assert.That(deathClips, Is.Not.Empty, path);
            Assert.That(
                deathClips.All(clip => !AnimationUtility.GetAnimationClipSettings(clip).loopTime),
                Is.True,
                path);
        }

        [TestCase("Assets/EvoLife/Prefabs/Creatures/Herbivore.prefab")]
        [TestCase("Assets/EvoLife/Prefabs/Creatures/Predator.prefab")]
        public void CreatureVisualsCastAndReceiveShadows(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var renderers = prefab.GetComponentsInChildren<Renderer>(true)
                .Where(renderer => renderer.gameObject.name != CreaturePresentation.ContactShadowName)
                .ToArray();
            Assert.That(renderers, Is.Not.Empty);
            Assert.That(renderers.All(renderer => renderer.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On), Is.True);
            Assert.That(renderers.All(renderer => renderer.receiveShadows), Is.True);
            var contact = prefab.transform.Find(CreaturePresentation.ContactShadowName);
            Assert.That(contact, Is.Not.Null, path);
            var contactRenderer = contact.GetComponent<Renderer>();
            Assert.That(contactRenderer.sharedMaterial.shader.name, Is.EqualTo("EvoLife/CreatureContactShadow"));
            Assert.That(
                contactRenderer.shadowCastingMode,
                Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
        }

        [TestCase("Assets/EvoLife/Shaders/EvoLifeStylizedColor.shader")]
        [TestCase("Assets/EvoLife/Shaders/EvoLifeStylizedImported.shader")]
        public void OpaquePresentationShadersDeclareShadowCasterPass(string path)
        {
            Assert.That(File.Exists(path), Is.True, path);
            Assert.That(File.ReadAllText(path), Does.Contain("Name \"ShadowCaster\""), path);
        }

        [TestCase("Assets/EvoLife/Shaders/EvoLifeStylizedColor.shader")]
        [TestCase("Assets/EvoLife/Shaders/EvoLifeStylizedImported.shader")]
        [TestCase("Assets/EvoLife/Shaders/EvoLifeStylizedWater.shader")]
        public void PresentationWorldShadersParticipateInDistanceFog(string path)
        {
            var source = File.ReadAllText(path);
            Assert.That(source, Does.Contain("#pragma multi_compile_fog"), path);
            Assert.That(source, Does.Contain("MixFog"), path);
        }

        [Test]
        public void AtmosphereProvidesProceduralSkyAndReadableDistanceHaze()
        {
            var host = new GameObject("atmosphere-test");
            var sunObject = new GameObject("sun-test");
            try
            {
                var sun = sunObject.AddComponent<Light>();
                sun.type = LightType.Directional;
                var atmosphere = host.AddComponent<PresentationAtmosphere>();
                atmosphere.BindSun(sun);
                atmosphere.OnDayNightUpdated(new FakeDayState(0.25f));
                Assert.That(atmosphere.IsConfigured, Is.True);
                Assert.That(atmosphere.SkyboxMaterial.shader.name, Is.EqualTo("EvoLife/ProceduralSky"));
                Assert.That(RenderSettings.fog, Is.True);
                Assert.That(RenderSettings.fogMode, Is.EqualTo(FogMode.Linear));
                Assert.That(RenderSettings.fogStartDistance, Is.GreaterThan(75f));
                Assert.That(RenderSettings.fogEndDistance, Is.GreaterThan(RenderSettings.fogStartDistance + 70f));
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(sunObject);
            }
        }

        [Test]
        public void DemoDirectionalLightUsesSoftPresentationShadows()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(
                    "Assets/EvoLife/Scenes/EvoLifeDemo.unity",
                    OpenSceneMode.Single);
                var sun = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<Light>(true))
                    .Single(light => light.type == LightType.Directional);
                Assert.That(sun.shadows, Is.EqualTo(LightShadows.Soft));
                Assert.That(sun.shadowStrength, Is.EqualTo(0.88f).Within(0.001f));
            }
            finally
            {
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        [Test]
        public void ReservationsRespectCapacityAndRelease()
        {
            var resource = new FakeResourceNode();
            var service = new ResourceReservationService();
            Assert.That(service.TryAcquire(resource, 1, 2, 5f, out var first), Is.True);
            Assert.That(service.TryAcquire(resource, 2, 2, 5f, out var second), Is.True);
            Assert.That(service.TryAcquire(resource, 3, 2, 5f, out _), Is.False);
            Assert.That(service.Occupancy01(resource, 2), Is.EqualTo(1f));
            service.Release(ref first);
            Assert.That(service.TryAcquire(resource, 3, 2, 5f, out var third), Is.True);
            service.Release(ref second);
            service.Release(ref third);
        }

        [Test]
        public void ActionExecutorPublishesResolvedInteractionAndArbitration()
        {
            var host = new GameObject("executor");
            try
            {
                var executor = host.AddComponent<PlanarMoveActionExecutor>();
                executor.BindInteractor(new SuccessfulInteractor());
                CreatureInteractionOutcome received = default;
                executor.InteractionResolved += outcome => received = outcome;
                executor.ApplyActions(new[] { 0.4f, -0.2f, 0.6f }, CreatureActionSchema.InteractionEat);
                Assert.That(received.Succeeded, Is.True);
                Assert.That(received.Interaction, Is.EqualTo(CreatureActionSchema.InteractionEat));
                Assert.That(executor.RawForward, Is.EqualTo(0.4f).Within(0.001f));
                Assert.That(executor.AppliedForward, Is.EqualTo(0.4f).Within(0.001f));
            }
            finally { Object.DestroyImmediate(host); }
        }

        sealed class FakeResourceNode : IResourceNode
        {
            public ResourceKind Kind => ResourceKind.Plant;
            public Vector3 Position => Vector3.zero;
            public float AvailableAmount => 100f;
            public float Capacity => 100f;
            public bool IsDepleted => false;
            public float TryConsume(float requestedAmount) => requestedAmount;
        }

        sealed class SuccessfulInteractor : ICreatureInteractor, ICreatureInteractionOutcomeSource
        {
            public CreatureInteractionOutcome LastOutcome { get; private set; }
            public bool TryEat()
            {
                LastOutcome = new CreatureInteractionOutcome(CreatureActionSchema.InteractionEat, true);
                return true;
            }
            public bool TryDrink() => false;
            public bool TryAttack() => false;
            public void SetResting() { }
            public void RequestReproduce() { }
        }

        sealed class FakeDayState : IReadOnlyDayNightState
        {
            public FakeDayState(float time) { NormalizedTimeOfDay = time; }
            public float NormalizedTimeOfDay { get; }
            public int DayNumber => 1;
            public float DayDurationSeconds => 120f;
            public bool IsDay => true;
            public bool IsNight => false;
            public DayNightPhase Phase => DayNightPhase.Day;
        }
    }
}
