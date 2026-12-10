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
        readonly List<BiomeKind> groundBiomes = new List<BiomeKind>();
        readonly HashSet<BiomeKind> scorchedBiomes = new HashSet<BiomeKind>();
        MaterialPropertyBlock propertyBlock;
        static readonly int ColorId = Shader.PropertyToID("_Color");
        bool built;
        float seasonLushness = 1f;
        float eventLushness = 1f;
        float scorchAmount;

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
                CreateValleyRim();
            }
            CreateNoisyDisc("Ground_Grassland", Vector3.zero, radius, BiomeKind.Grassland, -0.05f, 0.035f, true);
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

        /// <summary>
        /// Presentation-only scorch. Empty <paramref name="biomes"/> scorches every tracked patch.
        /// </summary>
        public void SetScorch(float amount, IReadOnlyList<BiomeKind> biomes)
        {
            scorchAmount = amount < 0f ? 0f : amount > 1f ? 1f : amount;
            scorchedBiomes.Clear();
            if (biomes != null)
            {
                for (var i = 0; i < biomes.Count; i++)
                {
                    scorchedBiomes.Add(biomes[i]);
                }
            }

            ApplyLushness();
        }

        void ApplyLushness()
        {
            Lushness = Mathf.Clamp(seasonLushness * eventLushness, 0.25f, 1.2f);
            var scorchAll = scorchedBiomes.Count == 0;
            for (var i = 0; i < groundRenderers.Count; i++)
            {
                var renderer = groundRenderers[i];
                if (renderer == null)
                {
                    continue;
                }

                var color = Color.Lerp(PresentationPalette.Drought, baseColors[i], Mathf.Clamp01(Lushness));
                if (scorchAmount > 0.001f
                    && (scorchAll || scorchedBiomes.Contains(groundBiomes[i])))
                {
                    color = Color.Lerp(color, PresentationPalette.Scorch, scorchAmount);
                }

                var block = PropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetColor(ColorId, color);
                renderer.SetPropertyBlock(block);
            }
        }


        /// <summary>
        /// Rolling foothills that turn the playable plate into a basin. Every vertex inside
        /// <see cref="DemoTerrainProfile.FlatRadius"/> stays at y=0, so the simulation ground,
        /// creature placement, and navigation never see relief.
        /// </summary>
        void CreateValleyRim()
        {
            var go = new GameObject("Ground_ValleyRim");
            go.transform.SetParent(worldRoot, false);
            // Sits just above the flat grassland plate it overlaps, so the shared inner
            // ring cannot z-fight with it.
            go.transform.position = new Vector3(0f, -0.04f, 0f);
            SimulationLayers.Apply(go, SimulationLayers.Decor);
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            filter.sharedMesh = BuildRimMesh();
            renderer.sharedMaterial = PresentationMaterials.Terrain;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            // White base tint: the ramp lives in vertex colour, and drought still drains it.
            Track(renderer, Color.white, BiomeKind.Grassland);
        }

        static readonly float[] RimRings =
        {
            78f, 81f, 84f, 87f, 90f, 93f, 96f, 100f, 104f, 108f, 112f,
            116f, 120f, 124f, 128f, 133f, 138f, 143f, 148f, 152f,
            162f, 178f, 200f, 235f, 280f
        };

        static Mesh BuildRimMesh()
        {
            const int segments = 132;
            var rings = RimRings.Length;
            var vertices = new Vector3[(segments + 1) * rings];
            var colors = new Color[vertices.Length];
            for (var s = 0; s <= segments; s++)
            {
                var angle = (s % segments) / (float)segments * Mathf.PI * 2f;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                for (var r = 0; r < rings; r++)
                {
                    var position = direction * RimRings[r];
                    var height = DemoTerrainProfile.Height(position.x, position.z);
                    vertices[s * rings + r] = new Vector3(position.x, height, position.z);
                    colors[s * rings + r] = SlopeColor(height, position);
                }
            }

            var triangles = new int[segments * (rings - 1) * 6];
            var t = 0;
            for (var s = 0; s < segments; s++)
            {
                for (var r = 0; r < rings - 1; r++)
                {
                    // Same winding as the mountain ring: upward-facing under Unity's
                    // left-handed convention, which the culled terrain shader requires.
                    var a = s * rings + r;
                    var b = a + rings;
                    triangles[t++] = a;
                    triangles[t++] = b + 1;
                    triangles[t++] = a + 1;
                    triangles[t++] = a;
                    triangles[t++] = b;
                    triangles[t++] = b + 1;
                }
            }

            var mesh = new Mesh { name = "ValleyRim" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            WeldSeamNormals(mesh, segments, rings);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The duplicated wrap column would otherwise show as a hard lit seam,
        /// because each side only sees half of its neighbouring triangles.</summary>
        static void WeldSeamNormals(Mesh mesh, int segments, int rings)
        {
            var normals = mesh.normals;
            for (var r = 0; r < rings; r++)
            {
                var first = r;
                var last = segments * rings + r;
                var averaged = (normals[first] + normals[last]).normalized;
                normals[first] = averaged;
                normals[last] = averaged;
            }

            mesh.normals = normals;
        }

        /// <summary>Grass at the valley lip, dry scrub on the shoulders, scree and bare rock
        /// on the crests. Driven by height so saddles stay green and ridges go grey.</summary>
        static Color SlopeColor(float height, Vector3 position)
        {
            var crest = DemoTerrainProfile.CrestFraction(height);
            Color color;
            if (crest < 0.32f) color = Color.Lerp(PresentationPalette.Grassland, new Color(0.36f, 0.55f, 0.24f), crest / 0.32f);
            else if (crest < 0.62f) color = Color.Lerp(new Color(0.36f, 0.55f, 0.24f), new Color(0.42f, 0.52f, 0.26f), (crest - 0.32f) / 0.30f);
            else if (crest < 0.80f) color = Color.Lerp(new Color(0.42f, 0.52f, 0.26f), new Color(0.47f, 0.44f, 0.28f), (crest - 0.62f) / 0.18f);
            else if (crest < 0.92f) color = Color.Lerp(new Color(0.47f, 0.44f, 0.28f), new Color(0.45f, 0.43f, 0.40f), (crest - 0.80f) / 0.12f);
            else color = Color.Lerp(new Color(0.45f, 0.43f, 0.40f), new Color(0.56f, 0.56f, 0.55f), (crest - 0.92f) / 0.08f);

            // Low-amplitude mottle keeps the large facets from reading as flat paint.
            var mottle = 1f
                + Mathf.Sin(position.x * 0.21f + position.z * 0.13f) * 0.05f
                + Mathf.Sin(position.x * 0.07f - position.z * 0.31f) * 0.035f;
            return new Color(color.r * mottle, color.g * mottle, color.b * mottle, 1f);
        }

        void CreateNoisyDisc(string name, Vector3 center, float radius, BiomeKind kind, float y, float noise, bool interiorRelief = false)
        {
            CreateMaterialDisc(name, center, radius, PresentationMaterials.ForBiome(kind),
                PresentationPalette.ForBiome(kind), y, noise, 3, 0f, interiorRelief, kind);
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
            float phase,
            bool interiorRelief = false,
            BiomeKind biome = BiomeKind.Grassland)
        {
            var go = new GameObject(name);
            go.transform.SetParent(worldRoot, false);
            go.transform.position = new Vector3(center.x, y, center.z);
            SimulationLayers.Apply(go, SimulationLayers.Decor);
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            var mesh = BuildRadialMesh(radius, 56, noise, waves, phase);
            if (interiorRelief)
            {
                ApplyInteriorRelief(mesh, center);
            }

            filter.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            Track(renderer, color, biome);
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
                CreateMaterialDisc(prefix + "_Transition", zone.Center, zone.Radius * 1.16f,
                    PresentationMaterials.BiomeEdge(zone.Kind), Color.Lerp(PresentationPalette.Grassland, color, 0.48f),
                    0.001f + priority, 0.07f, 5, phase, false, zone.Kind);
                CreateMaterialDisc(prefix, zone.Center, zone.Radius * 0.98f,
                    PresentationMaterials.ForBiome(zone.Kind), color,
                    0.006f + priority, 0.04f, 5, phase + 0.4f, false, zone.Kind);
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
                    color, -0.008f + i * 0.0002f, 0.07f, 4 + i % 3, patch.w, false, BiomeKind.Grassland);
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
                var color = light ? new Color(0.68f, 0.59f, 0.44f) : new Color(0.46f, 0.42f, 0.36f);
                CreateMaterialDisc("RockyGravel_" + i,
                    center + new Vector3(patch.x, 0f, patch.y), patch.z,
                    light ? PresentationMaterials.RockyLight : PresentationMaterials.RockyDark,
                    color, 0.019f + i * 0.0003f, 0.10f, 5 + i % 2, patch.w, false, BiomeKind.Rocky);
            }
        }

        static void ApplyInteriorRelief(Mesh mesh, Vector3 worldCenter)
        {
            var vertices = mesh.vertices;
            for (var i = 1; i < vertices.Length; i++)
            {
                var world = worldCenter + vertices[i];
                vertices[i] = new Vector3(vertices[i].x, DemoTerrainProfile.InteriorHeight(world.x, world.z), vertices[i].z);
            }

            mesh.vertices = vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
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
            renderer.receiveShadows = true;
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

        void Track(Renderer renderer, Color color, BiomeKind biome)
        {
            if (renderer == null)
            {
                return;
            }

            groundRenderers.Add(renderer);
            baseColors.Add(color);
            groundBiomes.Add(biome);
            var block = PropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor(ColorId, color);
            renderer.SetPropertyBlock(block);
        }

        void Clear()
        {
            groundRenderers.Clear();
            baseColors.Clear();
            groundBiomes.Clear();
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
