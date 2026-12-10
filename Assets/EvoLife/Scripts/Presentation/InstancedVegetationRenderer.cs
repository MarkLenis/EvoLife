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
        static readonly int WindStrengthId = Shader.PropertyToID("_WindStrength");
        static readonly Dictionary<Material, Dictionary<int, Material>> WindVariants =
            new Dictionary<Material, Dictionary<int, Material>>();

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

        /// <param name="wind">Foliage sway amplitude. Zero leaves the source material untouched,
        /// so rocks and other rigid decor keep sharing a batch with their authored material.</param>
        public void Add(
            GameObject prefab,
            Vector3 position,
            Quaternion rotation,
            float scale,
            bool castShadows,
            float wind = 0f)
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

                    material = WindVariant(material, wind);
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

        /// <summary>
        /// Returns a cached runtime copy carrying the requested sway. Copying instead of
        /// writing to the shared asset keeps checked-in materials clean in the Editor while
        /// still leaving exactly one material per (source, wind) pair for batching.
        /// </summary>
        static Material WindVariant(Material source, float wind)
        {
            if (wind <= 0f || source == null || !source.HasProperty(WindStrengthId))
            {
                return source;
            }

            var key = Mathf.RoundToInt(wind * 1000f);
            if (!WindVariants.TryGetValue(source, out var byStrength))
            {
                byStrength = new Dictionary<int, Material>();
                WindVariants[source] = byStrength;
            }

            if (byStrength.TryGetValue(key, out var variant) && variant != null)
            {
                return variant;
            }

            variant = new Material(source)
            {
                name = source.name + " (Wind " + key + ")",
                hideFlags = HideFlags.HideAndDontSave,
                enableInstancing = true
            };
            variant.SetFloat(WindStrengthId, key / 1000f);
            byStrength[key] = variant;
            return variant;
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
