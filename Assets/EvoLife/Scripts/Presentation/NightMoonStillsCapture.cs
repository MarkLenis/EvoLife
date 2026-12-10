using System.Collections;
using System.IO;
using UnityEngine;
using EvoLife.Environment;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Play Mode / standalone clock stills. Activated only by -evolifeNightStills.
    /// </summary>
    public sealed class NightMoonStillsCapture : MonoBehaviour
    {
        string outputDirectory;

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
            var deadline = Time.realtimeSinceStartup + 30f;
            DayNightManager dayNight = null;
            EcosystemCameraDirector cameras = null;
            while (Time.realtimeSinceStartup < deadline)
            {
                dayNight = Object.FindAnyObjectByType<DayNightManager>();
                cameras = Object.FindAnyObjectByType<EcosystemCameraDirector>();
                if (dayNight != null && cameras != null) break;
                yield return new WaitForSecondsRealtime(0.25f);
            }
            if (dayNight == null || cameras == null)
            {
                Debug.LogError("EVOLIFE_NIGHT_STILLS_FAIL reason=missing_systems");
                WriteDone(false);
                yield break;
            }

            var showcase = GameObject.Find("ProfessorShowcase");
            if (showcase != null) showcase.SetActive(false);

            cameras.ShowOverview();
            yield return new WaitForSecondsRealtime(2f);

            yield return Snap(dayNight, 0.25f, "01-noon-overview.png");
            yield return Snap(dayNight, 0.50f, "02-dusk-overview.png");
            yield return Snap(dayNight, 0.75f, "03-midnight-overview.png");

            if (cameras.ShowHerd())
            {
                yield return new WaitForSecondsRealtime(2.5f);
                yield return CaptureFile("04-midnight-herd.png");
            }

            var lamp = FindWarmLocalLight();
            if (lamp != null)
            {
                var cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
                if (cam != null)
                {
                    var look = lamp.transform.position;
                    cam.transform.position = look + new Vector3(6.5f, 3.2f, -7.5f);
                    cam.transform.LookAt(look + Vector3.up * 0.4f);
                }
                yield return new WaitForSecondsRealtime(1.5f);
                yield return CaptureFile("05-midnight-lamp.png");
            }
            else
            {
                Debug.LogWarning("EVOLIFE_NIGHT_STILLS_NO_LAMP");
            }

            Debug.Log("EVOLIFE_NIGHT_STILLS_COMPLETE directory=" + outputDirectory);
            WriteDone(true);
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(0);
        }

        IEnumerator Snap(DayNightManager dayNight, float t, string fileName)
        {
            dayNight.JumpToNormalizedTime(t);
            yield return new WaitForSecondsRealtime(1.6f);
            yield return CaptureFile(fileName);
        }

        IEnumerator CaptureFile(string fileName)
        {
            yield return new WaitForEndOfFrame();
            var path = Path.Combine(outputDirectory, fileName);
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Debug.Log("EVOLIFE_NIGHT_STILLS_FRAME path=" + path + " bytes=" + new FileInfo(path).Length);
            }
            finally
            {
                Object.Destroy(texture);
            }
        }

        static Light FindWarmLocalLight()
        {
            var lights = Object.FindObjectsByType<Light>();
            Light best = null;
            var bestScore = 0f;
            for (var i = 0; i < lights.Length; i++)
            {
                var light = lights[i];
                if (light == null || !light.enabled) continue;
                if (light.type != LightType.Point && light.type != LightType.Spot) continue;
                if (light.name == DayNightLightingPresenter.MoonLightName) continue;
                var score = light.intensity * (light.color.r + 0.1f);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = light;
                }
            }
            return best;
        }

        void WriteDone(bool ok)
        {
            File.WriteAllText(Path.Combine(outputDirectory, "DONE.txt"), ok ? "ok" : "fail");
        }
    }
}
