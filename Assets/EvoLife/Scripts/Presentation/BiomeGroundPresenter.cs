using System.Collections.Generic;
using UnityEngine;
using EvoLife.Common;
using EvoLife.Environment;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Irregular biome ground meshes matching logical lobes. No MeshCollider; locomotion
    /// stays on the planar BoxCollider.
    /// </summary>
    public sealed class BiomeGroundPresenter : MonoBehaviour
    {
        [SerializeField] Transform worldRoot;
        [SerializeField] ResourceManager resourceManager;

        readonly List<Renderer> groundRenderers = new List<Renderer>();
        readonly List<Color> baseColors = new List<Color>();
        MaterialPropertyBlock propertyBlock;
        static readonly int ColorId = Shader.PropertyToID("_Color");
        bool built;
        float seasonLushness = 1f;
        float eventLushness = 1f;

        public int GroundCount => groundRenderers.Count;
        public float Lushness { get; private set; } = 1f;

        public void Bind(ResourceManager manager, Transform root)
        {
            resourceManager = manager;
            worldRoot = root;
        }

        public void Build()
        {
            if (resourceManager == null)
            {
                return;
            }

            if (worldRoot == null)
            {
                worldRoot = transform;
            }

            Clear();
            var logicalRadius = resourceManager.SpawnSettings.WorldRadius;
            var radius = logicalRadius >= 50f ? EcosystemWorldLayout.VisualRadius : logicalRadius;
            if (logicalRadius >= 50f)
            {
                CreateMaterialDisc("Ground_ValleyBackdrop", Vector3.zero, radius + 30f,
                    PresentationMaterials.ValleyBackdrop, new Color(0.17f, 0.30f, 0.18f), -0.14f, 0.025f, 5, 0.5f);
            }
            CreateNoisyDisc("Ground_Grassland", Vector3.zero, radius, BiomeKind.Grassland, -0.05f, 0.035f);
            if (logicalRadius >= 50f)
            {
                CreateMeadowVariation();
            }
            CreateBiomePatches();
            if (logicalRadius >= 50f)
            {
                CreateRockyGroundVariation();
            }
            if (logicalRadius >= 50f)
            {
                CreatePathNetwork();
            }
            built = true;
        }

        public void SetLushness(float value)
        {
            eventLushness = value;
            ApplyLushness();
        }

        public void SetSeasonLushness(float value)
        {
            seasonLushness = value;
            ApplyLushness();
        }

        public void SetEventLushness(float value)
        {
            eventLushness = value;
            ApplyLushness();
        }

        void ApplyLushness()
        {
            Lushness = Mathf.Clamp(seasonLushness * eventLushness, 0.25f, 1.2f);
            for (var i = 0; i < groundRenderers.Count; i++)
            {
                var renderer = groundRenderers[i];
                if (renderer == null)
                {
                    continue;
                }

                var color = Color.Lerp(PresentationPalette.Drought, baseColors[i], Mathf.Clamp01(Lushness));
                var block = PropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetColor(ColorId, color);
                renderer.SetPropertyBlock(block);
            }
        }

        void CreateNoisyDisc(string name, Vector3 center, float radius, BiomeKind kind, float y, float noise)
        {
            CreateMaterialDisc(name, center, radius, PresentationMaterials.ForBiome(kind),
                PresentationPalette.ForBiome(kind), y, noise, 3, 0f);
        }

        void CreateMaterialDisc(
            string name,
            Vector3 center,
            float radius,
            Material material,
            Color color,
            float y,
            float noise,
            int waves,
            float phase)
        {
            var go = new GameObject(name);
            go.transform.SetParent(worldRoot, false);
            go.transform.position = new Vector3(center.x, y, center.z);
            SimulationLayers.Apply(go, SimulationLayers.Decor);
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            filter.sharedMesh = BuildRadialMesh(radius, 56, noise, waves, phase);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Track(renderer, color);
        }

        void CreateBiomePatches()
        {
            var zones = resourceManager.Biomes != null ? resourceManager.Biomes.Zones : null;
            if (zones == null)
            {
                return;
            }

            for (var i = 0; i < zones.Count; i++)
            {
                var zone = zones[i];
                if (zone == null)
                {
                    continue;
                }

                // Render each logical zone as its own softened patch. The previous radial
                // envelope joined distant lobes into one huge polygon and made the wetland
                // appear to cover most of the map.
                var priority = (zones.Count - i) * 0.0007f;
                var phase = i * 1.73f;
                var prefix = "Ground_" + zone.Kind + "_" + i;
                var color = PresentationPalette.ForBiome(zone.Kind);
                CreateMaterialDisc(prefix + "_Transition", zone.Center, zone.Radius * 1.075f,
                    PresentationMaterials.BiomeEdge(zone.Kind), Color.Lerp(PresentationPalette.Grassland, color, 0.58f),
                    0.002f + priority, 0.055f, 5, phase);
                CreateMaterialDisc(prefix, zone.Center, zone.Radius,
                    PresentationMaterials.ForBiome(zone.Kind), color,
                    0.006f + priority, 0.045f, 5, phase + 0.4f);
            }
        }

        void CreateMeadowVariation()
        {
            var patches = new[]
            {
                new Vector4(18f, 18f, 15f, 0.2f),
                new Vector4(38f, 23f, 12f, 1.4f),
                new Vector4(20f, -4f, 11f, 2.8f),
                new Vector4(-3f, 19f, 10f, 4.1f),
                new Vector4(7f, -35f, 13f, 5.2f),
                new Vector4(47f, 4f, 9f, 0.9f)
            };
            for (var i = 0; i < patches.Length; i++)
            {
                var patch = patches[i];
                var light = (i & 1) == 0;
                var color = light ? new Color(0.59f, 0.76f, 0.32f) : new Color(0.39f, 0.61f, 0.24f);
                CreateMaterialDisc("MeadowTone_" + i, new Vector3(patch.x, 0f, patch.y), patch.z,
                    light ? PresentationMaterials.MeadowLight : PresentationMaterials.MeadowDark,
                    color, -0.008f + i * 0.0002f, 0.07f, 4 + i % 3, patch.w);
            }
        }

        void CreateRockyGroundVariation()
        {
            var center = DemoBiomeLayout.RockyCenter;
            var patches = new[]
            {
                new Vector4(-8f, 7f, 7.5f, 0.3f),
                new Vector4(6f, 4f, 6f, 1.8f),
                new Vector4(10f, -7f, 5.5f, 3.2f),
                new Vector4(-5f, -10f, 6.5f, 4.7f),
                new Vector4(15f, 10f, 4.8f, 2.3f)
            };
            for (var i = 0; i < patches.Length; i++)
            {
                var patch = patches[i];
                var light = (i & 1) == 0;
                var color = light ? new Color(0.68f, 0.59f, 0.44f) : new Color(0.37f, 0.34f, 0.30f);
                CreateMaterialDisc("RockyGravel_" + i,
                    center + new Vector3(patch.x, 0f, patch.y), patch.z,
                    light ? PresentationMaterials.RockyLight : PresentationMaterials.RockyDark,
                    color, 0.019f + i * 0.0003f, 0.10f, 5 + i % 2, patch.w);
            }
        }

        static Mesh BuildRadialMesh(float radius, int segments, float noise, int waves, float phase)
        {
            var mesh = new Mesh { name = "BiomeDisc" };
            var vertices = new Vector3[segments + 1];
            var triangles = new int[segments * 3];
            vertices[0] = Vector3.zero;
            for (var i = 0; i < segments; i++)
            {
                var t = i / (float)segments;
                var angle = t * Mathf.PI * 2f;
                var wobble = 1f
                    + noise * Mathf.Sin(angle * waves + phase)
                    + noise * 0.36f * Mathf.Sin(angle * (waves + 3) - phase * 0.7f);
                vertices[i + 1] = new Vector3(Mathf.Cos(angle) * radius * wobble, 0f, Mathf.Sin(angle) * radius * wobble);
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 2 <= segments ? i + 2 : 1;
                triangles[i * 3 + 2] = i + 1;
            }

            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildLobeMesh(Vector3 centroid, List<BiomeZone> lobes, int segments, float scale)
        {
            var mesh = new Mesh { name = "BiomeLobes" };
            var vertices = new Vector3[segments + 1];
            var triangles = new int[segments * 3];
            vertices[0] = Vector3.zero;
            for (var i = 0; i < segments; i++)
            {
                var angle = (i / (float)segments) * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var radius = 4f;
                for (var n = 0; n < lobes.Count; n++)
                {
                    var lobe = lobes[n];
                    var toCenter = lobe.Center - centroid;
                    toCenter.y = 0f;
                    var projected = Vector3.Dot(toCenter, dir);
                    var lateral = (toCenter - dir * projected).magnitude;
                    var remain = lobe.Radius * lobe.Radius - lateral * lateral;
                    if (remain <= 0f)
                    {
                        continue;
                    }

                    var edge = projected + Mathf.Sqrt(remain);
                    if (edge > radius)
                    {
                        radius = edge;
                    }
                }

                radius *= scale * (1f + 0.05f * Mathf.Sin(angle * 5f));
                vertices[i + 1] = dir * radius;
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 2 <= segments ? i + 2 : 1;
                triangles[i * 3 + 2] = i + 1;
            }

            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void CreatePathNetwork()
        {
            CreatePath("Trail_CentralToForest", new[]
            {
                new Vector3(7f, 0f, 2f), new Vector3(4f, 0f, 9f),
                new Vector3(-2f, 0f, 15f), new Vector3(-7f, 0f, 23f),
                new Vector3(-15f, 0f, 29f), new Vector3(-18f, 0f, 37f),
                new Vector3(-25f, 0f, 46f)
            }, 0.82f);
            CreatePath("Trail_CentralToWetland", new[]
            {
                new Vector3(3f, 0f, -2f), new Vector3(-3f, 0f, -5f),
                new Vector3(-8f, 0f, -10f), new Vector3(-13f, 0f, -15f),
                new Vector3(-20f, 0f, -18f), new Vector3(-28f, 0f, -24f),
                new Vector3(-35f, 0f, -26f),
                new Vector3(-42f, 0f, -29f)
            }, 0.78f);
            CreatePath("Trail_CentralToRocky", new[]
            {
                new Vector3(8f, 0f, -4f), new Vector3(12f, 0f, -9f),
                new Vector3(18f, 0f, -13f), new Vector3(22f, 0f, -18f),
                new Vector3(29f, 0f, -22f), new Vector3(34f, 0f, -28f),
                new Vector3(39f, 0f, -33f)
            }, 0.72f);
            CreatePath("Trail_MeadowLoop", new[]
            {
                new Vector3(-3f, 0f, 7f), new Vector3(7f, 0f, 12f),
                new Vector3(19f, 0f, 10f), new Vector3(26f, 0f, 3f),
                new Vector3(24f, 0f, -7f), new Vector3(15f, 0f, -13f),
                new Vector3(4f, 0f, -10f), new Vector3(-3f, 0f, -3f),
                new Vector3(-3f, 0f, 7f)
            }, 0.48f);
        }

        void CreatePath(string name, Vector3[] points, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(worldRoot, false);
            go.transform.position = new Vector3(0f, 0.035f, 0f);
            SimulationLayers.Apply(go, SimulationLayers.Decor);
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            filter.sharedMesh = BuildRibbon(points, width);
            renderer.sharedMaterial = PresentationMaterials.Path;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        static Mesh BuildRibbon(Vector3[] points, float width)
        {
            var mesh = new Mesh { name = "BiomeTrail" };
            var vertices = new Vector3[points.Length * 2];
            var triangles = new int[(points.Length - 1) * 6];
            for (var i = 0; i < points.Length; i++)
            {
                var previous = points[Mathf.Max(0, i - 1)];
                var next = points[Mathf.Min(points.Length - 1, i + 1)];
                var tangent = (next - previous).normalized;
                var side = Vector3.Cross(Vector3.up, tangent).normalized * width * 0.5f;
                vertices[i * 2] = points[i] - side;
                vertices[i * 2 + 1] = points[i] + side;
                if (i >= points.Length - 1) continue;
                var t = i * 6;
                var v = i * 2;
                triangles[t] = v;
                triangles[t + 1] = v + 3;
                triangles[t + 2] = v + 1;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }

            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void Track(Renderer renderer, Color color)
        {
            if (renderer == null)
            {
                return;
            }

            groundRenderers.Add(renderer);
            baseColors.Add(color);
            var block = PropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor(ColorId, color);
            renderer.SetPropertyBlock(block);
        }

        void Clear()
        {
            groundRenderers.Clear();
            baseColors.Clear();
            if (worldRoot == null || !built)
            {
                return;
            }

            for (var i = worldRoot.childCount - 1; i >= 0; i--)
            {
                var child = worldRoot.GetChild(i);
                if (child == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(child.gameObject);
                }
                else
                {
                    DestroyImmediate(child.gameObject);
                }
            }
        }

        MaterialPropertyBlock PropertyBlock()
        {
            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }

            return propertyBlock;
        }
    }
}
