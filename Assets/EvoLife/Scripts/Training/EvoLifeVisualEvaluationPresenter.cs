using System.Collections;
using System.IO;
using UnityEngine;
using EvoLife.Environment;
using EvoLife.Presentation;
using EvoLife.Simulation;
using EvoLife.UI;

namespace EvoLife.Training
{
    /// <summary>
    /// Adds presentation-only geometry, lighting, camera controls, and an evaluation HUD
    /// to the same runtime arena used by headless training and evaluation.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class EvoLifeVisualEvaluationPresenter : MonoBehaviour
    {
        SimulationClock clock;
        PopulationTracker population;
        ResourceManager resources;
        int stage;
        int seed;
        string screenshotPath;
        GUIStyle hudStyle;
        SeasonManager seasons;

        public void Configure(
            SimulationClock simulationClock,
            PopulationTracker populationTracker,
            ResourceManager resourceManager,
            int curriculumStage,
            int randomSeed,
            string screenshotOutputPath)
        {
            clock = simulationClock;
            population = populationTracker;
            resources = resourceManager;
            stage = curriculumStage;
            seed = randomSeed;
            screenshotPath = screenshotOutputPath;
            seasons = FindFirstObjectByType<SeasonManager>();
        }

        IEnumerator Start()
        {
            // EcosystemManager places resources and spawns founders in Start.
            yield return null;
            CreateLighting();
            CreateCamera();
            BuildProductionWorld();
            Debug.Log("EvoLife visual evaluation view ready.");
            if (!string.IsNullOrWhiteSpace(screenshotPath))
            {
                yield return new WaitForSecondsRealtime(1f);
                Capture(screenshotPath);
                // Short evaluations retain the original three captures. Longer ecology
                // evaluations additionally show summer, autumn migration, and winter.
                var checkpoints = new[] { 30f, 75f, 110f, 320f, 620f, 920f };
                for (var i = 0; i < checkpoints.Length; i++)
                {
                    while (clock != null && clock.SimulationTimeSeconds < checkpoints[i])
                        yield return null;
                    if (clock == null) yield break;
                    var timedPath = Path.Combine(
                        Path.GetDirectoryName(Path.GetFullPath(screenshotPath)) ?? "",
                        Path.GetFileNameWithoutExtension(screenshotPath)
                            + "-t" + checkpoints[i].ToString("000")
                            + Path.GetExtension(screenshotPath));
                    Capture(timedPath);
                    yield return null;
                }
            }
        }

        static void Capture(string output)
        {
            var fullPath = Path.GetFullPath(output);
            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            ScreenCapture.CaptureScreenshot(fullPath);
            Debug.Log("EvoLife visual evaluation screenshot: " + fullPath);
        }

        void BuildProductionWorld()
        {
            resources?.EnsurePlaced();
            var world = new GameObject("WorldPresentation").transform;
            world.SetParent(transform, false);
            var ground = gameObject.AddComponent<BiomeGroundPresenter>();
            var builder = gameObject.AddComponent<PresentationWorldBuilder>();
            builder.Bind(resources, world, ground, null);
            builder.Build();
            var seasonalVisuals = gameObject.AddComponent<SeasonPresentationAdapter>();
            seasonalVisuals.Bind(seasons, ground, FindFirstObjectByType<Light>());
            gameObject.AddComponent<RuntimeBiomeNavMesh>().BuildNow();
        }

        void CreateLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.62f, 0.70f);
            var sunObject = new GameObject("EvaluationSun");
            sunObject.transform.SetParent(transform, false);
            sunObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.84f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
        }

        void CreateCamera()
        {
            if (Camera.main != null)
            {
                return;
            }

            var cameraObject = new GameObject("EvaluationCamera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(transform, false);
            var position = DemoBiomeLayout.EcologyCameraPosition;
            cameraObject.transform.position = position;
            cameraObject.transform.rotation = Quaternion.LookRotation(
                (Vector3.zero - position).normalized,
                Vector3.up);
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.42f, 0.67f, 0.86f);
            camera.fieldOfView = 58f;
            camera.farClipPlane = 400f;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<DesktopCameraController>();
            cameraObject.AddComponent<EcosystemCameraDirector>();
        }

        void OnGUI()
        {
            if (clock == null || population == null)
            {
                return;
            }

            if (hudStyle == null)
            {
                hudStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.UpperLeft,
                    fontSize = 17,
                    padding = new RectOffset(14, 14, 10, 10)
                };
                hudStyle.normal.textColor = Color.white;
            }

            var text = "EvoLife frozen-policy evaluation"
                + "\nStage " + stage + "   Seed " + seed
                + "\nSimulation: " + clock.SimulationTimeSeconds.ToString("0.0") + " s"
                + "   Season: " + (seasons != null ? seasons.Season.ToString() : "Unknown")
                + "\nPrey: " + population.HerbivoreCount
                + "   Predators: " + population.PredatorCount
                + "\n\nWASD: move   RMB: look   Mouse wheel: zoom"
                + "\nShift: faster   +/-: camera speed";
            text += "\nF1 overview  F2 free  F3 animal  F4 herd  F5 hunt";
            GUI.Box(new Rect(16f, 16f, 520f, 185f), text, hudStyle);
        }
    }
}
