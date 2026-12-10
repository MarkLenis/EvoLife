using UnityEngine;
using EvoLife.Common;

namespace EvoLife.Environment
{
    /// <summary>
    /// Environment-owned day/night driver. Advances from simulation ticks, never wall-clock time.
    /// Lighting hooks are optional.
    /// </summary>
    public sealed class DayNightManager : MonoBehaviour, ISimulationTickable, IReadOnlyDayNightState
    {
        [SerializeField] float dayDurationSeconds = 120f;
        [SerializeField] float nightStartNormalized = 0.5f;
        [SerializeField] MonoBehaviour[] lightingHooks;

        readonly DayNightCycle cycle = new DayNightCycle();
        bool configured;

        public DayNightCycle Cycle
        {
            get
            {
                EnsureConfigured();
                return cycle;
            }
        }

        public float NormalizedTimeOfDay => Cycle.NormalizedTimeOfDay;
        public int DayNumber => Cycle.DayNumber;
        public float DayDurationSeconds => Cycle.DayDurationSeconds;
        public bool IsDay => Cycle.IsDay;
        public bool IsNight => Cycle.IsNight;
        public DayNightPhase Phase => Cycle.Phase;

        public void Configure(float durationSeconds, float nightStart = 0.5f)
        {
            dayDurationSeconds = durationSeconds;
            nightStartNormalized = nightStart;
            cycle.Configure(durationSeconds, nightStart);
            configured = true;
            NotifyLighting();
        }

        public void BindLightingHook(MonoBehaviour hook)
        {
            if (hook == null)
            {
                return;
            }

            if (lightingHooks == null || lightingHooks.Length == 0)
            {
                lightingHooks = new[] { hook };
                NotifyLighting();
                return;
            }

            for (var i = 0; i < lightingHooks.Length; i++)
            {
                if (lightingHooks[i] == hook)
                {
                    NotifyLighting();
                    return;
                }
            }

            var next = new MonoBehaviour[lightingHooks.Length + 1];
            for (var i = 0; i < lightingHooks.Length; i++)
            {
                next[i] = lightingHooks[i];
            }

            next[lightingHooks.Length] = hook;
            lightingHooks = next;
            NotifyLighting();
        }

        public void Tick(float deltaTimeSeconds)
        {
            EnsureConfigured();
            if (deltaTimeSeconds <= 0f)
            {
                return;
            }

            cycle.Tick(deltaTimeSeconds);
            NotifyLighting();
        }

        /// <summary>Presentation helper: snap to sunrise on the current day.</summary>
        public void JumpToDawn()
        {
            EnsureConfigured();
            cycle.SetNormalizedTimeOfDay(0f);
            NotifyLighting();
        }

        /// <summary>Presentation helper: snap to just before the night phase begins.</summary>
        public void JumpToDusk()
        {
            EnsureConfigured();
            var dusk = nightStartNormalized - 0.03f;
            cycle.SetNormalizedTimeOfDay(dusk < 0f ? 0f : dusk);
            NotifyLighting();
        }

        /// <summary>Presentation helper: snap to an exact clock position, then notify lighting.</summary>
        public void JumpToNormalizedTime(float normalized)
        {
            EnsureConfigured();
            cycle.SetNormalizedTimeOfDay(normalized);
            NotifyLighting();
        }

        void EnsureConfigured()
        {
            if (configured)
            {
                return;
            }

            cycle.Configure(dayDurationSeconds, nightStartNormalized);
            configured = true;
        }

        void NotifyLighting()
        {
            if (lightingHooks == null)
            {
                return;
            }

            for (var i = 0; i < lightingHooks.Length; i++)
            {
                if (lightingHooks[i] is IDayNightLightingHook hook)
                {
                    hook.OnDayNightUpdated(cycle);
                }
            }
        }
    }
}
