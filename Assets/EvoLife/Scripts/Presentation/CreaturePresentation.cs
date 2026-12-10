using UnityEngine;
using EvoLife.Common;
using EvoLife.Creatures;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Stylized herbivore / predator meshes as visual children. Simulation scripts stay on the root.
    /// </summary>
    public sealed class CreaturePresentation : MonoBehaviour
    {
        public const string ContactShadowName = "ContactShadow";
        [SerializeField] CreatureRole role = CreatureRole.Herbivore;
        [SerializeField] Transform visualRoot;

        public CreatureRole Role => role;
        public Color BodyColor { get; private set; }
        public bool HasVisuals { get; private set; }

        void Awake()
        {
            EnsureVisuals();
        }

        public void EnsureVisuals()
        {
            var identity = GetComponent<CreatureIdentity>();
            if (identity != null)
            {
                role = identity.Role;
            }

            if (HasVisuals && visualRoot != null)
            {
                return;
            }

            visualRoot = PresentationPrimitives.EnsureVisualRoot(transform);
            if (visualRoot == null)
            {
                return;
            }

            var importedTransform = visualRoot.Find(ImportedVisualUtility.ImportedModelName);
            var imported = importedTransform != null ? importedTransform.gameObject : null;
            if (imported == null && (visualRoot.childCount == 0 || UsesPrimitivePlaceholder(visualRoot)))
            {
                var catalog = PresentationAssetCatalog.Load();
                var prefab = catalog != null ? catalog.ForCreature(role) : null;
                if (prefab != null)
                {
                    ClearChildren(visualRoot);
                    imported = ImportedVisualUtility.Instantiate(
                        prefab,
                        visualRoot,
                        Vector3.zero,
                        Quaternion.identity);
                }
            }

            if (imported == null && visualRoot.childCount == 0)
            {
                BuildMeshes(visualRoot, role);
            }

            BodyColor = PresentationPalette.ForRole(role);
            EnsureContactShadow(transform, role);
            HasVisuals = true;
        }

        public static GameObject EnsureContactShadow(Transform owner, CreatureRole creatureRole, bool carcass = false)
        {
            if (owner == null) return null;
            var existing = owner.Find(ContactShadowName);
            if (existing != null) return existing.gameObject;

            var shadow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadow.name = ContactShadowName;
            PresentationPrimitives.StripCollider(shadow);
            shadow.transform.SetParent(owner, false);
            shadow.transform.localPosition = new Vector3(0f, 0.025f, carcass ? 0f : -0.03f);
            shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var size = creatureRole == CreatureRole.Predator
                ? new Vector3(1.25f, 0.62f, 1f)
                : new Vector3(1.45f, 0.72f, 1f);
            if (carcass) size = new Vector3(size.x * 1.18f, size.y * 1.35f, 1f);
            shadow.transform.localScale = size;
            var renderer = shadow.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = PresentationMaterials.ContactShadow;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return shadow;
        }

        static bool UsesPrimitivePlaceholder(Transform root)
        {
            if (root == null || root.childCount == 0)
            {
                return false;
            }

            for (var i = 0; i < root.childCount; i++)
            {
                var name = root.GetChild(i).name;
                if (name != "Body"
                    && name != "Head"
                    && name != "Snout"
                    && name != "EarL"
                    && name != "EarR"
                    && name != "Tail")
                {
                    return false;
                }
            }

            return true;
        }

        static void ClearChildren(Transform root)
        {
            for (var i = root.childCount - 1; i >= 0; i--)
            {
                var child = root.GetChild(i).gameObject;
                if (Application.isPlaying)
                {
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }
        }

        public static void BuildMeshes(Transform visualRoot, CreatureRole role)
        {
            if (visualRoot == null)
            {
                return;
            }

            var body = PresentationMaterials.ForRole(role);
            var accent = PresentationMaterials.AccentForRole(role);
            switch (role)
            {
                case CreatureRole.Predator:
                    PresentationPrimitives.CreateChild(
                        visualRoot, "Body", PrimitiveType.Capsule,
                        new Vector3(0f, 0.32f, 0.08f), new Vector3(0.62f, 0.42f, 1.35f), body);
                    PresentationPrimitives.CreateChild(
                        visualRoot, "Head", PrimitiveType.Sphere,
                        new Vector3(0f, 0.48f, 0.72f), new Vector3(0.34f, 0.30f, 0.46f), body);
                    PresentationPrimitives.CreateChild(
                        visualRoot, "Snout", PrimitiveType.Cube,
                        new Vector3(0f, 0.40f, 1.05f), new Vector3(0.14f, 0.12f, 0.38f), accent);
                    PresentationPrimitives.CreateChild(
                        visualRoot, "EarL", PrimitiveType.Cube,
                        new Vector3(-0.12f, 0.66f, 0.62f), new Vector3(0.06f, 0.16f, 0.08f), body);
                    PresentationPrimitives.CreateChild(
                        visualRoot, "EarR", PrimitiveType.Cube,
                        new Vector3(0.12f, 0.66f, 0.62f), new Vector3(0.06f, 0.16f, 0.08f), body);
                    PresentationPrimitives.CreateChild(
                        visualRoot, "Tail", PrimitiveType.Capsule,
                        new Vector3(0f, 0.34f, -0.72f), new Vector3(0.12f, 0.12f, 0.7f), body);
                    break;
                case CreatureRole.Herbivore:
                    PresentationPrimitives.CreateChild(
                        visualRoot, "Body", PrimitiveType.Sphere,
                        new Vector3(0f, 0.52f, 0f), new Vector3(0.72f, 0.92f, 0.78f), body);
                    PresentationPrimitives.CreateChild(
                        visualRoot, "Head", PrimitiveType.Sphere,
                        new Vector3(0f, 0.78f, 0.42f), new Vector3(0.42f, 0.40f, 0.42f), body);
                    PresentationPrimitives.CreateChild(
                        visualRoot, "Snout", PrimitiveType.Cube,
                        new Vector3(0f, 0.70f, 0.68f), new Vector3(0.16f, 0.12f, 0.22f), accent);
                    PresentationPrimitives.CreateChild(
                        visualRoot, "EarL", PrimitiveType.Sphere,
                        new Vector3(-0.16f, 1.02f, 0.34f), new Vector3(0.14f, 0.26f, 0.10f), body);
                    PresentationPrimitives.CreateChild(
                        visualRoot, "EarR", PrimitiveType.Sphere,
                        new Vector3(0.16f, 1.02f, 0.34f), new Vector3(0.14f, 0.26f, 0.10f), body);
                    PresentationPrimitives.CreateChild(
                        visualRoot, "Tail", PrimitiveType.Capsule,
                        new Vector3(0f, 0.48f, -0.42f), new Vector3(0.10f, 0.10f, 0.28f), body);
                    break;
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(role), role, "Unhandled CreatureRole.");
            }
        }
    }
}
