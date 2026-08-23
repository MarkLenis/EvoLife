using System;
using System.Collections.Generic;
using UnityEngine;
using EvoLife.Common;
using EvoLife.Creatures;

namespace EvoLife.Simulation
{
    /// <summary>
    /// Simulation-owned spawn/death fan-out. Unregisters population on death.
    /// Analytics may subscribe; this class does not upload or score fitness.
    /// </summary>
    public sealed class CreatureLifecycleHub : MonoBehaviour, ICreatureLifecycleEvents, ILiveCreatureCatalog,
        ISimulationTickable, IDeathCauseCensus
    {
        [SerializeField] PopulationTracker populationTracker;

        readonly Dictionary<int, LiveCreature> live = new Dictionary<int, LiveCreature>();
        readonly List<GameObject> tickBuffer = new List<GameObject>(64);
        readonly Dictionary<DeathCause, int> deathsByCause = new Dictionary<DeathCause, int>();
        int nextAnonymousId = -1;

        public event Action<IAnalyticsCreatureView> Spawned;
        public event Action<CreatureDeathNotice, IAnalyticsCreatureView> Died;
        public event Action<IAnalyticsCreatureView> Removed;
        public IReadOnlyDictionary<DeathCause, int> DeathsByCause => deathsByCause;

        public void Bind(PopulationTracker tracker) => populationTracker = tracker;

        public void RegisterSpawned(GameObject instance)
        {
            if (instance == null)
            {
                return;
            }

            var view = new CreatureObservationView(instance);
            var id = view.Identity != null ? view.Identity.Id.Value : nextAnonymousId--;

            var deathSource = instance.GetComponent<ICreatureDeathObservable>();
            if (deathSource != null)
            {
                deathSource.DeathObserved += OnDeathObserved;
            }

            var relay = instance.GetComponent<CreatureLifecycleRelay>();
            if (relay == null)
            {
                relay = instance.AddComponent<CreatureLifecycleRelay>();
            }

            relay.Bind(this, id);
            live[id] = new LiveCreature(instance, view, relay, deathSource);
            Spawned?.Invoke(view);
        }

        /// <summary>
        /// Copies currently live instances. Callers must not mutate creature state through this list
        /// except via Creatures / spawn APIs.
        /// </summary>
        public void CopyLiveInstances(List<GameObject> destination)
        {
            if (destination == null)
            {
                return;
            }

            destination.Clear();
            foreach (var entry in live.Values)
            {
                if (entry.Instance != null)
                {
                    destination.Add(entry.Instance);
                }
            }
        }

        public void CopyLiveViews(IList<IAnalyticsCreatureView> destination)
        {
            if (destination == null)
            {
                return;
            }

            destination.Clear();
            foreach (var entry in live.Values)
            {
                if (entry.Instance != null && entry.View != null)
                {
                    destination.Add(entry.View);
                }
            }
        }

        /// <summary>
        /// Advances biology for every live creature through the simulation clock. A copy is
        /// used because a tick may kill a creature and synchronously remove it from the catalog.
        /// </summary>
        public void Tick(float deltaTimeSeconds)
        {
            if (deltaTimeSeconds <= 0f)
            {
                return;
            }

            CopyLiveInstances(tickBuffer);
            for (var i = 0; i < tickBuffer.Count; i++)
            {
                var instance = tickBuffer[i];
                if (instance == null)
                {
                    continue;
                }

                var vitals = instance.GetComponent<CreatureVitals>();
                if (vitals != null && vitals.IsAlive)
                {
                    vitals.Tick(deltaTimeSeconds);
                }
            }
        }

        public void NotifyRemoved(int creatureIdValue)
        {
            Complete(creatureIdValue, null);
        }

        /// <summary>Relocates/removes a living animal without recording a death or creating a carcass.</summary>
        public bool Despawn(GameObject instance)
        {
            if (instance == null)
            {
                return false;
            }

            var identity = instance.GetComponent<CreatureIdentity>();
            if (identity == null || !live.TryGetValue(identity.Id.Value, out var entry))
            {
                return false;
            }

            instance.GetComponent<ICreatureRetirementCue>()?.PlayRetirementCue();
            Retire(identity.Id.Value, entry, countAsDeath: false, publishDeath: false);
            return true;
        }

        void OnDeathObserved(CreatureDeathNotice notice)
        {
            Complete(notice.Id.Value, notice);
        }

        void Complete(int creatureIdValue, CreatureDeathNotice? notice)
        {
            if (!live.TryGetValue(creatureIdValue, out var entry))
            {
                return;
            }

            Retire(creatureIdValue, entry, countAsDeath: true, publishDeath: true, notice);
        }

        void Retire(
            int creatureIdValue,
            LiveCreature entry,
            bool countAsDeath,
            bool publishDeath,
            CreatureDeathNotice? notice = null)
        {
            live.Remove(creatureIdValue);
            entry.Relay?.MarkNotified();
            if (entry.DeathSource != null)
            {
                entry.DeathSource.DeathObserved -= OnDeathObserved;
            }

            if (countAsDeath) populationTracker?.Unregister(new CreatureId(creatureIdValue));
            else populationTracker?.UnregisterIntervention(new CreatureId(creatureIdValue));

            if (publishDeath)
            {
                var resolved = notice ?? BuildNotice(creatureIdValue, entry.View);
                deathsByCause.TryGetValue(resolved.Cause, out var causeCount);
                deathsByCause[resolved.Cause] = causeCount + 1;
                Died?.Invoke(resolved, entry.View);
            }
            else
            {
                Removed?.Invoke(entry.View);
            }

            if (entry.Instance != null)
            {
                entry.Instance.SetActive(false);
                // Runtime destruction is deliberately end-of-frame so carcass/presentation
                // listeners finish first. EditMode tests retain the inactive shell for inspection.
                if (Application.isPlaying) Destroy(entry.Instance);
            }
        }

        static CreatureDeathNotice BuildNotice(int creatureIdValue, IAnalyticsCreatureView view)
        {
            var cause = view?.Vitals != null && view.Vitals.CauseOfDeath.HasValue
                ? view.Vitals.CauseOfDeath.Value
                : DeathCause.Unknown;
            var age = view?.Vitals != null ? view.Vitals.Age : 0f;
            var maxAge = view?.Vitals != null ? view.Vitals.MaxAge : 0f;
            return new CreatureDeathNotice(new CreatureId(creatureIdValue), cause, age, maxAge);
        }

        readonly struct LiveCreature
        {
            public LiveCreature(
                GameObject instance,
                CreatureObservationView view,
                CreatureLifecycleRelay relay,
                ICreatureDeathObservable deathSource)
            {
                Instance = instance;
                View = view;
                Relay = relay;
                DeathSource = deathSource;
            }

            public GameObject Instance { get; }
            public CreatureObservationView View { get; }
            public CreatureLifecycleRelay Relay { get; }
            public ICreatureDeathObservable DeathSource { get; }
        }
    }

    /// <summary>
    /// Relays GameObject destruction when biology did not publish a death event.
    /// </summary>
    public sealed class CreatureLifecycleRelay : MonoBehaviour
    {
        CreatureLifecycleHub hub;
        int creatureIdValue;
        bool notified;

        public void Bind(CreatureLifecycleHub owner, int id)
        {
            hub = owner;
            creatureIdValue = id;
            notified = false;
        }

        public void MarkNotified() => notified = true;

        void OnDestroy()
        {
            if (notified || hub == null)
            {
                return;
            }

            notified = true;
            hub.NotifyRemoved(creatureIdValue);
        }
    }
}
