using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EvoLife.EditorTools
{
    /// <summary>Creates and selects the project-owned PC-first URP configuration.</summary>
    public static class UrpSetupCli
    {
        const string Folder = "Assets/EvoLife/Settings";
        const string RendererPath = Folder + "/EvoLifePcRenderer.asset";
        const string PipelinePath = Folder + "/EvoLifePcUrp.asset";

        public static void Apply()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/EvoLife", "Settings");
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
            }

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }

            if (!renderer.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().Any())
            {
                var ambientOcclusion = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ambientOcclusion.name = "EvoLife Lightweight SSAO";
                ambientOcclusion.Create();
                AssetDatabase.AddObjectToAsset(ambientOcclusion, renderer);
                renderer.rendererFeatures.Add(ambientOcclusion);
                EditorUtility.SetDirty(renderer);
            }

            pipeline.renderScale = 1f;
            pipeline.msaaSampleCount = 4;
            pipeline.shadowDistance = 90f;
            pipeline.shadowCascadeCount = 2;
            var pipelineSettings = new SerializedObject(pipeline);
            var softShadows = pipelineSettings.FindProperty("m_SoftShadowsSupported");
            if (softShadows != null)
            {
                softShadows.boolValue = true;
                pipelineSettings.ApplyModifiedPropertiesWithoutUndo();
            }
            pipeline.supportsHDR = true;
            pipeline.supportsCameraDepthTexture = true;
            pipeline.supportsCameraOpaqueTexture = true;
            EditorUtility.SetDirty(pipeline);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            AssetDatabase.SaveAssets();
            Debug.Log("EvoLife PC URP enabled: " + PipelinePath);
        }
    }
}
