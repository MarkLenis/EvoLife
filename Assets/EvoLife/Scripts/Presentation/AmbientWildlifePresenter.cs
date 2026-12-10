using EvoLife.Common;
using UnityEngine;
using UnityEngine.Rendering;

namespace EvoLife.Presentation
{
    /// <summary>
    /// A small, allocation-free instanced bird flock gives the valley scale and ambient
    /// motion without creating simulation entities or affecting ecological decisions.
    /// </summary>
    public sealed class AmbientWildlifePresenter : MonoBehaviour
    {
        public const int BirdCount = 16;
        const int LeadFlock = 9;

        readonly Matrix4x4[] matrices = new Matrix4x4[BirdCount];
        Mesh birdMesh;
        Material birdMaterial;

        public bool IsReady => birdMesh != null && birdMaterial != null;

        void Awake()
        {
            if (Application.isBatchMode) { enabled = false; return; }
            birdMesh = BuildBirdMesh();
            birdMaterial = PresentationMaterials.AmbientBird;
        }

        void LateUpdate()
        {
            if (!IsReady || !SystemInfo.supportsInstancing) return;
            // Two skeins at different radii and altitudes: one wide slow circuit over the
            // valley, one tighter and lower over the forest lobe.
            WriteFlock(0, LeadFlock, Time.unscaledTime * 0.075f, Vector3.zero, 32f, 27f, 1.25f, 0.72f);
            WriteFlock(LeadFlock, BirdCount, -Time.unscaledTime * 0.108f + 2.2f,
                DemoBiomeLayout.ForestCenter * 0.55f, 21f, 17.5f, 1.02f, 0.58f);

            Graphics.DrawMeshInstanced(
                birdMesh,
                0,
                birdMaterial,
                matrices,
                BirdCount,
                null,
                ShadowCastingMode.Off,
                false,
                SimulationLayers.Decor,
                null,
                LightProbeUsage.Off,
                null);
        }

        void WriteFlock(
            int start,
            int end,
            float phase,
            Vector3 origin,
            float radius,
            float altitude,
            float spacing,
            float scale)
        {
            var center = origin + new Vector3(
                Mathf.Cos(phase) * radius,
                altitude + Mathf.Sin(phase * 1.7f) * 1.6f,
                Mathf.Sin(phase) * radius);
            var tangent = new Vector3(-Mathf.Sin(phase), 0.04f * Mathf.Sin(phase * 2.1f), Mathf.Cos(phase)).normalized;
            var rotation = Quaternion.LookRotation(tangent, Vector3.up);

            for (var i = start; i < end; i++)
            {
                var index = i - start;
                var row = (index + 1) / 2;
                var side = index == 0 ? 0f : ((index & 1) == 0 ? 1f : -1f);
                var localOffset = new Vector3(
                    side * row * spacing,
                    Mathf.Sin(phase * 8f + i * 1.9f) * 0.18f,
                    -row * spacing * 0.88f);
                var flap = 0.92f + Mathf.Sin(Time.unscaledTime * 5.5f + i * 0.8f) * 0.08f;
                matrices[i] = Matrix4x4.TRS(
                    center + rotation * localOffset,
                    rotation * Quaternion.Euler(0f, side * 4f, side * 7f),
                    new Vector3(scale, flap * scale * 0.90f, scale));
            }
        }

        static Mesh BuildBirdMesh()
        {
            var mesh = new Mesh { name = "EvoLife Ambient Bird" };
            mesh.vertices = new[]
            {
                new Vector3(0f, 0.02f, 0.18f),
                new Vector3(0f, 0f, -0.12f),
                new Vector3(-0.42f, 0.04f, -0.13f),
                new Vector3(-0.31f, -0.01f, -0.22f),
                new Vector3(0.42f, 0.04f, -0.13f),
                new Vector3(0.31f, -0.01f, -0.22f),
            };
            mesh.triangles = new[] { 0, 2, 3, 0, 3, 1, 0, 1, 5, 0, 5, 4 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void OnDestroy()
        {
            if (birdMesh == null) return;
            if (Application.isPlaying) Destroy(birdMesh);
            else DestroyImmediate(birdMesh);
        }
    }
}
