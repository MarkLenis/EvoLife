using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using EvoLife.Presentation;

namespace EvoLife.EditorTools
{
    /// <summary>
    /// Imports licensed presentation assets and generates EvoLife-owned prefab wrappers.
    /// Unity.exe -batchmode -nographics -projectPath . -executeMethod EvoLife.EditorTools.PresentationAssetCli.ApplyAssets -quit
    /// </summary>
    public static class PresentationAssetCli
    {
        const string Animals = "Assets/EvoLife/ThirdParty/Quaternius/UltimateAnimatedAnimalPack/FBX/";
        const string Nature = "Assets/EvoLife/ThirdParty/Quaternius/UltimateNaturePack/FBX/";
        const string Generated = "Assets/EvoLife/Prefabs/Presentation/Imported/";
        const string Controllers = "Assets/EvoLife/Animations/Imported/";
        const string StylizedMaterials = "Assets/EvoLife/Materials/Imported/";
        const string CatalogPath = "Assets/EvoLife/Resources/Presentation/EvoLifePresentationAssets.asset";

        [InitializeOnLoadMethod]
        static void QueueFirstImportInOpenEditor()
        {
            const string sessionKey = "EvoLife.PresentationAssets.Queued";
            if (Application.isBatchMode
                || SessionState.GetBool(sessionKey, false)
                || AssetDatabase.LoadAssetAtPath<PresentationAssetCatalog>(CatalogPath) != null)
            {
                return;
            }

            SessionState.SetBool(sessionKey, true);
            EditorApplication.delayCall += () =>
            {
                if (AssetDatabase.LoadAssetAtPath<PresentationAssetCatalog>(CatalogPath) == null)
                {
                    ApplyAssets();
                }
            };
        }

        public static void ApplyAssets()
        {
            EnsureFolder("Assets/EvoLife/Prefabs/Presentation/Imported");
            EnsureFolder("Assets/EvoLife/Animations/Imported");
            EnsureFolder("Assets/EvoLife/Materials/Imported");
            EnsureFolder("Assets/EvoLife/Resources/Presentation");
            EnsureContactShadowMaterial();
            EnsureSkyboxMaterial();

            ConfigureModel(Animals + "Deer.fbx", true);
            ConfigureModel(Animals + "Wolf.fbx", true);

            var natureFiles = new[]
            {
                "CommonTree_1.fbx",
                "CommonTree_3.fbx",
                "Willow_1.fbx",
                "Bush_1.fbx",
                "BushBerries_1.fbx",
                "Grass_Short.fbx",
                "Flowers.fbx",
                "Lilypad.fbx",
                "Plant_1.fbx",
                "Plant_3.fbx",
                "Rock_1.fbx",
                "Rock_2.fbx",
                "Rock_3.fbx",
                "Rock_5.fbx",
                "WoodLog_Moss.fbx",
            };
            for (var i = 0; i < natureFiles.Length; i++)
            {
                ConfigureModel(Nature + natureFiles[i], false);
            }

            const float deerWalkReference = 2.6f;
            const float deerRunReference = 6.6f;
            const float wolfWalkReference = 2.3f;
            const float wolfRunReference = 5.8f;
            var deerController = CreateController(
                Animals + "Deer.fbx", Controllers + "Deer.controller",
                deerWalkReference, deerRunReference);
            var wolfController = CreateController(
                Animals + "Wolf.fbx", Controllers + "Wolf.controller",
                wolfWalkReference, wolfRunReference);

            var herbivore = CreatePrefab(
                Animals + "Deer.fbx",
                Generated + "HerbivoreImported.prefab",
                1.45f,
                true,
                deerController,
                true,
                deerWalkReference,
                deerRunReference);
            var predator = CreatePrefab(
                Animals + "Wolf.fbx",
                Generated + "PredatorImported.prefab",
                1.05f,
                true,
                wolfController,
                true,
                wolfWalkReference,
                wolfRunReference);

            var commonTree1 = CreateNaturePrefab("CommonTree_1.fbx", 5.6f, true);
            var commonTree3 = CreateNaturePrefab("CommonTree_3.fbx", 4.8f, true);
            var willow = CreateNaturePrefab("Willow_1.fbx", 5.2f, true);
            var bush = CreateNaturePrefab("Bush_1.fbx", 0.85f, true);
            var berryBush = CreateNaturePrefab("BushBerries_1.fbx", 0.95f, true);
            var grass = CreateNaturePrefab("Grass_Short.fbx", 0.34f, false);
            var flowers = CreateNaturePrefab("Flowers.fbx", 0.42f, false);
            var lilypad = CreateNaturePrefab("Lilypad.fbx", 0.12f, false);
            var plant1 = CreateNaturePrefab("Plant_1.fbx", 0.8f, false);
            var plant3 = CreateNaturePrefab("Plant_3.fbx", 0.95f, false);
            var rock1 = CreateNaturePrefab("Rock_1.fbx", 0.75f, true);
            var rock2 = CreateNaturePrefab("Rock_2.fbx", 0.9f, true);
            var rock3 = CreateNaturePrefab("Rock_3.fbx", 0.7f, true);
            var rock5 = CreateNaturePrefab("Rock_5.fbx", 0.85f, true);
            var log = CreateNaturePrefab("WoodLog_Moss.fbx", 0.55f, true);

            WriteCatalog(
                herbivore,
                predator,
                new[] { commonTree1, commonTree3, willow },
                new[] { bush, berryBush, log },
                new[] { plant1, plant3, lilypad },
                new[] { rock1, rock2, rock3, rock5 },
                new[] { grass, flowers, bush });

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("PresentationAssetCli.ApplyAssets completed. Generated catalog: " + CatalogPath);
        }

