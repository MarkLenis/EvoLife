using System;
using UnityEditor;
using UnityEngine;
using Unity.InferenceEngine;
using EvoLife.AI;

namespace EvoLife.EditorTools
{
    /// <summary>Imports a completed bounded-v4 pair, records provenance, and builds the demo.</summary>
    public static class BoundedV4PresentationCli
    {
        const string CatalogPath = "Assets/EvoLife/Resources/Presentation/PresentationPolicyCatalog.asset";
        const string HerbivorePath = "Assets/EvoLife/Resources/Presentation/Models/EvoLifeHerbivore.onnx";
        const string PredatorPath = "Assets/EvoLife/Resources/Presentation/Models/EvoLifePredator.onnx";

        public static void PromoteAndBuild()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var herbivore = AssetDatabase.LoadAssetAtPath<ModelAsset>(HerbivorePath);
            var predator = AssetDatabase.LoadAssetAtPath<ModelAsset>(PredatorPath);
            if (herbivore == null || predator == null)
                throw new InvalidOperationException("Bounded-v4 ONNX models did not import as ModelAsset objects.");

            var catalog = AssetDatabase.LoadAssetAtPath<PresentationPolicyCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<PresentationPolicyCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            var args = System.Environment.GetCommandLineArgs();
            catalog.ConfigurePresentationModels(
                herbivore,
                predator,
                Read(args, "-evolifeRunId", "bounded_v4_learned_pair_experimental"),
                ParseInt(Read(args, "-evolifeCheckpointStep", "100000"), 100000),
                Read(args, "-evolifeHerbivoreSha256", string.Empty),
                Read(args, "-evolifePredatorSha256", string.Empty));
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();

            if (!catalog.IsReadyForInference(out var error))
                throw new InvalidOperationException("Presentation PPO catalog is invalid: " + error);

            DemoBuildCli.BuildWindows64();
        }

        static string Read(string[] args, string name, string fallback)
        {
            for (var i = 0; i + 1 < args.Length; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return fallback;
        }

        static int ParseInt(string value, int fallback) => int.TryParse(value, out var parsed) ? parsed : fallback;
    }
}
