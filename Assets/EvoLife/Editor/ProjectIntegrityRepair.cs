using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using EvoLife.Common;
using EvoLife.AI;
using EvoLife.Presentation;
using Unity.InferenceEngine;

namespace EvoLife.EditorTools
{
    public static class ProjectIntegrityRepair
    {
        [MenuItem("EvoLife/Presentation/Repair Tracked Assets")]
        public static void RepairTrackedAssets()
        {
            PresentationAssetCli.ApplyAssets();
            UrpSetupCli.Apply();
            RebuildPolicyCatalog();
            RebuildCanonicalPrefabs();
            var prefabChanges = RepairPrefabs();
            var sceneChanges = RepairScenes();
            EcosystemSceneCli.ApplySceneSetup();
            AssetDatabase.SaveAssets();
            Debug.Log($"EvoLife integrity repair removed {prefabChanges} prefab and {sceneChanges} scene missing-script references.");
        }

        public static void RepairTrackedAssetsBatch() => RepairTrackedAssets();

        static void RebuildPolicyCatalog()
        {
            const string catalogPath = "Assets/EvoLife/Resources/Presentation/PresentationPolicyCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<PresentationPolicyCatalog>(catalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<PresentationPolicyCatalog>();
                AssetDatabase.CreateAsset(catalog, catalogPath);
            }
            var herbivore = AssetDatabase.LoadAssetAtPath<ModelAsset>(
                "Assets/EvoLife/Resources/Presentation/Models/EvoLifeHerbivore.onnx");
            var predator = AssetDatabase.LoadAssetAtPath<ModelAsset>(
                "Assets/EvoLife/Resources/Presentation/Models/EvoLifePredator.onnx");
            catalog.ConfigurePresentationModels(
                herbivore,
                predator,
                "evolife_v3_spacing_stage5_experimental",
                0,
                "d48a773f5fcac37acfd36d00bed6736c135ad12600effec3c8cd120914627fbb",
                "925f37ff35f12c589edeeb9cc9b70c9d5fde6bf911084b50bff0c9d9fbfc1bf9");
            // These retained models were trained before local-space group/goal
            // semantics. They are valid fine-tuning initializers, not shippable r2
            // inference models; repair must never relabel them as compatible.
            catalog.MarkModelsAsLegacyInitializer(1, "v3r1-world-goal-group");
            EditorUtility.SetDirty(catalog);
        }

        static void RebuildCanonicalPrefabs()
        {
            SaveFactoryPrefab(
                CreaturePresentationFactory.CreateTemplate(CreatureRole.Herbivore),
                "Assets/EvoLife/Prefabs/Creatures/Herbivore.prefab");
            SaveFactoryPrefab(
                CreaturePresentationFactory.CreateTemplate(CreatureRole.Predator),
                "Assets/EvoLife/Prefabs/Creatures/Predator.prefab");
            SaveFactoryPrefab(
                ResourcePresentationFactory.CreatePlantTemplate(),
                "Assets/EvoLife/Prefabs/Environment/Plant.prefab");
            SaveFactoryPrefab(
                ResourcePresentationFactory.CreateWaterTemplate(),
                "Assets/EvoLife/Prefabs/Environment/WaterSource.prefab");
        }

        static void SaveFactoryPrefab(GameObject instance, string path)
        {
            try
            {
                if (instance == null) throw new System.InvalidOperationException("Factory returned null for " + path);
                if (PrefabUtility.SaveAsPrefabAsset(instance, path) == null)
                    throw new System.InvalidOperationException("Could not save canonical prefab " + path);
            }
            finally
            {
                if (instance != null) Object.DestroyImmediate(instance);
            }
        }

        static int RepairPrefabs()
        {
            var removed = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/EvoLife/Prefabs" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var count = RemoveMissing(root);
                    if (count <= 0) continue;
                    removed += count;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            return removed;
        }

        static int RepairScenes()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var removed = 0;
            try
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/EvoLife/Scenes" }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    var count = 0;
                    foreach (var root in scene.GetRootGameObjects()) count += RemoveMissing(root);
                    if (count <= 0) continue;
                    removed += count;
                    EditorSceneManager.SaveScene(scene);
                }
            }
            finally
            {
                if (setup.Length > 0)
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
                else
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            return removed;
        }

        static int RemoveMissing(GameObject root)
        {
            var count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(root);
            if (count > 0) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(root);
            foreach (Transform child in root.transform) count += RemoveMissing(child.gameObject);
            return count;
        }
    }
}
