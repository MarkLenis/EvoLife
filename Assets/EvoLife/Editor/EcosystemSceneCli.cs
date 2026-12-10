using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using EvoLife.Common;
using EvoLife.Environment;

namespace EvoLife.EditorTools
{
    /// <summary>
    /// Unity CLI entry points for ecosystem scene setup.
    /// Unity.exe -batchmode -nographics -projectPath . -executeMethod EvoLife.EditorTools.EcosystemSceneCli.ApplySceneSetup -quit
    /// </summary>
    public static class EcosystemSceneCli
    {
        const string DemoScenePath = "Assets/EvoLife/Scenes/EvoLifeDemo.unity";
        const string PlantPrefabPath = "Assets/EvoLife/Prefabs/Environment/Plant.prefab";
        const string WaterPrefabPath = "Assets/EvoLife/Prefabs/Environment/WaterSource.prefab";

        public static void ApplySceneSetup()
        {
            var previousSetup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
            EnsureLayers();
            ApplyPrefabLayer(PlantPrefabPath, SimulationLayers.ResourceNode);
            ApplyPrefabLayer(WaterPrefabPath, SimulationLayers.ResourceNode);

            var scene = EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
            var ground = GameObject.Find("GroundCollider");
            if (ground == null)
            {
                ground = new GameObject("GroundCollider");
                SceneManager.MoveGameObjectToScene(ground, scene);
            }

            SimulationLayers.Apply(ground, SimulationLayers.WorldStatic);
            var box = ground.GetComponent<BoxCollider>();
            if (box == null)
            {
                box = ground.AddComponent<BoxCollider>();
            }

            var diameter = EcosystemWorldLayout.PlayableRadius * 2f;
            box.size = new Vector3(diameter, 0.1f, diameter);
            box.center = Vector3.zero;
            ground.transform.position = new Vector3(0f, -0.08f, 0f);

            var demoRoot = EnsureChild(null, "EvoLifeDemo", true);
            var systems = EnsureChild(demoRoot.transform, "Systems", false).transform;
            var simulationSystems = GameObject.Find("SimulationSystems");
            if (simulationSystems != null)
            {
                simulationSystems.name = "Simulation";
                simulationSystems.transform.SetParent(systems, true);
            }
            var presentationSystems = GameObject.Find("PresentationSystems");
            if (presentationSystems != null)
            {
                presentationSystems.name = "Presentation";
                presentationSystems.transform.SetParent(systems, true);
            }
            var environmentSystems = GameObject.Find("Environment");
            if (environmentSystems != null)
            {
                environmentSystems.name = "Environment";
                environmentSystems.transform.SetParent(systems, true);
            }
            EnsureChild(systems, "AI", false);

            var world = EnsureChild(demoRoot.transform, "World", false).transform;
            var worldPresentation = GameObject.Find("WorldPresentation");
            if (worldPresentation != null)
            {
                worldPresentation.name = "Decor";
                worldPresentation.transform.SetParent(world, true);
            }
            ground.transform.SetParent(world, true);
            var runtime = EnsureChild(demoRoot.transform, "Runtime", false).transform;
            var legacyCreatures = GameObject.Find("RuntimeCreatures");
            var creaturesObject = legacyCreatures != null
                ? legacyCreatures
                : EnsureChild(runtime, "Creatures", false);
            creaturesObject.name = "Creatures";
            creaturesObject.transform.SetParent(runtime, true);
            var creatures = creaturesObject.transform;
            EnsureChild(creatures, "Herbivores", false);
            EnsureChild(creatures, "Predators", false);
            EnsureChild(runtime, "Resources", false);
            EnsureChild(runtime, "VFX", false);
            var cameraRoot = EnsureChild(demoRoot.transform, "Cameras", false).transform;
            var mainCamera = GameObject.Find("Main Camera");
            if (mainCamera != null) mainCamera.transform.SetParent(cameraRoot, true);
            ConfigurePresentationSun();
            var uiRoot = EnsureChild(demoRoot.transform, "UI", false).transform;
            var legacyUi = GameObject.Find("Agent10_UiCanvasHook");
            if (legacyUi != null)
            {
                legacyUi.name = "GameHud";
                legacyUi.transform.SetParent(uiRoot, true);
            }
            var legacyCamera = GameObject.Find("Agent10_CameraRigHook");
            if (legacyCamera != null)
            {
                legacyCamera.name = "CameraRig";
                legacyCamera.transform.SetParent(cameraRoot, true);
            }
            var anchors = GameObject.Find("PresentationAnchors");
            if (anchors != null) anchors.transform.SetParent(world, true);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("EcosystemSceneCli.ApplySceneSetup completed. PlayableRadius=" + EcosystemWorldLayout.PlayableRadius);
            }
            finally
            {
                if (previousSetup.Length > 0)
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                else
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        static void EnsureLayers()
        {
            EnsureLayer(SimulationLayers.CreatureName, SimulationLayers.CreatureFallback);
            EnsureLayer(SimulationLayers.ResourceNodeName, SimulationLayers.ResourceNodeFallback);
            EnsureLayer(SimulationLayers.WorldStaticName, SimulationLayers.WorldStaticFallback);
            EnsureLayer(SimulationLayers.DecorName, SimulationLayers.DecorFallback);
        }

        static void EnsureLayer(string name, int index)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            if (layers == null || index < 0 || index >= layers.arraySize)
            {
                Debug.LogWarning("Could not write layer " + name);
                return;
            }

            var slot = layers.GetArrayElementAtIndex(index);
            if (slot != null && slot.stringValue != name)
            {
                slot.stringValue = name;
                tagManager.ApplyModifiedProperties();
            }
        }

        static void ApplyPrefabLayer(string path, int layer)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                return;
            }

            SimulationLayers.Apply(prefab, layer);
            EditorUtility.SetDirty(prefab);
        }

        static GameObject EnsureChild(Transform parent, string name, bool allowRoot)
        {
            var existingTransform = parent != null ? parent.Find(name) : null;
            var existing = existingTransform != null ? existingTransform.gameObject : GameObject.Find(name);
            if (existing != null)
            {
                if (parent != null)
                {
                    existing.transform.SetParent(parent, true);
                }

                return existing;
            }

            var go = new GameObject(name);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            else if (!allowRoot)
            {
                Object.DestroyImmediate(go);
                return null;
            }
            return go;
        }

        static void ConfigurePresentationSun()
        {
            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (var i = 0; i < lights.Length; i++)
            {
                var light = lights[i];
                if (light == null || light.type != LightType.Directional) continue;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.88f;
                light.shadowBias = 0.035f;
                light.shadowNormalBias = 0.28f;
                light.shadowNearPlane = 0.12f;
                EditorUtility.SetDirty(light);
                return;
            }

            Debug.LogWarning("EvoLifeDemo has no directional presentation light to configure.");
        }
    }
}
