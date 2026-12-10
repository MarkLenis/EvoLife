using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EvoLife.Presentation
{
    /// <summary>Creates a restrained runtime volume for readable presentation color.</summary>
    public sealed class PresentationPostProcessing : MonoBehaviour
    {
        VolumeProfile runtimeProfile;

        void Awake()
        {
            if (Application.isBatchMode) { enabled = false; return; }
            runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            runtimeProfile.name = "EvoLife Presentation Volume (Runtime)";

            var color = runtimeProfile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.26f);
            color.contrast.Override(11f);
            color.saturation.Override(10f);

            var whiteBalance = runtimeProfile.Add<WhiteBalance>(true);
            whiteBalance.temperature.Override(7f);
            whiteBalance.tint.Override(-3f);

            // Cool the shaded side and warm the lit side. This is what sells depth on flat
            // toon ramps, and it costs nothing at runtime.
            var grading = runtimeProfile.Add<ShadowsMidtonesHighlights>(true);
            grading.shadows.Override(new Vector4(0.94f, 0.98f, 1.10f, 0f));
            grading.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
            grading.highlights.Override(new Vector4(1.05f, 1.01f, 0.94f, 0f));

            var bloom = runtimeProfile.Add<Bloom>(true);
            bloom.intensity.Override(0.24f);
            bloom.threshold.Override(1.02f);
            bloom.scatter.Override(0.62f);

            // Just enough falloff to settle the eye on the valley without reading as a filter.
            var vignette = runtimeProfile.Add<Vignette>(true);
            vignette.intensity.Override(0.19f);
            vignette.smoothness.Override(0.55f);
            vignette.rounded.Override(false);

            var tonemapping = runtimeProfile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            var volume = GetComponent<Volume>() ?? gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = runtimeProfile;

            var camera = Camera.main;
            if (camera != null)
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        void OnDestroy()
        {
            if (runtimeProfile != null) Destroy(runtimeProfile);
        }
    }
}
