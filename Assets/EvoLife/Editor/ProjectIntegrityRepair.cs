using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EvoLife.EditorTools
{
    public static class ProjectIntegrityRepair
    {
        [MenuItem("EvoLife/Presentation/Repair Tracked Assets")]
        public static void RepairTrackedAssets()
        {
            var prefabChanges = RepairPrefabs();
            var sceneChanges = RepairScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"EvoLife integrity repair removed {prefabChanges} prefab and {sceneChanges} scene missing-script references.");
        }

        public static void RepairTrackedAssetsBatch() => RepairTrackedAssets();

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
                    var scene = EditorSceneManager.OpenScene(path, UnityEngine.SceneManagement.OpenSceneMode.Single);
                    var count = 0;
                    foreach (var root in scene.GetRootGameObjects()) count += RemoveMissing(root);
                    if (count <= 0) continue;
                    removed += count;
                    EditorSceneManager.SaveScene(scene);
                }
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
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
