using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using EvoLife.Common;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Draws large amounts of collider-free scenery without creating one Transform per plant.
    /// Batches are grouped by mesh, material, sub-mesh, and shadow mode.
    /// </summary>
    public sealed class InstancedVegetationRenderer : MonoBehaviour
    {
        const int MaxInstancesPerDraw = 1023;

        sealed class Batch
        {
            public Mesh Mesh;
            public Material Material;
            public int SubMesh;
            public ShadowCastingMode Shadows;
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
            public Matrix4x4[] Buffer;
        }

        readonly List<Batch> batches = new List<Batch>();
        int instanceCount;

        public int InstanceCount => instanceCount;
        public int BatchCount => batches.Count;

        public void Add(GameObject prefab, Vector3 position, Quaternion rotation, float scale, bool castShadows)
        {
            if (prefab == null)
            {
                return;
            }

            var rootMatrix = Matrix4x4.TRS(position, rotation, Vector3.one * scale);
            var filters = prefab.GetComponentsInChildren<MeshFilter>(true);
            for (var i = 0; i < filters.Length; i++)
            {
                var filter = filters[i];
                var renderer = filter != null ? filter.GetComponent<MeshRenderer>() : null;
                var mesh = filter != null ? filter.sharedMesh : null;
                if (renderer == null || mesh == null)
                {
                    continue;
                }

                var relative = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                var materials = renderer.sharedMaterials;
                var subMeshCount = Mathf.Min(mesh.subMeshCount, materials.Length);
                for (var subMesh = 0; subMesh < subMeshCount; subMesh++)
                {
                    var material = materials[subMesh];
                    if (material == null)
                    {
                        continue;
                    }

                    material.enableInstancing = true;
                    FindOrCreate(mesh, material, subMesh, castShadows).Matrices.Add(rootMatrix * relative);
                }
            }

            instanceCount++;
        }

        void LateUpdate()
        {
            if (Application.isBatchMode || !SystemInfo.supportsInstancing)
            {
                return;
            }

            for (var i = 0; i < batches.Count; i++)
            {
                Draw(batches[i]);
            }
        }

        Batch FindOrCreate(Mesh mesh, Material material, int subMesh, bool castShadows)
        {
            var shadows = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            for (var i = 0; i < batches.Count; i++)
            {
                var batch = batches[i];
                if (batch.Mesh == mesh && batch.Material == material && batch.SubMesh == subMesh && batch.Shadows == shadows)
                {
                    return batch;
                }
            }

            var created = new Batch
            {
                Mesh = mesh,
                Material = material,
                SubMesh = subMesh,
                Shadows = shadows
            };
            batches.Add(created);
            return created;
        }

        static void Draw(Batch batch)
        {
            if (batch.Mesh == null || batch.Material == null || batch.Matrices.Count == 0)
            {
                return;
            }

            if (batch.Buffer == null || batch.Buffer.Length < Mathf.Min(MaxInstancesPerDraw, batch.Matrices.Count))
            {
                batch.Buffer = new Matrix4x4[Mathf.Min(MaxInstancesPerDraw, batch.Matrices.Count)];
            }

            for (var offset = 0; offset < batch.Matrices.Count; offset += MaxInstancesPerDraw)
            {
                var count = Mathf.Min(MaxInstancesPerDraw, batch.Matrices.Count - offset);
                batch.Matrices.CopyTo(offset, batch.Buffer, 0, count);
                Graphics.DrawMeshInstanced(
                    batch.Mesh,
                    batch.SubMesh,
                    batch.Material,
                    batch.Buffer,
                    count,
                    null,
                    batch.Shadows,
                    true,
                    SimulationLayers.Decor,
                    null,
                    LightProbeUsage.Off,
                    null);
            }
        }
    }
}
