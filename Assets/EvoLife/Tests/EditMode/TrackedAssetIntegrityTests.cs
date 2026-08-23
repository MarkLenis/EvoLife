using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EvoLife.Tests
{
    public sealed class TrackedAssetIntegrityTests
    {
        [Test]
        public void TrackedPrefabsContainNoMissingScripts()
        {
            var failures = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/EvoLife/Prefabs" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (root != null && MissingInHierarchy(root) > 0) failures.Add(path);
            }
            Assert.That(failures, Is.Empty, "Prefabs with missing scripts:\n" + string.Join("\n", failures));
        }

        [Test]
        public void TrackedScenesContainNoMissingScripts()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var failures = new List<string>();
            try
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/EvoLife/Scenes" }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    var missing = 0;
                    foreach (var root in scene.GetRootGameObjects()) missing += MissingInHierarchy(root);
                    if (missing > 0) failures.Add(path + " (" + missing + ")");
                }
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
            Assert.That(failures, Is.Empty, "Scenes with missing scripts:\n" + string.Join("\n", failures));
        }

        [Test]
        public void DemoIsFirstAndOnlyEnabledBuildScene()
        {
            var scenes = EditorBuildSettings.scenes;
            Assert.That(scenes.Length, Is.GreaterThanOrEqualTo(1));
            Assert.That(scenes[0].enabled, Is.True);
            Assert.That(scenes[0].path, Is.EqualTo("Assets/EvoLife/Scenes/EvoLifeDemo.unity"));
            for (var i = 1; i < scenes.Length; i++) Assert.That(scenes[i].enabled, Is.False, scenes[i].path);
        }

        static int MissingInHierarchy(GameObject root)
        {
            var count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(root);
            foreach (Transform child in root.transform) count += MissingInHierarchy(child.gameObject);
            return count;
        }
    }
}