        public static void CapturePreview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var herbivore = InstantiateGenerated("HerbivoreImported.prefab", new Vector3(-2.2f, 0f, 0f));
            var predator = InstantiateGenerated("PredatorImported.prefab", new Vector3(2.2f, 0f, 0f));
            herbivore.transform.rotation = Quaternion.Euler(0f, 20f, 0f);
            predator.transform.rotation = Quaternion.Euler(0f, -20f, 0f);

            InstantiateGenerated("CommonTree_1.prefab", new Vector3(-5f, 0f, -2.5f));
            InstantiateGenerated("Willow_1.prefab", new Vector3(5f, 0f, -2.5f));
            InstantiateGenerated("BushBerries_1.prefab", new Vector3(-3.8f, 0f, -0.2f));
            InstantiateGenerated("Flowers.prefab", new Vector3(-0.8f, 0f, -0.5f));
            InstantiateGenerated("Grass_Short.prefab", new Vector3(0.9f, 0f, -0.5f));
            InstantiateGenerated("Rock_3.prefab", new Vector3(3.8f, 0f, -0.2f));

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "PreviewGround";
            floor.transform.localScale = new Vector3(1.4f, 1f, 1f);
            var floorMaterial = new Material(Shader.Find("Standard"))
            {
                color = new Color(0.28f, 0.43f, 0.22f),
            };
            floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;

            var sun = new GameObject("PreviewSun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.color = new Color(1f, 0.92f, 0.78f);
            sun.transform.rotation = Quaternion.Euler(42f, -32f, 0f);

            var camera = new GameObject("PreviewCamera").AddComponent<Camera>();
            camera.transform.position = new Vector3(7.5f, 3.2f, 9f);
            camera.transform.rotation = Quaternion.LookRotation(
                new Vector3(0f, 1.1f, 0f) - camera.transform.position,
                Vector3.up);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.56f, 0.74f, 0.83f);
            camera.fieldOfView = 42f;

