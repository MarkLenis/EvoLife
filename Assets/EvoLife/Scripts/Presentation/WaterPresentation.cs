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
        Transform[] lilypads;
        Vector3[] lilypadOrigins;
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
                // Concentric banks read as a real pond edge instead of one hard cyan rim:
                // damp earth, then a grassy shore, then shallows, then open water.
                PresentationPrimitives.CreateChild(
                    visualRoot, "MudFlat", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.001f, 0f), new Vector3(3.34f, 0.012f, 3.34f),
                    PresentationMaterials.WaterMud);
                PresentationPrimitives.CreateChild(
                    visualRoot, "Shore", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.005f, 0f), new Vector3(2.86f, 0.018f, 2.86f),
                    PresentationMaterials.WaterShore);
                PresentationPrimitives.CreateChild(
                    visualRoot, "Shallows", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.026f, 0f), new Vector3(2.60f, 0.020f, 2.60f),
                    PresentationMaterials.WaterShallow);
                var disc = PresentationPrimitives.CreateChild(
                    visualRoot, "Surface", PrimitiveType.Cylinder,
                    new Vector3(0f, 0.046f, 0f), new Vector3(2.34f, 0.026f, 2.34f),
                    PresentationMaterials.Water);
                disc.transform.localRotation = Quaternion.identity;
                surfaceRenderer = disc.GetComponent<Renderer>();
                PresentationPrimitives.CreateChild(
                    visualRoot, "SunGlint", PrimitiveType.Sphere,
                    new Vector3(-0.34f, 0.086f, 0.26f), new Vector3(0.62f, 0.014f, 0.12f),
                    PresentationMaterials.WaterHighlight);
                PresentationPrimitives.CreateChild(
                    visualRoot, "SunGlintTrail", PrimitiveType.Sphere,
                    new Vector3(0.18f, 0.086f, 0.52f), new Vector3(0.34f, 0.014f, 0.08f),
                    PresentationMaterials.WaterHighlight);
                AddLilypad(visualRoot, new Vector3(0.62f, 0.09f, -0.36f), 0.24f);
                AddLilypad(visualRoot, new Vector3(-0.78f, 0.09f, -0.42f), 0.18f);
                AddLilypad(visualRoot, new Vector3(-0.24f, 0.09f, 0.74f), 0.21f);
                AddBankDetail(visualRoot);
            }
            else if (surfaceRenderer == null) surfaceRenderer = visualRoot.GetComponentInChildren<Renderer>();

            ConfigureShadowModes();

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
            CacheLilypads();
            visualsReady = true;
        }

        void ConfigureShadowModes()
        {
            if (visualRoot == null) return;
            var renderers = visualRoot.GetComponentsInChildren<Renderer>(true);
            for (var i = 0; i < renderers.Length; i++)
            {
                var item = renderers[i];
                var transparentDetail = item.name == "Surface"
                    || item.name == "Shallows"
                    || item.name == "SunGlint"
                    || item.name == "SunGlintTrail"
                    || item.name == "MudFlat";
                item.shadowCastingMode = transparentDetail
                    ? UnityEngine.Rendering.ShadowCastingMode.Off
                    : UnityEngine.Rendering.ShadowCastingMode.On;
                item.receiveShadows = true;
            }
        }

        static void AddLilypad(Transform parent, Vector3 position, float scale)
        {
            PresentationPrimitives.CreateChild(
                parent, "Lilypad", PrimitiveType.Sphere, position,
                new Vector3(scale, 0.025f, scale * 0.82f), PresentationMaterials.PlantHealthy);
        }

        /// <summary>Reed tufts and a couple of wet stones so the bank has a silhouette from a
        /// ground-level camera. Purely decorative: no colliders, no resource nodes.</summary>
        static void AddBankDetail(Transform parent)
        {
            var reeds = new[]
            {
                new Vector3(1.28f, 0f, 0.42f), new Vector3(-1.12f, 0f, 0.86f),
                new Vector3(0.34f, 0f, -1.34f), new Vector3(-1.31f, 0f, -0.52f),
                new Vector3(0.96f, 0f, 1.02f), new Vector3(-0.42f, 0f, 1.36f)
            };
            for (var i = 0; i < reeds.Length; i++)
            {
                var signature = Mathf.Abs(Mathf.Sin(i * 2.39f + 0.7f));
                var height = Mathf.Lerp(0.34f, 0.62f, signature);
                var blades = 2 + (i % 2);
                for (var blade = 0; blade < blades; blade++)
                {
                    var spread = new Vector3(
                        Mathf.Cos(i * 1.7f + blade * 2.1f) * 0.09f,
                        0f,
                        Mathf.Sin(i * 1.7f + blade * 2.1f) * 0.09f);
                    var stalk = PresentationPrimitives.CreateChild(
                        parent, "Reed", PrimitiveType.Cylinder,
                        reeds[i] + spread + new Vector3(0f, height * 0.5f, 0f),
                        new Vector3(0.045f, height * 0.5f, 0.045f),
                        PresentationMaterials.Reed);
                    stalk.transform.localRotation = Quaternion.Euler(
                        Mathf.Cos(i * 3.1f + blade) * 11f, 0f, Mathf.Sin(i * 2.6f + blade) * 11f);
                }
            }

            PresentationPrimitives.CreateChild(
                parent, "BankStone", PrimitiveType.Sphere,
                new Vector3(-1.42f, 0.06f, 0.18f), new Vector3(0.30f, 0.17f, 0.26f),
                PresentationMaterials.RockyDark);
            PresentationPrimitives.CreateChild(
                parent, "BankStone", PrimitiveType.Sphere,
                new Vector3(1.08f, 0.05f, -0.94f), new Vector3(0.22f, 0.13f, 0.20f),
                PresentationMaterials.RockyDark);
        }

        void LateUpdate()
        {
            // A slow drift on the pads is the only motion cue a still pond needs.
            if (visualRoot == null || lilypads == null) return;
            var time = Time.time;
            for (var i = 0; i < lilypads.Length; i++)
            {
                var pad = lilypads[i];
                if (pad == null) continue;
                pad.localPosition = lilypadOrigins[i] + new Vector3(
                    Mathf.Sin(time * 0.31f + i * 2.1f) * 0.035f,
                    Mathf.Sin(time * 0.73f + i * 1.4f) * 0.006f,
                    Mathf.Cos(time * 0.27f + i * 1.7f) * 0.035f);
            }
        }

        void CacheLilypads()
        {
            if (visualRoot == null) return;
            var found = new System.Collections.Generic.List<Transform>();
            for (var i = 0; i < visualRoot.childCount; i++)
            {
                var child = visualRoot.GetChild(i);
                if (child.name == "Lilypad") found.Add(child);
            }

            lilypads = found.ToArray();
            lilypadOrigins = new Vector3[lilypads.Length];
            for (var i = 0; i < lilypads.Length; i++) lilypadOrigins[i] = lilypads[i].localPosition;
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
