using UnityEngine;

namespace EvoLife.Presentation
{
    /// <summary>Fades the live creature mesh out so the carcass clone does not double-render.</summary>
    public sealed class DeathVisualFade : MonoBehaviour
    {
        static readonly int ColorId = Shader.PropertyToID("_Color");

        float duration = 0.35f;
        float elapsed;
        Renderer[] renderers;
        Color[] baseColors;
        MaterialPropertyBlock block;

        public void Begin(float seconds)
        {
            duration = seconds > 0.05f ? seconds : 0.35f;
            renderers = GetComponentsInChildren<Renderer>(true);
            baseColors = new Color[renderers.Length];
            block = new MaterialPropertyBlock();
            for (var i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                renderer.GetPropertyBlock(block);
                baseColors[i] = block.HasColor(ColorId)
                    ? block.GetColor(ColorId)
                    : renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty(ColorId)
                        ? renderer.sharedMaterial.GetColor(ColorId)
                        : Color.white;
            }

            elapsed = 0f;
            enabled = true;
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            var alpha = 1f - Mathf.Clamp01(elapsed / duration);
            for (var i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                var tinted = baseColors[i];
                tinted.a *= alpha;
                renderer.GetPropertyBlock(block);
                block.SetColor(ColorId, tinted);
                renderer.SetPropertyBlock(block);
            }

            if (elapsed < duration)
            {
                return;
            }

            gameObject.SetActive(false);
            enabled = false;
        }
    }
}
