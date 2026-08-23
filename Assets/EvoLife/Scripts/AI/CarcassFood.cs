using System;
using System.Collections.Generic;
using UnityEngine;
using EvoLife.Common;
using EvoLife.Creatures;

namespace EvoLife.AI
{
    /// <summary>Finite, decaying nutrition produced by a dead animal.</summary>
    public sealed class CarcassFood : MonoBehaviour
    {
        static readonly List<CarcassFood> Active = new List<CarcassFood>(32);
        [SerializeField, Min(1f)] float remaining = 90f;
        [SerializeField, Min(1f)] float lifetimeSeconds = 180f;
        [SerializeField, Min(0.1f)] float fadeSeconds = 5f;
        float age;
        float depletedFadeAge = -1f;
        Vector3 initialScale;

        public float Remaining => remaining;
        public bool IsDepleted => remaining <= 0.01f;
        public float AgeSeconds => age;
        public float LifetimeSeconds => lifetimeSeconds;
        public float RemainingLifetimeSeconds => Mathf.Max(0f, lifetimeSeconds - age);
        public static int ActiveCount => Active.Count;

        void Awake() => initialScale = transform.localScale;
        void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        void OnDisable() => Active.Remove(this);
        void Update()
        {
            age += Time.deltaTime;
            var remainingTime = RemainingLifetimeSeconds;
            if (IsDepleted)
            {
                if (depletedFadeAge < 0f) depletedFadeAge = 0f;
                depletedFadeAge += Time.deltaTime;
            }
            var fade = IsDepleted
                ? 1f - Mathf.Clamp01(depletedFadeAge / 1.5f)
                : Mathf.Clamp01(remainingTime / Mathf.Max(0.1f, fadeSeconds));
            transform.localScale = initialScale * Mathf.SmoothStep(0.05f, 1f, fade);
            if (age >= lifetimeSeconds || (IsDepleted && depletedFadeAge >= 1.5f)) Destroy(gameObject);
        }

        public float Consume(float requested)
        {
            var taken = Mathf.Min(remaining, Mathf.Max(0f, requested));
            remaining -= taken;
            return taken;
        }

        public static bool TryFindNearest(Vector3 origin, float maxDistance, out CarcassFood carcass, out float distance)
        {
            carcass = null; distance = maxDistance;
            for (var i = 0; i < Active.Count; i++)
            {
                var candidate = Active[i];
                if (candidate == null || candidate.IsDepleted) continue;
                var delta = candidate.transform.position - origin; delta.y = 0f;
                var d = delta.magnitude;
                if (d <= distance) { distance = d; carcass = candidate; }
            }
            return carcass != null;
        }
    }

    /// <summary>Creates one carcass on death; nutrition is never granted at kill time.</summary>
    public sealed class CarcassEmitter : MonoBehaviour
    {
        public static event Action<CarcassCreatedEvent> CarcassCreated;

        CreatureVitals vitals;
        bool emitted;
        void Awake()
        {
            vitals = GetComponent<CreatureVitals>();
            if (vitals != null) vitals.Died += OnDied;
        }
        void OnDestroy() { if (vitals != null) vitals.Died -= OnDied; }
        void OnDied(CreatureDiedEventArgs _)
        {
            if (emitted) return;
            emitted = true;
            var root = new GameObject("Carcass");
            root.transform.position = transform.position;
            root.AddComponent<CarcassFood>();
            var identity = GetComponent<CreatureIdentity>();
            CarcassCreated?.Invoke(new CarcassCreatedEvent(
                transform,
                root.transform,
                identity != null ? identity.Role : CreatureRole.Herbivore,
                identity != null ? identity.Id.Value : 1));
        }
    }

    /// <summary>Scene-level read-only bridge for HUD/presentation carcass counts.</summary>
    public sealed class CarcassCensus : MonoBehaviour, ICarcassCensus
    {
        public int ActiveCarcasses => CarcassFood.ActiveCount;
    }

    public readonly struct CarcassCreatedEvent
    {
        public CarcassCreatedEvent(
            Transform sourceCreature,
            Transform carcassRoot,
            CreatureRole role,
            int creatureId)
        {
            SourceCreature = sourceCreature;
            CarcassRoot = carcassRoot;
            Role = role;
            CreatureId = creatureId;
        }

        public Transform SourceCreature { get; }
        public Transform CarcassRoot { get; }
        public CreatureRole Role { get; }
        public int CreatureId { get; }
    }
}
