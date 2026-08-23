using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using EvoLife.Environment;

namespace EvoLife.Presentation
{
    /// <summary>Bakes the authored production terrain and explicit water exclusions at runtime.</summary>
    public sealed class RuntimeBiomeNavMesh : MonoBehaviour
    {
        NavMeshSurface surface;
        public bool IsBuilt { get; private set; }

        public void BuildNow()
        {
            if (IsBuilt) return;
            var waters = FindObjectsByType<WaterBody>();
            for (var i = 0; i < waters.Length; i++)
            {
                var body = waters[i];
                var modifier = body.GetComponent<NavMeshModifierVolume>() ?? body.gameObject.AddComponent<NavMeshModifierVolume>();
                modifier.center = Vector3.zero;
                modifier.size = new Vector3(body.WaterRadius * 2f, 4f, body.WaterRadius * 2f);
                modifier.area = NavMesh.GetAreaFromName("Not Walkable");
            }
            surface = GetComponent<NavMeshSurface>() ?? gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
            surface.BuildNavMesh();
            IsBuilt = surface.navMeshData != null;
        }
    }
}
