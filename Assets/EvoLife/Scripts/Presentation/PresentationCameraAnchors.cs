using UnityEngine;
using EvoLife.Environment;

namespace EvoLife.Presentation
{
    /// <summary>
    /// Presentation-only camera poses. UI/Agent 10 owns actual camera control.
    /// </summary>
    public static class PresentationCameraAnchors
    {
        public const string Ecology = "CameraAnchor_Ecology";
        public const string WorldLayout = "CameraAnchor_WorldLayout";
        public const string Forest = "CameraAnchor_Forest";
        public const string Wetland = "CameraAnchor_Wetland";
        public const string Rocky = "CameraAnchor_Rocky";

        public static readonly string[] Names =
        {
            Ecology,
            WorldLayout,
            Forest,
            Wetland,
            Rocky
        };

        public static Transform Ensure(Transform sceneRoot)
        {
            var parent = FindOrCreate(sceneRoot, "PresentationAnchors");
            Place(parent, Ecology, DemoBiomeLayout.EcologyCameraPosition, Vector3.zero);
            Place(parent, WorldLayout, DemoBiomeLayout.OverviewCameraPosition, Vector3.zero);
            Place(parent, Forest, DemoBiomeLayout.ForestCenter + new Vector3(14f, 28f, -26f), DemoBiomeLayout.ForestCenter);
            Place(parent, Wetland, DemoBiomeLayout.WetlandCenter + new Vector3(12f, 22f, -18f), DemoBiomeLayout.WetlandCenter);
            Place(parent, Rocky, DemoBiomeLayout.RockyCenter + new Vector3(-10f, 24f, -20f), DemoBiomeLayout.RockyCenter);
            return parent;
        }

        static void Place(Transform parent, string name, Vector3 position, Vector3 lookAt)
        {
            var child = parent.Find(name);
            if (child == null)
            {
                var go = new GameObject(name);
                child = go.transform;
                child.SetParent(parent, false);
            }

            child.position = position;
            var lookTarget = name == Forest || name == Wetland || name == Rocky ? lookAt : Vector3.zero;
            var forward = lookTarget - position;

            if (forward.sqrMagnitude > 0.001f)
            {
                child.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            }
        }

        static Transform FindOrCreate(Transform sceneRoot, string name)
        {
            var found = GameObject.Find(name);
            if (found != null)
            {
                return found.transform;
            }

            var go = new GameObject(name);
            if (sceneRoot != null)
            {
                go.transform.SetParent(sceneRoot, false);
            }

            return go.transform;
        }
    }
}
