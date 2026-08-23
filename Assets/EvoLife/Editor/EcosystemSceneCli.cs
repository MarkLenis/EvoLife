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

            EnsureChild(null, "RuntimeCreatures", true);
            var creatures = GameObject.Find("RuntimeCreatures").transform;
            EnsureChild(creatures, "Herbivores", false);
            EnsureChild(creatures, "Predators", false);
            EnsureChild(null, "PresentationAnchors", true);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("EcosystemSceneCli.ApplySceneSetup completed. PlayableRadius=" + EcosystemWorldLayout.PlayableRadius);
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

        static void EnsureChild(Transform parent, string name, bool allowRoot)
        {
            var existing = GameObject.Find(name);
            if (existing != null)
            {
                if (parent != null)
                {
                    existing.transform.SetParent(parent, true);
                }

                return;
            }

            var go = new GameObject(name);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            else if (!allowRoot)
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
