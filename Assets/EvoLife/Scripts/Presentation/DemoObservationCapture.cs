using System.Collections;
using System.IO;
using UnityEngine;
using EvoLife.AI;
using EvoLife.Common;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Optional command-line visual audit for standalone demo builds. It is inert unless
    /// explicitly configured and is never created in training or ordinary presentation runs.
    /// </summary>
    public sealed class DemoObservationCapture : MonoBehaviour
    {
        string outputDirectory;
        EcosystemCameraDirector cameras;

        public void Configure(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory)) return;
            outputDirectory = Path.GetFullPath(directory);
            Directory.CreateDirectory(outputDirectory);
            Application.runInBackground = true;
            StartCoroutine(CaptureSequence());
        }

        IEnumerator CaptureSequence()
        {
            yield return new WaitForSecondsRealtime(4f);
            cameras = Object.FindAnyObjectByType<EcosystemCameraDirector>();
            if (cameras == null)
            {
                Debug.LogError("EVOLIFE_CAPTURE_FAIL reason=no_camera_director");
                yield break;
            }

            cameras.ShowOverview();
            yield return new WaitForSecondsRealtime(3f);
            Capture("01-overview.png");
            yield return new WaitForSecondsRealtime(1f);

            // Keep one evidence/HUD frame, then expose the whole world for visual review.
            var showcase = GameObject.Find("ProfessorShowcase");
            if (showcase != null) showcase.SetActive(false);

            cameras.ShowBiome(Common.BiomeKind.Rocky);
            yield return new WaitForSecondsRealtime(3f);
            Capture("02-rocky-biome.png");
            yield return new WaitForSecondsRealtime(1f);

            cameras.ShowHerd();
            yield return new WaitForSecondsRealtime(3f);
            Capture("03-herd-movement.png");
            yield return new WaitForSecondsRealtime(1f);

            if (cameras.ShowHunt())
            {
                yield return new WaitForSecondsRealtime(3f);
                Capture("04-active-hunt.png");
            }
            else
            {
                cameras.ShowOverview();
                yield return new WaitForSecondsRealtime(2f);
                Capture("04-population-allocation.png");
            }

            var sleepDeadline = Time.realtimeSinceStartup + 35f;
            Transform sleeper = null;
            while (sleeper == null && Time.realtimeSinceStartup < sleepDeadline)
            {
                var candidates = Object.FindObjectsByType<EcologicalIntentController>();
                for (var i = 0; i < candidates.Length; i++)
                {
                    if (candidates[i] != null && candidates[i].SleepPhase == SleepPhase.Sleeping)
                    {
                        sleeper = candidates[i].transform;
                        break;
                    }
                }
                if (sleeper == null) yield return new WaitForSecondsRealtime(0.5f);
            }
            if (sleeper != null)
            {
                cameras.FollowAnimal(sleeper);
                yield return new WaitForSecondsRealtime(2.5f);
                Capture("05-natural-sleep.png");
            }
            else Debug.LogWarning("EVOLIFE_CAPTURE_SLEEP_MISSED reason=no_natural_sleeper");

            yield return new WaitForSecondsRealtime(2f);
            Debug.Log("EVOLIFE_CAPTURE_COMPLETE directory=" + outputDirectory);
            Application.Quit(0);
        }

        void Capture(string fileName)
        {
            var path = Path.Combine(outputDirectory, fileName);
            ScreenCapture.CaptureScreenshot(path, 1);
            Debug.Log("EVOLIFE_CAPTURE_FRAME path=" + path);
        }
    }
}
