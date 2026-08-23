using System.Collections.Generic;
using EvoLife.Common;
using UnityEngine;

namespace EvoLife.AI
{
    public readonly struct SpatialCreature
    {
        public SpatialCreature(Transform transform, ICreatureIdentity identity)
        {
            Transform = transform;
            Identity = identity;
        }
        public Transform Transform { get; }
        public ICreatureIdentity Identity { get; }
    }

    public interface ICreatureSpatialIndex
    {
        void Register(Transform transform, ICreatureIdentity identity);
        void Unregister(Transform transform);
        void Rebuild();
        int Query(Vector3 position, float radius, SpatialCreature[] results, CreatureRole? role = null,
            Transform exclude = null);
    }

    /// <summary>Uniform-grid, non-allocating creature neighborhood queries.</summary>
    public sealed class CreatureSpatialIndex : ICreatureSpatialIndex
    {
        readonly float cellSize;
        readonly Dictionary<Transform, ICreatureIdentity> registered = new Dictionary<Transform, ICreatureIdentity>();
        readonly Dictionary<Vector2Int, List<SpatialCreature>> cells = new Dictionary<Vector2Int, List<SpatialCreature>>();

        public CreatureSpatialIndex(float cellSize = 8f) => this.cellSize = Mathf.Max(0.5f, cellSize);

        public void Register(Transform transform, ICreatureIdentity identity)
        {
            if (transform != null && identity != null) registered[transform] = identity;
        }

        public void Unregister(Transform transform)
        {
            if (transform != null) registered.Remove(transform);
        }

        public void Rebuild()
        {
            foreach (var pair in cells) pair.Value.Clear();
            foreach (var pair in registered)
            {
                if (pair.Key == null) continue;
                var key = Cell(pair.Key.position);
                if (!cells.TryGetValue(key, out var bucket))
                {
                    bucket = new List<SpatialCreature>(16);
                    cells.Add(key, bucket);
                }
                bucket.Add(new SpatialCreature(pair.Key, pair.Value));
            }
        }

        public int Query(Vector3 position, float radius, SpatialCreature[] results, CreatureRole? role = null,
            Transform exclude = null)
        {
            if (results == null || results.Length == 0 || radius < 0f) return 0;
            var min = Cell(position - new Vector3(radius, 0f, radius));
            var max = Cell(position + new Vector3(radius, 0f, radius));
            var radiusSqr = radius * radius;
            var count = 0;
            for (var x = min.x; x <= max.x && count < results.Length; x++)
            for (var z = min.y; z <= max.y && count < results.Length; z++)
            {
                if (!cells.TryGetValue(new Vector2Int(x, z), out var bucket)) continue;
                for (var i = 0; i < bucket.Count && count < results.Length; i++)
                {
                    var candidate = bucket[i];
                    if (candidate.Transform == null || candidate.Transform == exclude) continue;
                    if (role.HasValue && candidate.Identity.Role != role.Value) continue;
                    var offset = candidate.Transform.position - position;
                    offset.y = 0f;
                    if (offset.sqrMagnitude <= radiusSqr) results[count++] = candidate;
                }
            }
            return count;
        }

        Vector2Int Cell(Vector3 position) => new Vector2Int(
            Mathf.FloorToInt(position.x / cellSize), Mathf.FloorToInt(position.z / cellSize));
    }
}
