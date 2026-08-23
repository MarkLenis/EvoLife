using UnityEngine;
using EvoLife.Common;

namespace EvoLife.Simulation
{
    /// <summary>
    /// Owns simulation time and pause/speed. Not a god-object — only clock concerns.
    /// Experiment pause/unpause authority lives on <c>ExperimentOrchestrator</c>:
    /// initialization stays paused until <c>BeginRunning</c>.
    /// </summary>
    public sealed class SimulationClock : MonoBehaviour, ISimulationClock, ISimulationClockControl
    {
        [SerializeField] float timeScale = 1f;
        [SerializeField] bool isPaused;

        [Tooltip("Playable scenes enable this so locomotion, animation and physics — which " +
            "run on engine time, not tick deltas — speed up with the simulation. Headless " +
            "training drives Time.timeScale itself and must leave this off.")]
        [SerializeField] bool drivesUnityTimeScale;

        float simulationTimeSeconds;

        public float SimulationTimeSeconds => simulationTimeSeconds;

        public float DeltaTimeSeconds
        {
            get
            {
                if (isPaused)
                {
                    return 0f;
                }

                // When this clock owns Time.timeScale the engine delta already carries the
                // scale; reading the unscaled delta keeps tick systems in step with
                // locomotion instead of advancing at the square of the requested speed.
                var engineDelta = drivesUnityTimeScale ? Time.unscaledDeltaTime : Time.deltaTime;
                return engineDelta * timeScale;
            }
        }

        public float TimeScale => timeScale;
        public bool IsPaused => isPaused;

        /// <summary>
        /// When set, this clock is the single owner of <c>Time.timeScale</c>. Callers still
        /// go through <see cref="ISimulationClockControl"/>; no other system may write it.
        /// </summary>
        public bool DrivesUnityTimeScale
        {
            get => drivesUnityTimeScale;
            set
            {
                drivesUnityTimeScale = value;
                ApplyUnityTimeScale();
            }
        }

        public void SetPaused(bool paused)
        {
            isPaused = paused;
            ApplyUnityTimeScale();
        }

        public void SetTimeScale(float scale)
        {
            timeScale = Mathf.Max(0f, scale);
            ApplyUnityTimeScale();
        }

        /// <summary>
        /// Advances simulation time without waiting for <c>Update</c>. Used by
        /// reproduction cooldown tests and any explicit sim-time step.
        /// </summary>
        public void Advance(float deltaTimeSeconds)
        {
            if (isPaused || deltaTimeSeconds <= 0f)
            {
                return;
            }

            simulationTimeSeconds += deltaTimeSeconds * Mathf.Max(0f, timeScale);
        }

        void OnEnable() => ApplyUnityTimeScale();

        void OnDisable()
        {
            if (drivesUnityTimeScale)
            {
                Time.timeScale = 1f;
            }
        }

        void Update()
        {
            var dt = DeltaTimeSeconds;
            if (dt > 0f)
            {
                simulationTimeSeconds += dt;
            }
        }

        void ApplyUnityTimeScale()
        {
            if (!drivesUnityTimeScale)
            {
                return;
            }

            Time.timeScale = isPaused ? 0f : timeScale;
        }
    }
}
