using UnityEngine;
using EvoLife.Environment;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Stylized water visual. Drinking still uses <see cref="WaterSource"/> / ResourceRegistry.
    /// Geometry is a flat disc; the collider is a trigger so it does not block locomotion.
    /// </summary>
    public sealed class WaterPresentation : MonoBehaviour
    {
        [SerializeField] Transform visualRoot;
        [SerializeField] Renderer surfaceRenderer;
        bool visualsReady;
        Vector3 normalScale = Vector3.one;
        MaterialPropertyBlock propertyBlock;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        void Awake()
        {
            EnsureVisuals();
        }

        public void EnsureVisuals()
        {
            if (visualsReady && visualRoot != null)
            {
                return;
            }

            visualRoot = PresentationPrimitives.EnsureVisualRoot(transform);
            if (visualRoot == null)
            {
                return;
            }

            if (visualRoot.childCount == 0)
            {
                PresentationPrimitives.CreateChild(
                    visualRoot, "Shore", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.005f, 0f), new Vector3(2.72f, 0.018f, 2.72f),
                    PresentationMaterials.WaterShore);
                var disc = PresentationPrimitives.CreateChild(
                    visualRoot, "Surface", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.04f, 0f), new Vector3(2.42f, 0.026f, 2.42f),
                    PresentationMaterials.Water);
                disc.transform.localRotation = Quaternion.identity;
                surfaceRenderer = disc.GetComponent<Renderer>();
                PresentationPrimitives.CreateChild(
                    visualRoot, "SunGlint", PrimitiveType.Sphere,
                    new Vector3(-0.38f, 0.085f, 0.24f), new Vector3(0.58f, 0.018f, 0.22f),
                    PresentationMaterials.WaterHighlight);
                AddLilypad(visualRoot, new Vector3(0.62f, 0.09f, -0.36f), 0.24f);
                AddLilypad(visualRoot, new Vector3(-0.78f, 0.09f, -0.42f), 0.18f);
            }
            else if (surfaceRenderer == null) surfaceRenderer = visualRoot.GetComponentInChildren<Renderer>();

            var trigger = GetComponent<SphereCollider>();
            if (trigger == null)
            {
                trigger = gameObject.AddComponent<SphereCollider>();
            }

            trigger.isTrigger = true;
            trigger.center = Vector3.zero;
            trigger.radius = 1.3f;
            var signature = Mathf.Abs(Mathf.Sin(transform.position.x * 0.173f + transform.position.z * 0.317f));
            visualRoot.localRotation = Quaternion.Euler(0f, signature * 137f, 0f);
            visualRoot.localScale = new Vector3(
                Mathf.Lerp(0.92f, 1.28f, signature),
                1f,
                Mathf.Lerp(1.12f, 0.84f, signature));
            normalScale = visualRoot.localScale;
            visualsReady = true;
        }

        static void AddLilypad(Transform parent, Vector3 position, float scale)
        {
            PresentationPrimitives.CreateChild(
                parent, "Lilypad", PrimitiveType.Sphere, position,
                new Vector3(scale, 0.025f, scale * 0.82f), PresentationMaterials.PlantHealthy);
        }

        public void SetDrought(bool active)
        {
            EnsureVisuals();
            if (visualRoot == null) return;
            visualRoot.localScale = active
                ? new Vector3(normalScale.x * 0.78f, normalScale.y * 0.55f, normalScale.z * 0.78f)
                : normalScale;
            if (surfaceRenderer == null) return;
            if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();
            surfaceRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(ColorId, active
                ? new Color(0.28f, 0.48f, 0.50f, 0.82f)
                : PresentationPalette.Water);
            surfaceRenderer.SetPropertyBlock(propertyBlock);
        }
    }
}