            var target = new RenderTexture(1280, 720, 24);
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
                image.Apply();
                var path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/EvoLifePresentationPreview.png"));
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, image.EncodeToPNG());
                Debug.Log("Presentation preview written to " + path);
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = null;
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(image);
                UnityEngine.Object.DestroyImmediate(floorMaterial);
            }
        }

        static GameObject InstantiateGenerated(string file, Vector3 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Generated + file);
            if (prefab == null)
            {
                throw new InvalidOperationException("Missing generated preview prefab " + file);
            }

            var instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            instance.transform.position = position;
            return instance;
        }

        static GameObject CreateNaturePrefab(string file, float height, bool castShadows)
        {
            var name = file.Substring(0, file.Length - ".fbx".Length);
            return CreatePrefab(
                Nature + file,
                Generated + name + ".prefab",
                height,
                false,
                null,
                castShadows);
        }

        static void ConfigureModel(string path, bool animated)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                throw new InvalidOperationException("Missing model importer for " + path);
            }

            importer.animationType = animated
                ? ModelImporterAnimationType.Generic
                : ModelImporterAnimationType.None;
            importer.importAnimation = animated;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.optimizeMeshPolygons = true;
            importer.optimizeMeshVertices = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;

            if (animated)
            {
                var clips = importer.clipAnimations;
                if (clips == null || clips.Length == 0)
                {
                    clips = importer.defaultClipAnimations;
                }

                for (var i = 0; i < clips.Length; i++)
                {
                    var normalized = clips[i].name.ToLowerInvariant();
                    var terminalOrReaction = normalized.Contains("death")
                        || normalized.Contains("die")
                        || normalized.Contains("attack")
                        || normalized.Contains("hit");
                    clips[i].loopTime = !terminalOrReaction && (normalized.Contains("idle")
                        || normalized.Contains("walk")
                        || normalized.Contains("run")
                        || normalized.Contains("gallop")
                        || normalized.Contains("eat")
                        || normalized.Contains("head_low"));
                    clips[i].loopPose = clips[i].loopTime;
                    clips[i].lockRootPositionXZ = true;
                    clips[i].lockRootHeightY = true;
                    clips[i].lockRootRotation = true;
                    clips[i].keepOriginalPositionXZ = true;
                    clips[i].keepOriginalPositionY = true;
                    clips[i].keepOriginalOrientation = true;
                }

                importer.clipAnimations = clips;
            }

            importer.SaveAndReimport();
            EnableMaterialInstancing(path);
        }

        static void EnableMaterialInstancing(string modelPath)
        {
            var materials = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Material>();
            foreach (var material in materials)
            {
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
            }
        }

        static RuntimeAnimatorController CreateController(
            string modelPath,
            string outputPath,
            float walkReferenceSpeed,
            float runReferenceSpeed)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(modelPath)
                .OfType<AnimationClip>()
                .Where(clip => !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                .ToArray();
            if (clips.Length == 0)
            {
                Debug.LogWarning("No animation clips found in " + modelPath);
                return null;
            }

            var idle = FindClip(clips, "idle") ?? clips[0];
            var walk = FindClip(clips, "walk") ?? idle;
            var run = FindClip(clips, "run", "gallop", "sprint") ?? walk;
            var attack = FindClip(clips, "attack", "bite") ?? run;
            var death = FindClip(clips, "death", "die") ?? idle;
            var feed = FindClip(clips, "eating", "eat") ?? FindClip(clips, "head_low") ?? idle;
            var drink = FindClip(clips, "head_low", "headlow") ?? feed;
            var hit = FindClip(clips, "hitreact", "hit") ?? idle;
            var species = Path.GetFileNameWithoutExtension(modelPath);
            var sleepClips = CreateSleepClips(species);

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(outputPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(outputPath);
            }
            else
            {
                ResetController(controller);
            }

            controller.AddParameter("Activity", AnimatorControllerParameterType.Int);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "LocomotionRate",
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1f,
            });
            controller.AddParameter("TurnRate", AnimatorControllerParameterType.Float);
            controller.AddParameter("Moving", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Intent", AnimatorControllerParameterType.Int);
            controller.AddParameter("Feeding", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Drinking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Resting", AnimatorControllerParameterType.Bool);
            controller.AddParameter("SleepPhase", AnimatorControllerParameterType.Int);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "SleepMotionRate",
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1f,
            });
            controller.AddParameter("Fleeing", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);
            var stateMachine = controller.layers[0].stateMachine;
            var locomotionBlend = new BlendTree
            {
                name = "LocomotionBlend",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(locomotionBlend, controller);
            locomotionBlend.AddChild(idle, 0f);
            locomotionBlend.AddChild(walk, walkReferenceSpeed);
            locomotionBlend.AddChild(run, runReferenceSpeed);
            var locomotionState = AddState(stateMachine, "Locomotion", locomotionBlend);
            locomotionState.speedParameterActive = true;
            locomotionState.speedParameter = "LocomotionRate";
            var feedingState = AddState(stateMachine, "Feeding", feed);
            var drinkingState = AddState(stateMachine, "Drinking", drink);
            var lieDownState = AddState(stateMachine, "LieDown", sleepClips.LieDown);
            var sleepingState = AddState(stateMachine, "SleepLoop", sleepClips.SleepLoop);
            var wakingState = AddState(stateMachine, "Wake", sleepClips.Wake);
            wakingState.speedParameterActive = true;
            wakingState.speedParameter = "SleepMotionRate";
            var attackState = AddState(stateMachine, "Attack", attack);
            var hitState = AddState(stateMachine, "Hit", hit);
            var deathState = AddState(stateMachine, "Death", death);
            deathState.speed = 0.9f;
            stateMachine.defaultState = locomotionState;
            AddTriggerTransition(stateMachine, deathState, "Death", false);
            AddTriggerTransition(stateMachine, attackState, "Attack", true);
            AddTriggerTransition(stateMachine, hitState, "Hit", true);
            AddBoolState(stateMachine, locomotionState, feedingState, "Feeding");
            AddBoolState(stateMachine, locomotionState, drinkingState, "Drinking");
            AddIntState(stateMachine, lieDownState, "SleepPhase", (int)EvoLife.Common.SleepPhase.LyingDown, 0.12f);
            AddIntState(stateMachine, sleepingState, "SleepPhase", (int)EvoLife.Common.SleepPhase.Sleeping, 0.10f);
            AddIntState(stateMachine, wakingState, "SleepPhase", (int)EvoLife.Common.SleepPhase.Waking, 0.08f);
            var wakeExit = wakingState.AddTransition(locomotionState);
            wakeExit.hasExitTime = false;
            wakeExit.duration = 0.12f;
            wakeExit.AddCondition(AnimatorConditionMode.Equals, (int)EvoLife.Common.SleepPhase.Awake, "SleepPhase");
            EditorUtility.SetDirty(controller);

            Debug.Log(
                "Animation mapping for " + modelPath
                + ": idle=" + idle.name
                + ", walk=" + walk.name
                + ", run=" + run.name
                + ", attack=" + attack.name
                + ", feed=" + feed.name
                + ", drink=" + drink.name
                + ", sleep=" + sleepClips.SleepLoop.name
                + ", hit=" + hit.name
                + ", death=" + death.name);
            return controller;
        }

        readonly struct SleepClipSet
        {
            public SleepClipSet(AnimationClip lieDown, AnimationClip sleepLoop, AnimationClip wake)
            {
                LieDown = lieDown;
                SleepLoop = sleepLoop;
                Wake = wake;
            }

            public AnimationClip LieDown { get; }
            public AnimationClip SleepLoop { get; }
            public AnimationClip Wake { get; }
        }

        static SleepClipSet CreateSleepClips(string species)
        {
            // The prone clips are baked offline by Tools/SleepClipBake/Bake-SleepClips.ps1,
            // which retargets an authored quadruped sleep action onto these rigs. It has to
            // run outside Unity because the pose needs the four IK foot bones driven by
            // position as well as rotation: they hang off the armature root rather than the
            // leg chain, so rotation curves alone leave the hooves planted in the standing
            // pose while the legs fold away from them. Regenerating them here would undo
            // that, so this only loads what the baker produced.
            var lieDown = LoadSleepClip(species + "_LieDown");
            var sleepLoop = LoadSleepClip(species + "_SleepLoop");
            var wake = LoadSleepClip(species + "_Wake");
            return new SleepClipSet(lieDown, sleepLoop, wake);
        }

        static AnimationClip LoadSleepClip(string clipName)
        {
            var path = Controllers + clipName + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                throw new InvalidOperationException(
                    "Missing baked sleep clip " + path
                    + ". Run Tools/SleepClipBake/Bake-SleepClips.ps1 before generating presentation assets.");
            }

            return clip;
        }

        static void ResetController(AnimatorController controller)
        {
            for (var i = controller.parameters.Length - 1; i >= 0; i--)
            {
                controller.RemoveParameter(i);
            }

            var stateMachine = controller.layers[0].stateMachine;
            var transitions = stateMachine.anyStateTransitions;
            for (var i = transitions.Length - 1; i >= 0; i--)
            {
                stateMachine.RemoveAnyStateTransition(transitions[i]);
            }

            var states = stateMachine.states;
            for (var i = states.Length - 1; i >= 0; i--)
            {
                stateMachine.RemoveState(states[i].state);
            }
        }

        static AnimationClip FindClip(AnimationClip[] clips, params string[] terms)
        {
            // Prefer an exact take name. A substring-only lookup can select
            // Idle_2_HeadLow for "idle" before it ever reaches the actual Idle take.
            for (var i = 0; i < terms.Length; i++)
            {
                var term = NormalizeClipName(terms[i]);
                var exact = clips.FirstOrDefault(
                    clip => string.Equals(
                        NormalizeClipName(ClipTakeName(clip.name)),
                        term,
                        StringComparison.OrdinalIgnoreCase));
                if (exact != null) return exact;
            }

            for (var i = 0; i < terms.Length; i++)
            {
                var term = terms[i];
                var match = clips.FirstOrDefault(
                    clip => clip.name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0);
                if (match != null)
                {
                    return match;
                }
            }

            return null;
        }

        static string ClipTakeName(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return string.Empty;
            var separator = clipName.LastIndexOf('|');
            return separator >= 0 && separator + 1 < clipName.Length
                ? clipName.Substring(separator + 1)
                : clipName;
        }

        static string NormalizeClipName(string value) => (value ?? string.Empty)
            .Replace("_", string.Empty)
            .Replace(" ", string.Empty);

        static AnimatorState AddState(AnimatorStateMachine stateMachine, string name, Motion motion)
        {
            var state = stateMachine.AddState(name);
            state.motion = motion;
            state.writeDefaultValues = false;
            return state;
        }

        static void AddActivityTransition(AnimatorStateMachine stateMachine, AnimatorState state, int value)
        {
            var transition = stateMachine.AddAnyStateTransition(state);
            transition.hasExitTime = false;
            transition.duration = 0.12f;
            transition.canTransitionToSelf = false;
            transition.AddCondition(AnimatorConditionMode.Equals, value, "Activity");
        }

        static void EnsureContactShadowMaterial()
        {
            const string path = "Assets/EvoLife/Resources/Presentation/CreatureContactShadow.mat";
            var shader = Shader.Find("EvoLife/CreatureContactShadow");
            if (shader == null) throw new InvalidOperationException("Missing EvoLife/CreatureContactShadow shader.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = "CreatureContactShadow" };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetColor("_Color", new Color(0.025f, 0.03f, 0.025f, 0.34f));
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
        }

        static void EnsureSkyboxMaterial()
        {
            const string path = "Assets/EvoLife/Resources/Presentation/EvoLifeSkybox.mat";
            var shader = Shader.Find("EvoLife/ProceduralSky");
            if (shader == null) throw new InvalidOperationException("Missing EvoLife/ProceduralSky shader.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = "EvoLifeSkybox" };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetColor("_TopColor", new Color(0.34f, 0.64f, 0.88f));
            material.SetColor("_HorizonColor", new Color(0.60f, 0.73f, 0.78f));
            material.SetColor("_GroundColor", new Color(0.16f, 0.20f, 0.17f));
            material.SetColor("_SunColor", new Color(1f, 0.88f, 0.58f));
            material.SetColor("_CloudColor", new Color(0.91f, 0.94f, 0.95f));
            material.SetFloat("_CloudStrength", 0.20f);
            material.SetFloat("_StarStrength", 0f);
            material.SetFloat("_Exposure", 1.08f);
            EditorUtility.SetDirty(material);
        }

        static void AddBoolState(
            AnimatorStateMachine stateMachine,
            AnimatorState locomotion,
            AnimatorState state,
            string parameter,
            float enterDuration = 0.14f,
            float exitDuration = 0.16f)
        {
            var enter = stateMachine.AddAnyStateTransition(state);
            enter.hasExitTime = false;
            enter.duration = enterDuration;
            enter.canTransitionToSelf = false;
            enter.AddCondition(AnimatorConditionMode.If, 0f, parameter);
            var exit = state.AddTransition(locomotion);
            exit.hasExitTime = false;
            exit.duration = exitDuration;
            exit.AddCondition(AnimatorConditionMode.IfNot, 0f, parameter);
        }

        static void AddIntState(
            AnimatorStateMachine stateMachine,
            AnimatorState state,
            string parameter,
            int value,
            float duration)
        {
            var enter = stateMachine.AddAnyStateTransition(state);
            enter.hasExitTime = false;
            enter.duration = duration;
            enter.canTransitionToSelf = false;
            enter.AddCondition(AnimatorConditionMode.Equals, value, parameter);
        }

        static void AddTriggerTransition(
            AnimatorStateMachine stateMachine,
            AnimatorState state,
            string parameter,
            bool returnToLocomotion)
        {
            var enter = stateMachine.AddAnyStateTransition(state);
            enter.hasExitTime = false;
            enter.duration = 0.08f;
            enter.canTransitionToSelf = false;
            enter.AddCondition(AnimatorConditionMode.If, 0f, parameter);
            if (!returnToLocomotion) return;
            var locomotion = stateMachine.states
                .Select(child => child.state)
                .FirstOrDefault(candidate => candidate.name == "Locomotion");
            if (locomotion == null) return;
            var exit = state.AddTransition(locomotion);
            exit.hasExitTime = true;
            exit.exitTime = 0.9f;
            exit.duration = 0.12f;
        }

        static GameObject CreatePrefab(
            string sourcePath,
            string outputPath,
            float targetHeight,
            bool animated,
            RuntimeAnimatorController controller,
            bool castShadows,
            float walkReferenceSpeed = 2.5f,
            float runReferenceSpeed = 6.2f)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (source == null)
            {
                throw new InvalidOperationException("Could not load model at " + sourcePath);
            }

            var root = new GameObject(source.name + "_EvoLife");
            try
            {
                var model = PrefabUtility.InstantiatePrefab(source) as GameObject;
                if (model == null)
                {
                    throw new InvalidOperationException("Could not instantiate model at " + sourcePath);
                }

                model.transform.SetParent(root.transform, false);
                RemovePhysics(model);
                NormalizeModel(model.transform, targetHeight);
                ConfigureRenderers(model, castShadows, source.name);

                if (animated)
                {
                    var animator = model.GetComponentInChildren<Animator>(true);
                    if (animator == null)
                    {
                        animator = model.AddComponent<Animator>();
                    }

                    animator.runtimeAnimatorController = controller;
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.CullCompletely;
                    root.AddComponent<CreatureAnimationPresenter>().Configure(
                        animator,
                        walkReferenceSpeed,
                        runReferenceSpeed);
                }

                ValidateVisualRoot(root, outputPath);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, outputPath);
                if (prefab == null)
                {
                    throw new InvalidOperationException("Failed to save generated prefab " + outputPath);
                }

                return prefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static void RemovePhysics(GameObject root)
        {
            var colliders = root.GetComponentsInChildren<Collider>(true);
            for (var i = 0; i < colliders.Length; i++)
            {
                UnityEngine.Object.DestroyImmediate(colliders[i]);
            }

            var rigidbodies = root.GetComponentsInChildren<Rigidbody>(true);
            for (var i = 0; i < rigidbodies.Length; i++)
            {
                UnityEngine.Object.DestroyImmediate(rigidbodies[i]);
            }
        }

        static void NormalizeModel(Transform model, float targetHeight)
        {
            if (!IsFinite(targetHeight) || targetHeight <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(targetHeight), targetHeight, "Target height must be finite and positive.");
            }

            var bounds = CalculateBounds(model);
            if (!IsFinite(bounds) || bounds.size.y <= 0.001f)
            {
                throw new InvalidOperationException("Imported model has invalid bounds: " + model.name);
            }

            var height = bounds.size.y;
            model.localScale *= targetHeight / height;
            bounds = CalculateBounds(model);
            if (!IsFinite(bounds))
            {
                throw new InvalidOperationException("Normalized model has invalid bounds: " + model.name);
            }

            model.position += new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
        }

        static Bounds CalculateBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                throw new InvalidOperationException("Imported model has no renderers: " + root.name);
            }

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }

        static void ValidateVisualRoot(GameObject root, string outputPath)
        {
            if (root.GetComponentsInChildren<Collider>(true).Length != 0)
            {
                throw new InvalidOperationException("Generated visual contains a Collider: " + outputPath);
            }

            if (root.GetComponentsInChildren<Rigidbody>(true).Length != 0)
            {
                throw new InvalidOperationException("Generated visual contains a Rigidbody: " + outputPath);
            }

            if (!IsFinite(CalculateBounds(root.transform)))
            {
                throw new InvalidOperationException("Generated visual contains invalid renderer bounds: " + outputPath);
            }
        }

        static bool IsFinite(Bounds bounds)
        {
            return IsFinite(bounds.center.x)
                && IsFinite(bounds.center.y)
                && IsFinite(bounds.center.z)
                && IsFinite(bounds.size.x)
                && IsFinite(bounds.size.y)
                && IsFinite(bounds.size.z);
        }

        static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        static void ConfigureRenderers(GameObject root, bool castShadows, string modelName)
        {
            var materialVariants = new Dictionary<Material, Material>();
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (var i = 0; i < renderers.Length; i++)
            {
                renderers[i].shadowCastingMode = castShadows
                    ? ShadowCastingMode.On
                    : ShadowCastingMode.Off;
                renderers[i].receiveShadows = true;
                renderers[i].lightProbeUsage = LightProbeUsage.Off;
                var materials = renderers[i].sharedMaterials;
                for (var materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                {
                    var source = materials[materialIndex];
                    if (source == null)
                    {
                        continue;
                    }

                    if (!materialVariants.TryGetValue(source, out var variant))
                    {
                        variant = CreateStylizedMaterial(
                            modelName,
                            materialVariants.Count,
                            source);
                        materialVariants.Add(source, variant);
                    }

                    materials[materialIndex] = variant;
                }

                renderers[i].sharedMaterials = materials;
            }
        }

        static Material CreateStylizedMaterial(string modelName, int index, Material source)
        {
            var shader = Shader.Find("EvoLife/StylizedImported")
                ?? Shader.Find("EvoLife/StylizedColor")
                ?? Shader.Find("Unlit/Color");
            if (shader == null)
            {
                throw new InvalidOperationException("Could not find an EvoLife-compatible unlit shader.");
            }

            var sourceColor = Color.white;
            if (source.HasProperty("_Color"))
            {
                sourceColor = source.GetColor("_Color");
            }
            else if (source.HasProperty("_BaseColor"))
            {
                sourceColor = source.GetColor("_BaseColor");
            }
            sourceColor = new Color(
                Mathf.Sqrt(Mathf.Clamp01(sourceColor.r)),
                Mathf.Sqrt(Mathf.Clamp01(sourceColor.g)),
                Mathf.Sqrt(Mathf.Clamp01(sourceColor.b)),
                sourceColor.a);

            var safeModel = SanitizeFileName(modelName);
            var safeMaterial = SanitizeFileName(source.name);
            var path = StylizedMaterials
                + safeModel
                + "_"
                + index.ToString("D2")
                + "_"
                + safeMaterial
                + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            material.name = safeModel + "_" + safeMaterial;
            material.enableInstancing = true;
            material.SetColor("_Color", sourceColor);
            EditorUtility.SetDirty(material);
            return material;
        }

        static string SanitizeFileName(string value)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var characters = value.ToCharArray();
            for (var i = 0; i < characters.Length; i++)
            {
                if (invalid.Contains(characters[i]))
                {
                    characters[i] = '_';
                }
            }

            return new string(characters);
        }

        static void WriteCatalog(
            GameObject herbivore,
            GameObject predator,
            GameObject[] forestTrees,
            GameObject[] forestUnderstory,
            GameObject[] wetlandPlants,
            GameObject[] rocks,
            GameObject[] grasslandPlants)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<PresentationAssetCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<PresentationAssetCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            var serialized = new SerializedObject(catalog);
            serialized.FindProperty("herbivore").objectReferenceValue = herbivore;
            serialized.FindProperty("predator").objectReferenceValue = predator;
            SetArray(serialized.FindProperty("forestTrees"), forestTrees);
            SetArray(serialized.FindProperty("forestUnderstory"), forestUnderstory);
            SetArray(serialized.FindProperty("wetlandPlants"), wetlandPlants);
            SetArray(serialized.FindProperty("rocks"), rocks);
            SetArray(serialized.FindProperty("grasslandPlants"), grasslandPlants);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
        }

        static void SetArray(SerializedProperty property, GameObject[] values)
        {
            property.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        static void EnsureFolder(string path)
        {
            var parts = path.Split('/');
            var current = parts[0];
            for (var i = 1; i < parts.Length; i++)
            {
                var next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
