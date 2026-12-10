using UnityEngine;
using EvoLife.Common;
using EvoLife.Environment;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Collider-free decorative props. Trees/rocks/reeds are not food and are not AI obstacles.
    /// </summary>
    public static class DemoWorldDecor
    {
        // Foliage sway amplitudes, in metres of horizontal offset per metre of model height.
        // Tall props need far less than ground cover to read as the same breeze.
        const float TreeWind = 0.030f;
        const float ShrubWind = 0.075f;
        const float ReedWind = 0.115f;
        const float GrassWind = 0.135f;

        public static void Build(Transform worldRoot)
        {
            if (worldRoot == null)
            {
                return;
            }

            if (worldRoot.Find("ForestDecor") != null
                && worldRoot.Find("WetlandDecor") != null
                && worldRoot.Find("RockyDecor") != null
                && worldRoot.Find("GrasslandDecor") != null
                && worldRoot.Find("MountainBasin") != null
                && worldRoot.Find("PresentationDetails") != null)
            {
                BuildObstacleProxies(worldRoot);
                return;
            }

            var rng = new System.Random(11);
            var assets = PresentationAssetCatalog.Load();
            var vegetationRoot = Folder(worldRoot, "InstancedVegetation");
            var instancing = vegetationRoot.GetComponent<InstancedVegetationRenderer>()
                ?? vegetationRoot.gameObject.AddComponent<InstancedVegetationRenderer>();
            BuildForest(worldRoot, rng, assets, instancing);
            BuildWetland(worldRoot, rng, assets, instancing);
            BuildRocky(worldRoot, rng, assets, instancing);
            BuildGrassland(worldRoot, rng, assets, instancing);
            BuildPresentationDetails(worldRoot);
            BuildMountainBasin(worldRoot, rng, assets, instancing);
            BuildObstacleProxies(worldRoot);
        }

        static void BuildForest(
            Transform worldRoot,
            System.Random rng,
            PresentationAssetCatalog assets,
            InstancedVegetationRenderer instancing)
        {
            var parent = Folder(worldRoot, "ForestDecor");
            ScatterImported(instancing, assets != null ? assets.ForestTrees : null,
                DemoBiomeLayout.ForestCenter, 20f, 30, 0.8f, 1.35f, rng, true, 4.5f, TreeWind);
            ScatterImported(instancing, assets != null ? assets.ForestTrees : null,
                DemoBiomeLayout.ForestCenter + new Vector3(-20f, 0f, -10f), 14f, 18, 0.72f, 1.18f, rng, true, 3.8f, TreeWind);
            ScatterImported(instancing, assets != null ? assets.ForestTrees : null,
                DemoBiomeLayout.ForestCenter + new Vector3(26f, 0f, 7f), 12f, 14, 0.7f, 1.12f, rng, true, 3.5f, TreeWind);
            for (var i = 0; i < 68; i++)
            {
                var position = OffsetInRadius(rng, DemoBiomeLayout.ForestCenter, 23f);
                if (!AddInstanced(assets != null ? assets.ForestUnderstory : null, instancing, position, Rand(rng, 0.7f, 1.25f), rng, false, ShrubWind))
                {
                    Shrub(parent, position);
                }
            }
        }

        static void BuildWetland(
            Transform worldRoot,
            System.Random rng,
            PresentationAssetCatalog assets,
            InstancedVegetationRenderer instancing)
        {
            var parent = Folder(worldRoot, "WetlandDecor");
            for (var i = 0; i < 92; i++)
            {
                var pos = OffsetInRadius(rng, DemoBiomeLayout.WetlandCenter, 24f);
                if (!AddInstanced(assets != null ? assets.WetlandPlants : null, instancing, pos, Rand(rng, 0.7f, 1.3f), rng, false, ReedWind))
                {
                    Reed(parent, pos);
                }
            }

            // A sparse willow belt makes the wetland readable without closing drinking routes.
            ScatterImported(instancing, assets != null ? assets.ForestTrees : null,
                DemoBiomeLayout.WetlandCenter + new Vector3(-8f, 0f, 5f), 25f, 12, 0.7f, 1.05f, rng, true, 7f, TreeWind);
        }

        static void BuildRocky(
            Transform worldRoot,
            System.Random rng,
            PresentationAssetCatalog assets,
            InstancedVegetationRenderer instancing)
        {
            var parent = Folder(worldRoot, "RockyDecor");
            SpawnRock(parent, DemoBiomeLayout.RockyCenter + new Vector3(-3f, 0f, 2f), 2.4f, rng, assets);
            SpawnRock(parent, DemoBiomeLayout.RockyCenter + new Vector3(6f, 0f, -4f), 1.8f, rng, assets);
            SpawnRock(parent, DemoBiomeLayout.RockyCenter + new Vector3(-8f, 0f, -6f), 2.1f, rng, assets);
            for (var i = 0; i < 26; i++)
            {
                var position = OffsetInRadius(rng, DemoBiomeLayout.RockyCenter, 23f);
                if (!AddInstanced(assets != null ? assets.Rocks : null, instancing, position, Rand(rng, 0.45f, 1.25f), rng, true))
                {
                    SpawnRock(parent, position, Rand(rng, 0.5f, 1.1f), rng, assets);
                }
            }

            BuildRockyShelves(parent);
            CreateStoneArch(parent, DemoBiomeLayout.RockyCenter + new Vector3(8f, 0f, 4f));
            CreateQuartzCluster(parent, DemoBiomeLayout.RockyCenter + new Vector3(-10f, 0f, 8f), 1f);
            CreateQuartzCluster(parent, DemoBiomeLayout.RockyCenter + new Vector3(7f, 0f, -11f), 0.72f);
            BuildRockyLandmarks(parent);

            var hardyGrass = assets != null && assets.GrasslandPlants.Length > 0
                ? assets.GrasslandPlants[0]
                : null;
            var flowers = assets != null && assets.GrasslandPlants.Length > 1
                ? assets.GrasslandPlants[1]
                : null;
            for (var i = 0; i < 105; i++)
            {
                var position = OffsetInRadius(rng, DemoBiomeLayout.RockyCenter, 20f);
                if (NearMainTrail(position, 1.2f) || NearWater(position, 2.5f)) continue;
                AddInstanced(hardyGrass, instancing, position, Rand(rng, 0.38f, 0.72f), rng, false, GrassWind);
            }
            for (var i = 0; i < 32; i++)
            {
                var position = OffsetInRadius(rng,
                    DemoBiomeLayout.RockyCenter + new Vector3(-7f, 0f, 6f), 9f);
                AddInstanced(flowers, instancing, position, Rand(rng, 0.45f, 0.76f), rng, false, GrassWind);
            }
        }

        static void BuildGrassland(
            Transform worldRoot,
            System.Random rng,
            PresentationAssetCatalog assets,
            InstancedVegetationRenderer instancing)
        {
            var parent = Folder(worldRoot, "GrasslandDecor");
            var placed = 0;
            var attempts = 0;
            while (placed < 430 && attempts++ < 1400)
            {
                var pos = OffsetInRadius(rng, Vector3.zero, DemoBiomeLayout.WorldRadius - 3f);
                if (InsideBiomeCore(pos) || NearWater(pos, 3.2f) || NearMainTrail(pos, 1.8f))
                {
                    continue;
                }

                if (!AddInstanced(assets != null ? assets.GrasslandPlants : null, instancing, pos, Rand(rng, 0.58f, 1.18f), rng, false, GrassWind))
                {
                    Shrub(parent, pos);
                }
                placed++;
            }

            // Bushy transition islands break up the flat meadow while preserving broad herd lanes.
            ScatterImported(instancing, assets != null ? assets.ForestUnderstory : null,
                new Vector3(22f, 0f, 30f), 11f, 22, 0.65f, 1.05f, rng, false, 2.2f, ShrubWind);
            ScatterImported(instancing, assets != null ? assets.ForestUnderstory : null,
                new Vector3(42f, 0f, 14f), 9f, 16, 0.6f, 0.95f, rng, false, 2f, ShrubWind);

            // A dense instanced grass layer gives the valley texture from both the
            // overview and animal-follow cameras without creating hundreds of objects.
            var fineGrass = assets != null && assets.GrasslandPlants.Length > 0
                ? assets.GrasslandPlants[0]
                : null;
            var flowers = assets != null && assets.GrasslandPlants.Length > 1
                ? assets.GrasslandPlants[1]
                : null;
            placed = 0;
            attempts = 0;
            while (placed < 1050 && attempts++ < 4200)
            {
                var pos = OffsetInRadius(rng, Vector3.zero, DemoBiomeLayout.WorldRadius - 4f);
                if (InsideBiomeCore(pos) || NearWater(pos, 2.8f) || NearMainTrail(pos, 1.15f)) continue;
                if (AddInstanced(fineGrass, instancing, pos, Rand(rng, 0.48f, 0.92f), rng, false, GrassWind)) placed++;
            }

            var flowerCenters = new[]
            {
                new Vector3(18f, 0f, 18f), new Vector3(38f, 0f, 21f),
                new Vector3(8f, 0f, -34f), new Vector3(49f, 0f, 3f)
            };
            for (var centerIndex = 0; centerIndex < flowerCenters.Length; centerIndex++)
            {
                for (var i = 0; i < 28; i++)
                {
                    var pos = OffsetInRadius(rng, flowerCenters[centerIndex], 7.5f);
                    if (!NearWater(pos, 1.8f)) AddInstanced(flowers, instancing, pos, Rand(rng, 0.62f, 1.05f), rng, false, GrassWind);
                }
            }
        }

        static void BuildMountainBasin(
            Transform worldRoot,
            System.Random rng,
            PresentationAssetCatalog assets,
            InstancedVegetationRenderer instancing)
        {
            var parent = Folder(worldRoot, "MountainBasin");
            var ridge = new GameObject("ContinuousMountainRidge");
            ridge.transform.SetParent(parent, false);
            SimulationLayers.Apply(ridge, SimulationLayers.Decor);
            var ridgeFilter = ridge.AddComponent<MeshFilter>();
            var ridgeRenderer = ridge.AddComponent<MeshRenderer>();
            ridgeFilter.sharedMesh = BuildMountainRingMesh(rng, 72);
            ridgeRenderer.sharedMaterial = PresentationMaterials.Terrain;
            ridgeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ridgeRenderer.receiveShadows = true;

            const int peakCount = 26;
            for (var i = 0; i < peakCount; i++)
            {
                var angle = (i + Rand(rng, -0.24f, 0.24f)) / peakCount * Mathf.PI * 2f;
                var distance = Rand(rng, 138f, 176f);
                var position = new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
                position.y = DemoTerrainProfile.Height(position.x, position.z) - 1.5f;
                var radius = Rand(rng, 10f, 17f);
                var height = Rand(rng, 20f, 38f);
                CreateMountainPeak(parent, position, radius, height, Rand(rng, 0f, 360f), i % 3 != 1);
            }

            // Evergreen foothills close the visual gap between the playable valley and
            // the rock ridge, so the world reads as a protected basin rather than an island.
            var treePrefabs = assets != null ? assets.ForestTrees : null;
            for (var i = 0; i < 320; i++)
            {
                var angle = Rand(rng, 0f, Mathf.PI * 2f);
                var distance = Rand(rng, 78f, 118f);
                var position = new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
                position.y = DemoTerrainProfile.Height(position.x, position.z) - 0.2f;
                // Timberline: only the crests stay bare so the ridge silhouette survives.
                if (position.y > DemoTerrainProfile.CrestHeight * 0.80f) continue;
                AddInstanced(treePrefabs, instancing, position, Rand(rng, 0.58f, 1.05f), rng, false, TreeWind);
            }

            // Scrub and boulders scattered across the lower slopes stop the hills from
            // reading as one bare polygon from the overview camera.
            for (var i = 0; i < 150; i++)
            {
                var angle = Rand(rng, 0f, Mathf.PI * 2f);
                var distance = Rand(rng, 84f, 126f);
                var position = new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
                position.y = DemoTerrainProfile.Height(position.x, position.z) - 0.15f;
                var onCrest = position.y > DemoTerrainProfile.CrestHeight * 0.78f;
                var prefabs = onCrest
                    ? (assets != null ? assets.Rocks : null)
                    : (assets != null ? assets.ForestUnderstory : null);
                AddInstanced(prefabs, instancing, position, Rand(rng, 0.7f, 1.9f), rng, false,
                    onCrest ? 0f : ShrubWind);
            }
        }

        static void BuildPresentationDetails(Transform worldRoot)
        {
            var parent = Folder(worldRoot, "PresentationDetails");
            CreateStoneCircle(parent, new Vector3(27f, 0f, 31f));
            CreateFallenLog(parent, DemoBiomeLayout.ForestCenter + new Vector3(9f, 0f, -13f), 24f, 4.8f);
            CreateFallenLog(parent, DemoBiomeLayout.WetlandCenter + new Vector3(16f, 0f, 9f), -38f, 3.8f);
            CreateRockCairn(parent, DemoBiomeLayout.RockyCenter + new Vector3(-11f, 0f, 12f));
        }

        static void ScatterImported(
            InstancedVegetationRenderer instancing,
            GameObject[] prefabs,
            Vector3 center,
            float radius,
            int count,
            float minScale,
            float maxScale,
            System.Random rng,
            bool shadows,
            float centerClearance,
            float wind = 0f)
        {
            for (var i = 0; i < count; i++)
            {
                var position = OffsetInRadius(rng, center, radius);
                if ((position - center).sqrMagnitude < centerClearance * centerClearance || NearWater(position, 3f))
                {
                    i--;
                    continue;
                }
                AddInstanced(prefabs, instancing, position, Rand(rng, minScale, maxScale), rng, shadows, wind);
            }
        }

        static bool AddInstanced(
            GameObject[] prefabs,
            InstancedVegetationRenderer instancing,
            Vector3 position,
            float scale,
            System.Random rng,
            bool shadows,
            float wind = 0f)
        {
            if (instancing == null || prefabs == null || prefabs.Length == 0)
            {
                return false;
            }

            var prefab = prefabs[rng.Next(prefabs.Length)];
            if (prefab == null)
            {
                return false;
            }

            instancing.Add(prefab, position, Quaternion.Euler(0f, Rand(rng, 0f, 360f), 0f), scale, shadows, wind);
            return true;
        }

        static bool AddInstanced(
            GameObject prefab,
            InstancedVegetationRenderer instancing,
            Vector3 position,
            float scale,
            System.Random rng,
            bool shadows,
            float wind = 0f)
        {
            if (prefab == null || instancing == null) return false;
            instancing.Add(prefab, position, Quaternion.Euler(0f, Rand(rng, 0f, 360f), 0f), scale, shadows, wind);
            return true;
        }

        static Mesh BuildMountainRingMesh(System.Random rng, int segments)
        {
            const int rows = 4;
            // Pushed outside the foothill crest so the ridge rises out of the hills instead
            // of dropping a flat grey skirt straight onto the valley floor.
            var radii = new[] { 126f, 142f, 164f, 210f };
            var rowColors = new[]
            {
                new Color(0.42f, 0.45f, 0.34f, 1f),
                new Color(0.44f, 0.42f, 0.38f, 1f),
                new Color(0.52f, 0.55f, 0.58f, 1f),
                new Color(0.40f, 0.46f, 0.52f, 1f)
            };
            var ridgeHeights = new float[segments + 1];
            for (var i = 0; i < segments; i++) ridgeHeights[i] = Rand(rng, 15f, 28f);
            ridgeHeights[segments] = ridgeHeights[0];

            var vertices = new Vector3[(segments + 1) * rows];
            var colors = new Color[vertices.Length];
            for (var i = 0; i <= segments; i++)
            {
                var angle = i / (float)segments * Mathf.PI * 2f;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var ridgeHeight = ridgeHeights[i];
                for (var row = 0; row < rows; row++)
                {
                    var flat = direction * radii[row];
                    var y = row == 0 ? -0.02f : row == 1 ? ridgeHeight * 0.22f : row == 2 ? ridgeHeight : 2.4f;
                    y += DemoTerrainProfile.Height(flat.x, flat.z);
                    vertices[i * rows + row] = flat + Vector3.up * y;
                    colors[i * rows + row] = rowColors[row];
                }
            }

            var triangles = new int[segments * (rows - 1) * 6];
            var triangle = 0;
            for (var i = 0; i < segments; i++)
            {
                for (var row = 0; row < rows - 1; row++)
                {
                    var a = i * rows + row;
                    var b = a + rows;
                    triangles[triangle++] = a;
                    triangles[triangle++] = b + 1;
                    triangles[triangle++] = a + 1;
                    triangles[triangle++] = a;
                    triangles[triangle++] = b;
                    triangles[triangle++] = b + 1;
                }
            }

            var mesh = new Mesh { name = "MountainBasinRing" };
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void CreateMountainPeak(
            Transform parent,
            Vector3 position,
            float radius,
            float height,
            float yaw,
            bool snowCap)
        {
            var root = new GameObject("MountainPeak");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            SimulationLayers.Apply(root, SimulationLayers.Decor);

            CreateMeshChild(root.transform, "Rock", BuildConeMesh(radius, height, 7, 0.22f),
                PresentationMaterials.Mountain, Vector3.zero);
            if (snowCap)
            {
                CreateMeshChild(root.transform, "SnowCap", BuildConeMesh(radius * 0.43f, height * 0.39f, 7, 0.08f),
                    PresentationMaterials.Snow, Vector3.up * height * 0.61f);
            }
        }

        static Mesh BuildConeMesh(float radius, float height, int sides, float irregularity)
        {
            var vertices = new Vector3[sides + 2];
            vertices[0] = Vector3.up * height;
            vertices[sides + 1] = Vector3.zero;
            for (var i = 0; i < sides; i++)
            {
                var angle = i / (float)sides * Mathf.PI * 2f;
                var wobble = 1f + Mathf.Sin(i * 2.17f + height) * irregularity;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle) * radius * wobble, 0f, Mathf.Sin(angle) * radius * wobble);
            }

            var triangles = new int[sides * 6];
            for (var i = 0; i < sides; i++)
            {
                var next = (i + 1) % sides;
                var t = i * 6;
                triangles[t] = 0;
                triangles[t + 1] = i + 1;
                triangles[t + 2] = next + 1;
                triangles[t + 3] = sides + 1;
                triangles[t + 4] = next + 1;
                triangles[t + 5] = i + 1;
            }

            var mesh = new Mesh { name = "LowPolyMountain" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void CreateMeshChild(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            SimulationLayers.Apply(go, SimulationLayers.Decor);
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }

        static void CreateStoneCircle(Transform parent, Vector3 center)
        {
            var root = Folder(parent, "AncientStoneCircle");
            root.position = center;
            for (var i = 0; i < 7; i++)
            {
                var angle = i / 7f * Mathf.PI * 2f;
                var stone = PresentationPrimitives.CreateChild(
                    root, "StandingStone", PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(angle) * 3.2f, 0.8f, Mathf.Sin(angle) * 3.2f),
                    new Vector3(0.65f, 1.6f + (i % 3) * 0.25f, 0.48f), PresentationMaterials.Rocky);
                stone.transform.localRotation = Quaternion.Euler(i % 2 == 0 ? -5f : 6f, -angle * Mathf.Rad2Deg, 3f);
            }
        }

        static void CreateFallenLog(Transform parent, Vector3 position, float yaw, float length)
        {
            var root = new GameObject("MossyFallenLog");
            root.transform.SetParent(parent, false);
            root.transform.position = position + Vector3.up * 0.34f;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 90f);
            SimulationLayers.Apply(root, SimulationLayers.Decor);
            PresentationPrimitives.CreateChild(root.transform, "Log", PrimitiveType.Cylinder,
                Vector3.zero, new Vector3(0.36f, length * 0.5f, 0.36f), PresentationMaterials.PlantDepleted);
            PresentationPrimitives.CreateChild(root.transform, "Moss", PrimitiveType.Sphere,
                new Vector3(0f, 0f, -0.28f), new Vector3(0.27f, length * 0.33f, 0.09f), PresentationMaterials.Forest);
        }

        static void CreateRockCairn(Transform parent, Vector3 position)
        {
            var root = new GameObject("RockCairn");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            SimulationLayers.Apply(root, SimulationLayers.Decor);
            for (var i = 0; i < 4; i++)
            {
                PresentationPrimitives.CreateChild(root.transform, "CairnStone", PrimitiveType.Sphere,
                    new Vector3(0f, 0.34f + i * 0.48f, 0f),
                    new Vector3(0.95f - i * 0.16f, 0.34f, 0.75f - i * 0.12f), PresentationMaterials.Rocky);
            }
        }

        static void BuildRockyShelves(Transform parent)
        {
            var root = Folder(parent, "TerracedStoneShelves");
            var center = DemoBiomeLayout.RockyCenter;
            var shelfA = PresentationPrimitives.CreateChild(root, "WarmStoneShelf", PrimitiveType.Cylinder,
                center + new Vector3(-7f, 0.025f, -2f), new Vector3(7.5f, 0.045f, 5.4f),
                PresentationMaterials.RockyLight);
            shelfA.transform.rotation = Quaternion.Euler(0f, 18f, 0f);
            var shelfB = PresentationPrimitives.CreateChild(root, "DarkStoneShelf", PrimitiveType.Cylinder,
                center + new Vector3(7f, 0.032f, 4f), new Vector3(6.2f, 0.052f, 4.4f),
                PresentationMaterials.RockyDark);
            shelfB.transform.rotation = Quaternion.Euler(0f, -23f, 0f);
            var shelfC = PresentationPrimitives.CreateChild(root, "GravelShelf", PrimitiveType.Cylinder,
                center + new Vector3(4f, 0.022f, -10f), new Vector3(5.5f, 0.038f, 3.6f),
                PresentationMaterials.RockyLight);
            shelfC.transform.rotation = Quaternion.Euler(0f, 42f, 0f);

            // Low lichen mats add life and color without reading as food resources.
            for (var i = 0; i < 9; i++)
            {
                var angle = i / 9f * Mathf.PI * 2f;
                PresentationPrimitives.CreateChild(root, "LichenMat", PrimitiveType.Sphere,
                    center + new Vector3(Mathf.Cos(angle) * (7f + i % 3), 0.07f, Mathf.Sin(angle) * (5f + i % 2)),
                    new Vector3(0.55f + (i % 2) * 0.25f, 0.035f, 0.38f), PresentationMaterials.Lichen);
            }
        }

        static void CreateStoneArch(Transform parent, Vector3 position)
        {
            var root = new GameObject("WeatheredStoneArch");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, -28f, 0f);
            SimulationLayers.Apply(root, SimulationLayers.Decor);
            CreateArchPillar(root.transform, "LeftPillar", new Vector3(-1.65f, 0f, 0f), -5f);
            CreateArchPillar(root.transform, "RightPillar", new Vector3(1.65f, 0f, 0f), 7f);
            var lintel = PresentationPrimitives.CreateChild(root.transform, "Lintel", PrimitiveType.Cube,
                new Vector3(0f, 3.25f, 0f), new Vector3(4.4f, 0.72f, 1.05f), PresentationMaterials.RockyLight);
            lintel.transform.localRotation = Quaternion.Euler(0f, 0f, -3f);
        }

        static void CreateArchPillar(Transform parent, string name, Vector3 localPosition, float lean)
        {
            var pillar = new GameObject(name);
            pillar.transform.SetParent(parent, false);
            pillar.transform.localPosition = localPosition;
            pillar.transform.localRotation = Quaternion.Euler(0f, 0f, lean);
            SimulationLayers.Apply(pillar, SimulationLayers.Decor);
            PresentationPrimitives.CreateChild(pillar.transform, "Stone", PrimitiveType.Cube,
                new Vector3(0f, 1.45f, 0f), new Vector3(1.1f, 2.9f, 1.05f), PresentationMaterials.RockyDark);
            AddBoxProxy(pillar, new Vector3(1.15f, 2.9f, 1.1f));
        }

        static void CreateQuartzCluster(Transform parent, Vector3 position, float scale)
        {
            var root = new GameObject("QuartzOutcrop");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, (position.x * 17f + position.z * 11f) % 360f, 0f);
            SimulationLayers.Apply(root, SimulationLayers.Decor);
            for (var i = 0; i < 5; i++)
            {
                var shard = PresentationPrimitives.CreateChild(root.transform, "MineralShard", PrimitiveType.Cube,
                    new Vector3((i - 2) * 0.28f * scale, (0.35f + i * 0.11f) * scale, (i % 2) * 0.24f * scale),
                    new Vector3(0.18f * scale, (0.7f + i * 0.16f) * scale, 0.18f * scale), PresentationMaterials.Quartz);
                shard.transform.localRotation = Quaternion.Euler(i % 2 == 0 ? -12f : 14f, i * 31f, i * 4f);
            }
        }

        static void BuildRockyLandmarks(Transform parent)
        {
            var root = Folder(parent, "RockyLandmarks");
            CreateHoodoo(root, DemoBiomeLayout.RockyCenter + new Vector3(-12f, 0f, -5f), 1.1f, 12f);
            CreateHoodoo(root, DemoBiomeLayout.RockyCenter + new Vector3(11f, 0f, -8f), 0.82f, -18f);
            CreateHoodoo(root, DemoBiomeLayout.RockyCenter + new Vector3(2f, 0f, 12f), 0.7f, 28f);
            CreateRockCairn(root, DemoBiomeLayout.RockyCenter + new Vector3(-2f, 0f, -11f));
            CreateRockCairn(root, DemoBiomeLayout.RockyCenter + new Vector3(12f, 0f, 1f));

            // A shallow winding wash breaks up the large brown surface without adding
            // another water resource or blocking animal paths.
            for (var i = 0; i < 5; i++)
            {
                var wash = PresentationPrimitives.CreateChild(root, "DryWash", PrimitiveType.Cylinder,
                    DemoBiomeLayout.RockyCenter + new Vector3(-8f + i * 3.4f, 0.018f, 6f - i * 1.8f),
                    new Vector3(3.5f, 0.024f, 1.2f), PresentationMaterials.RockyGravel);
                wash.transform.rotation = Quaternion.Euler(0f, -29f + i * 2f, 0f);
            }

            for (var i = 0; i < 16; i++)
            {
                var angle = i * 2.399963f;
                var radius = 5.5f + (i % 5) * 3.2f;
                var position = DemoBiomeLayout.RockyCenter
                    + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                CreateRockyShrub(root, position, 0.55f + (i % 4) * 0.11f);
            }
        }

        static void CreateHoodoo(Transform parent, Vector3 position, float scale, float yaw)
        {
            var root = new GameObject("WeatheredHoodoo");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            SimulationLayers.Apply(root, SimulationLayers.Decor);
            PresentationPrimitives.CreateChild(root.transform, "LowerColumn", PrimitiveType.Cube,
                new Vector3(0f, 0.8f * scale, 0f), new Vector3(1.35f, 1.6f, 1.15f) * scale,
                PresentationMaterials.RockyDark);
            var upper = PresentationPrimitives.CreateChild(root.transform, "UpperColumn", PrimitiveType.Cube,
                new Vector3(0.12f * scale, 2.05f * scale, 0f), new Vector3(0.9f, 1.15f, 0.82f) * scale,
                PresentationMaterials.RockyLight);
            upper.transform.localRotation = Quaternion.Euler(0f, 17f, 5f);
            PresentationPrimitives.CreateChild(root.transform, "Capstone", PrimitiveType.Sphere,
                new Vector3(0f, 2.85f * scale, 0f), new Vector3(1.55f, 0.42f, 1.25f) * scale,
                PresentationMaterials.Rocky);
            AddBoxProxy(root, new Vector3(1.45f, 3.25f, 1.3f) * scale);
        }

        static void CreateRockyShrub(Transform parent, Vector3 position, float scale)
        {
            var root = new GameObject("RockyJuniper");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            SimulationLayers.Apply(root, SimulationLayers.Decor);
            PresentationPrimitives.CreateChild(root.transform, "Stem", PrimitiveType.Cylinder,
                new Vector3(0f, 0.24f * scale, 0f), new Vector3(0.10f, 0.24f, 0.10f) * scale,
                PresentationMaterials.PlantDepleted);
            PresentationPrimitives.CreateChild(root.transform, "Crown", PrimitiveType.Sphere,
                new Vector3(0f, 0.58f * scale, 0f), new Vector3(0.85f, 0.38f, 0.7f) * scale,
                PresentationMaterials.Forest);
            PresentationPrimitives.CreateChild(root.transform, "Lichen", PrimitiveType.Sphere,
                new Vector3(0.25f * scale, 0.7f * scale, 0f), new Vector3(0.32f, 0.12f, 0.25f) * scale,
                PresentationMaterials.Lichen);
        }

        static bool InsideBiomeCore(Vector3 position)
        {
            return (position - DemoBiomeLayout.ForestCenter).sqrMagnitude < 25f * 25f
                || (position - DemoBiomeLayout.WetlandCenter).sqrMagnitude < 24f * 24f
                || (position - DemoBiomeLayout.RockyCenter).sqrMagnitude < 22f * 22f;
        }

        static bool NearWater(Vector3 position, float clearance)
        {
            var sites = EcosystemWorldLayout.WaterSites;
            for (var i = 0; i < sites.Count; i++)
            {
                var delta = position - sites[i].Position;
                delta.y = 0f;
                if (delta.sqrMagnitude < clearance * clearance)
                {
                    return true;
                }
            }
            return false;
        }

        static bool NearMainTrail(Vector3 position, float clearance)
        {
            var meadowDistance = new Vector3(position.x - 11f, 0f, position.z).magnitude;
            return DistanceToSegment(position, new Vector3(7f, 0f, 0f), new Vector3(-25f, 0f, 46f)) < clearance
                || DistanceToSegment(position, new Vector3(3f, 0f, -2f), new Vector3(-42f, 0f, -29f)) < clearance
                || DistanceToSegment(position, new Vector3(8f, 0f, -4f), new Vector3(39f, 0f, -33f)) < clearance
                || Mathf.Abs(meadowDistance - 13f) < clearance;
        }

        static float DistanceToSegment(Vector3 point, Vector3 start, Vector3 end)
        {
            var segment = end - start;
            var t = Mathf.Clamp01(Vector3.Dot(point - start, segment) / Mathf.Max(0.001f, segment.sqrMagnitude));
            return Vector3.Distance(point, start + segment * t);
        }

        static void SpawnTreeRing(
            Transform parent,
            Vector3 center,
            float radius,
            int count,
            float gap,
            System.Random rng,
            PresentationAssetCatalog assets)
        {
            for (var i = 0; i < count; i++)
            {
                var t = i / (float)count;
                if (t > 0.35f && t < 0.35f + gap)
                {
                    continue;
                }

                var angle = t * Mathf.PI * 2f;
                var dist = radius * Rand(rng, 0.72f, 1.05f);
                SpawnTree(
                    parent,
                    center + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist),
                    Rand(rng, 0.85f, 1.25f),
                    rng,
                    assets);
            }
        }

        static void SpawnTree(
            Transform parent,
            Vector3 position,
            float scale,
            System.Random rng,
            PresentationAssetCatalog assets)
        {
            var imported = SpawnImported(assets != null ? assets.ForestTrees : null, parent, position, scale, rng);
            if (imported != null)
            {
                AddCapsuleProxy(imported, Mathf.Max(0.32f, scale * 0.42f), Mathf.Max(1.8f, scale * 3f));
                return;
            }

            var root = new GameObject("Tree");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            SimulationLayers.Apply(root, SimulationLayers.Decor);
            PresentationPrimitives.CreateChild(
                root.transform, "Trunk", PrimitiveType.Cylinder,
                new Vector3(0f, 0.8f * scale, 0f), new Vector3(0.22f * scale, 0.8f * scale, 0.22f * scale),
                PresentationMaterials.PlantDepleted);
            PresentationPrimitives.CreateChild(
                root.transform, "Canopy", PrimitiveType.Sphere,
                new Vector3(0f, 1.7f * scale, 0f), new Vector3(1.4f * scale, 1.1f * scale, 1.4f * scale),
                PresentationMaterials.Forest);
            AddCapsuleProxy(root, Mathf.Max(0.32f, scale * 0.42f), Mathf.Max(1.8f, scale * 2.8f));
        }

        static void SpawnRock(
            Transform parent,
            Vector3 position,
            float scale,
            System.Random rng,
            PresentationAssetCatalog assets)
        {
            var imported = SpawnImported(assets != null ? assets.Rocks : null, parent, position, scale, rng);
            if (imported == null)
            {
                LandmarkRock(parent, position, scale);
            }
            else AddBoxProxy(imported, new Vector3(scale * 1.15f, scale * 0.9f, scale));
        }

        static GameObject SpawnImported(
            GameObject[] prefabs,
            Transform parent,
            Vector3 position,
            float scale,
            System.Random rng)
        {
            if (prefabs == null || prefabs.Length == 0)
            {
                return null;
            }

            var prefab = prefabs[rng.Next(prefabs.Length)];
            if (prefab == null)
            {
                return null;
            }

            var rotation = Quaternion.Euler(0f, Rand(rng, 0f, 360f), 0f);
            var instance = ImportedVisualUtility.Instantiate(prefab, parent, position, rotation, scale);
            if (instance == null)
            {
                return null;
            }

            instance.transform.position = position;
            instance.name = prefab.name;
            return instance;
        }

        static void Reed(Transform parent, Vector3 position)
        {
            var root = new GameObject("Reed");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            SimulationLayers.Apply(root, SimulationLayers.Decor);
            PresentationPrimitives.CreateChild(
                root.transform, "Stem", PrimitiveType.Cylinder,
                new Vector3(0f, 0.45f, 0f), new Vector3(0.06f, 0.45f, 0.06f),
                PresentationMaterials.Wetland);
        }

        static void LandmarkRock(Transform parent, Vector3 position, float scale)
        {
            var root = new GameObject("Rock");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            SimulationLayers.Apply(root, SimulationLayers.Decor);
            PresentationPrimitives.CreateChild(
                root.transform, "Boulder", PrimitiveType.Cube,
                new Vector3(0f, 0.35f * scale, 0f), new Vector3(scale, 0.7f * scale, scale * 0.8f),
                PresentationMaterials.Rocky);
            AddBoxProxy(root, new Vector3(scale * 1.15f, scale * 0.9f, scale));
        }

        static void BuildObstacleProxies(Transform worldRoot)
        {
            var root = Folder(worldRoot, "LandmarkObstacleProxies");
            if (root.childCount > 0) return;
            var positions = new[]
            {
                DemoBiomeLayout.ForestCenter + new Vector3(-10f, 0f, -5f),
                DemoBiomeLayout.ForestCenter + new Vector3(-4f, 0f, 9f),
                DemoBiomeLayout.ForestCenter + new Vector3(5f, 0f, -10f),
                DemoBiomeLayout.ForestCenter + new Vector3(10f, 0f, 5f),
                DemoBiomeLayout.ForestCenter + new Vector3(15f, 0f, -2f),
                DemoBiomeLayout.ForestCenter + new Vector3(-15f, 0f, 7f),
                DemoBiomeLayout.WetlandCenter + new Vector3(-11f, 0f, 7f),
                DemoBiomeLayout.WetlandCenter + new Vector3(13f, 0f, 8f)
            };
            for (var i = 0; i < positions.Length; i++)
            {
                var proxy = new GameObject("TreeTrunkObstacle_" + i);
                proxy.transform.SetParent(root, false);
                proxy.transform.position = positions[i];
                AddCapsuleProxy(proxy, i < 6 ? 0.72f : 0.58f, i < 6 ? 4.2f : 3.4f);
            }
        }

        static void AddCapsuleProxy(GameObject root, float radius, float height)
        {
            if (root == null || root.GetComponent<Collider>() != null) return;
            SimulationLayers.Apply(root, SimulationLayers.Decor);
            var collider = root.AddComponent<CapsuleCollider>();
            collider.radius = radius;
            collider.height = Mathf.Max(radius * 2f, height);
            collider.center = Vector3.up * collider.height * 0.5f;
        }

        static void AddBoxProxy(GameObject root, Vector3 size)
        {
            if (root == null || root.GetComponent<Collider>() != null) return;
            SimulationLayers.Apply(root, SimulationLayers.Decor);
            var collider = root.AddComponent<BoxCollider>();
            collider.size = size;
            collider.center = Vector3.up * size.y * 0.5f;
        }

        static void Shrub(Transform parent, Vector3 position)
        {
            var root = new GameObject("Shrub");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            SimulationLayers.Apply(root, SimulationLayers.Decor);
            PresentationPrimitives.CreateChild(
                root.transform, "Foliage", PrimitiveType.Sphere,
                new Vector3(0f, 0.28f, 0f), new Vector3(0.5f, 0.35f, 0.5f),
                PresentationMaterials.Grassland);
        }

        static void Hill(Transform parent, Vector3 position, float scale)
        {
            var root = new GameObject("Hill");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            SimulationLayers.Apply(root, SimulationLayers.Decor);
            PresentationPrimitives.CreateChild(
                root.transform, "Mound", PrimitiveType.Sphere,
                new Vector3(0f, -0.35f, 0f), new Vector3(scale, 3.2f, scale),
                PresentationMaterials.BiomeEdge(BiomeKind.Forest));
        }

        static Transform Folder(Transform worldRoot, string name)
        {
            var existing = worldRoot.Find(name);
            if (existing != null)
            {
                return existing;
            }

            var go = new GameObject(name);
            go.transform.SetParent(worldRoot, false);
            SimulationLayers.Apply(go, SimulationLayers.Decor);
            return go.transform;
        }

        static Vector3 OffsetInRadius(System.Random rng, Vector3 center, float radius)
        {
            var angle = (float)(rng.NextDouble() * System.Math.PI * 2.0);
            var dist = (float)System.Math.Sqrt(rng.NextDouble()) * radius;
            return center + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
        }

        static float Rand(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }
    }
}
