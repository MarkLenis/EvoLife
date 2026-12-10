using System.Collections.Generic;
using UnityEngine;
using EvoLife.Environment;

namespace EvoLife.AI
{
    public readonly struct ResourceLease
    {
        public ResourceLease(IResourceNode resource, int ownerId, int capacity, float expiresAt)
        {
            Resource = resource;
            OwnerId = ownerId;
            Capacity = capacity;
            ExpiresAt = expiresAt;
        }

        public IResourceNode Resource { get; }
        public int OwnerId { get; }
        public int Capacity { get; }
        public float ExpiresAt { get; }
        public bool IsValid => Resource != null && OwnerId != 0;
    }

    public interface IResourceReservationService
    {
        bool TryAcquire(IResourceNode resource, int ownerId, int capacity, float duration, out ResourceLease lease);
        bool Renew(ref ResourceLease lease, float duration);
        void Release(ref ResourceLease lease);
        float Occupancy01(IResourceNode resource, int capacity);
    }

    /// <summary>Short-lived feeding/shoreline leases prevent whole herds choosing one point.</summary>
    public sealed class ResourceReservationService : IResourceReservationService
    {
        readonly Dictionary<IResourceNode, List<ResourceLease>> leases =
            new Dictionary<IResourceNode, List<ResourceLease>>(64);

        public static ResourceReservationService Shared { get; } = new ResourceReservationService();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => Shared.leases.Clear();

        public bool TryAcquire(
            IResourceNode resource,
            int ownerId,
            int capacity,
            float duration,
            out ResourceLease lease)
        {
            lease = default;
            if (resource == null || ownerId == 0 || resource.IsDepleted) return false;
            capacity = Mathf.Max(1, capacity);
            var entries = Entries(resource);
            Prune(entries);
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].OwnerId != ownerId) continue;
                lease = new ResourceLease(resource, ownerId, capacity, Time.time + Mathf.Max(0.5f, duration));
                entries[i] = lease;
                return true;
            }
            if (entries.Count >= capacity) return false;
            lease = new ResourceLease(resource, ownerId, capacity, Time.time + Mathf.Max(0.5f, duration));
            entries.Add(lease);
            return true;
        }

        public bool Renew(ref ResourceLease lease, float duration)
        {
            if (!lease.IsValid) return false;
            return TryAcquire(lease.Resource, lease.OwnerId, lease.Capacity, duration, out lease);
        }

        public void Release(ref ResourceLease lease)
        {
            if (!lease.IsValid) return;
            if (leases.TryGetValue(lease.Resource, out var entries))
            {
                for (var i = entries.Count - 1; i >= 0; i--)
                    if (entries[i].OwnerId == lease.OwnerId) entries.RemoveAt(i);
                if (entries.Count == 0) leases.Remove(lease.Resource);
            }
            lease = default;
        }

        public float Occupancy01(IResourceNode resource, int capacity)
        {
            if (resource == null) return 1f;
            var entries = Entries(resource);
            Prune(entries);
            return Mathf.Clamp01(entries.Count / (float)Mathf.Max(1, capacity));
        }

        List<ResourceLease> Entries(IResourceNode resource)
        {
            if (leases.TryGetValue(resource, out var entries)) return entries;
            entries = new List<ResourceLease>(8);
            leases.Add(resource, entries);
            return entries;
        }

        static void Prune(List<ResourceLease> entries)
        {
            for (var i = entries.Count - 1; i >= 0; i--)
            {
                var resourceObject = entries[i].Resource as Object;
                if (entries[i].ExpiresAt <= Time.time
                    || entries[i].Resource == null
                    || (!ReferenceEquals(resourceObject, null) && resourceObject == null)
                    || entries[i].Resource.IsDepleted)
                    entries.RemoveAt(i);
            }
        }
    }
}
