using UnityEngine;
using EvoLife.Common;

namespace EvoLife.Presentation
{
    public static class ImportedVisualUtility
    {
        public const string ImportedModelName = "ImportedModel";

        public static GameObject Instantiate(
            GameObject prefab,
            Transform parent,
            Vector3 position,
            Quaternion rotation,
            float scale = 1f)
        {
            if (prefab == null || parent == null)
            {
                return null;
            }

            var instance = Object.Instantiate(prefab, parent, false);
            instance.name = ImportedModelName;
            instance.transform.localPosition = position;
            instance.transform.localRotation = rotation;
            instance.transform.localScale = Vector3.one * scale;
            PrepareHierarchy(instance);
            return instance;
        }

        public static void PrepareHierarchy(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            var colliders = root.GetComponentsInChildren<Collider>(true);
            for (var i = 0; i < colliders.Length; i++)
            {
                colliders[i].enabled = false;
                Destroy(colliders[i]);
            }

            var rigidbodies = root.GetComponentsInChildren<Rigidbody>(true);
            for (var i = 0; i < rigidbodies.Length; i++)
            {
                rigidbodies[i].detectCollisions = false;
                rigidbodies[i].isKinematic = true;
                Destroy(rigidbodies[i]);
            }

            var animators = root.GetComponentsInChildren<Animator>(true);
            for (var i = 0; i < animators.Length; i++)
            {
                animators[i].applyRootMotion = false;
            }

            ApplyLayerRecursively(root.transform, SimulationLayers.Decor);
        }

        static void Destroy(Object target)
        {
            if (Application.isPlaying)
            {
                Object.Destroy(target);
            }
            else
            {
                Object.DestroyImmediate(target);
            }
        }

        static void ApplyLayerRecursively(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (var i = 0; i < root.childCount; i++)
            {
                ApplyLayerRecursively(root.GetChild(i), layer);
            }
        }
    }
}
