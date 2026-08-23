using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using EvoLife.Training;

namespace EvoLife.EditorTools
{
    /// <summary>
    /// Reproducible command-line builder for the headless ML-Agents environment.
    /// </summary>
    public static class TrainingBuildCli
    {
        public const string TrainingScenePath = "Assets/EvoLife/Scenes/EvoLifeTraining.unity";
        const string DefaultBuildPath = "Training/build/EvoLifeTraining.exe";

        public static void BuildWindows64()
        {
            var buildPath = ReadArgument(
                System.Environment.GetCommandLineArgs(),
                "-evolifeBuildPath",
                DefaultBuildPath);
            buildPath = Path.GetFullPath(buildPath);
            var directory = Path.GetDirectoryName(buildPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            CreateTrainingScene();
            var options = new BuildPlayerOptions
            {
                scenes = new[] { TrainingScenePath },
                locationPathName = buildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException(
                    "Training player build failed: " + report.summary.result
                    + " (errors=" + report.summary.totalErrors + ")");
            }

            Debug.Log(
                "TrainingBuildCli.BuildWindows64 completed: " + buildPath
                + " bytes=" + report.summary.totalSize);
        }

        public static void CreateTrainingScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "EvoLifeTraining";
            var root = new GameObject("EvoLifeTrainingBootstrap");
            SceneManager.MoveGameObjectToScene(root, scene);
            root.AddComponent<EvoLifeTrainingBootstrap>();

            if (!EditorSceneManager.SaveScene(scene, TrainingScenePath))
            {
                throw new InvalidOperationException("Could not save training scene: " + TrainingScenePath);
            }

            AssetDatabase.SaveAssets();
        }

        static string ReadArgument(string[] args, string name, string fallback)
        {
            if (args == null)
            {
                return fallback;
            }

            for (var i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    return args[i + 1];
                }
            }

            return fallback;
        }
    }
}
