using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EvoLife.EditorTools
{
    /// <summary>
    /// Command-line builder for the playable demo player. Mirrors <see cref="TrainingBuildCli"/>
    /// but targets the presentation scene so the HUD can be exercised without the Editor.
    /// </summary>
    public static class DemoBuildCli
    {
        public const string DemoScenePath = "Assets/EvoLife/Scenes/EvoLifeDemo.unity";
        const string DefaultBuildPath = "Build/EvoLifeDemo.exe";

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

            var options = new BuildPlayerOptions
            {
                scenes = new[] { DemoScenePath },
                locationPathName = buildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException(
                    "Demo player build failed: " + report.summary.result
                    + " (errors=" + report.summary.totalErrors + ")");
            }

            Debug.Log(
                "DemoBuildCli.BuildWindows64 completed: " + buildPath
                + " bytes=" + report.summary.totalSize);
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
