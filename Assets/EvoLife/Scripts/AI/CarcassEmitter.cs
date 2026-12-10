using System;
using EvoLife.Common;
using EvoLife.Creatures;
using UnityEngine;

namespace EvoLife.AI
{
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

        void OnDestroy()
        {
            if (vitals != null) vitals.Died -= OnDied;
        }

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
