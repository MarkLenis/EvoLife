using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EvoLife.Common;
using EvoLife.Environment;
using EvoLife.Simulation;
using EvoLife.Creatures;
using EvoLife.AI;

namespace EvoLife.Tests
{
    public sealed class SimulationRunnerPlayModeTests
    {
        /// <summary>
        /// Reproduces the demo scene ordering: the runner already exists in the scene, so a
        /// bootstrap with an earlier execution order registers tickables before the runner's
        /// Awake runs. Awake must not discard those registrations.
        /// </summary>
        [UnityTest]
        public IEnumerator RegistrationsBeforeAwake_SurviveAwake()
        {
            var host = new GameObject("RunnerHost");
            host.SetActive(false);
            try
            {
                var clock = host.AddComponent<SimulationClock>();
                var runner = host.AddComponent<SimulationRunner>();
                var counter = new CountingTickable();
                runner.Configure(clock, null);
                runner.RegisterTickable(counter);

                host.SetActive(true);
                yield return null;
                yield return null;

                Assert.Greater(
                    counter.Ticks,
                    0,
                    "tickables registered before Awake must still receive ticks");
                Assert.Greater(counter.TotalDelta, 0f);
            }
            finally
            {
                Object.Destroy(host);
            }
        }

        [UnityTest]
        public IEnumerator DayNightRegisteredBeforeAwake_AdvancesTheDayCounter()
        {
            var host = new GameObject("DayNightHost");
            host.SetActive(false);
            try
            {
                var clock = host.AddComponent<SimulationClock>();
                var runner = host.AddComponent<SimulationRunner>();
                var dayNight = host.AddComponent<DayNightManager>();
                dayNight.Configure(0.25f);
                runner.Configure(clock, null);
                runner.RegisterTickable(dayNight);

                host.SetActive(true);
                Assert.AreEqual(1, dayNight.DayNumber);

                var deadline = Time.realtimeSinceStartup + 5f;
                while (dayNight.DayNumber < 2 && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.GreaterOrEqual(
                    dayNight.DayNumber,
                    2,
                    "the day counter must advance once the cycle is actually ticked");
            }
            finally
            {
                Object.Destroy(host);
            }
        }

        [UnityTest]
        public IEnumerator TimeScale_ScalesHowFastTickablesAdvance()
        {
            var slow = new GameObject("SlowHost");
            var fast = new GameObject("FastHost");
            slow.SetActive(false);
            fast.SetActive(false);
            try
            {
                var slowCounter = BuildHost(slow, 1f);
                var fastCounter = BuildHost(fast, 4f);
                slow.SetActive(true);
                fast.SetActive(true);

                for (var i = 0; i < 10; i++)
                {
                    yield return null;
                }

                Assert.Greater(slowCounter.TotalDelta, 0f);
                Assert.Greater(
                    fastCounter.TotalDelta,
                    slowCounter.TotalDelta * 2f,
                    "4x must advance simulation time substantially faster than 1x");
            }
            finally
            {
                Object.Destroy(slow);
                Object.Destroy(fast);
            }
        }

        /// <summary>
        /// Locomotion and animation run on engine time, so a playable clock has to move
        /// Time.timeScale with it — otherwise the day counter races while animals crawl.
        /// </summary>
        [UnityTest]
        public IEnumerator PlayableClock_DrivesUnityTimeScaleWithoutSquaringIt()
        {
            var host = new GameObject("PlayableClockHost");
            try
            {
                var clock = host.AddComponent<SimulationClock>();
                clock.DrivesUnityTimeScale = true;
                yield return null;

                clock.SetTimeScale(4f);
                Assert.AreEqual(4f, Time.timeScale, 0.0001f, "engine time must follow the clock");

                var before = clock.SimulationTimeSeconds;
                var realStart = Time.realtimeSinceStartup;
                for (var i = 0; i < 12; i++)
                {
                    yield return null;
                }

                var simAdvanced = clock.SimulationTimeSeconds - before;
                var realElapsed = Time.realtimeSinceStartup - realStart;
                var ratio = simAdvanced / Mathf.Max(0.0001f, realElapsed);
                Assert.That(
                    ratio,
                    Is.EqualTo(4f).Within(1.2f),
                    "4x must advance simulation time ~4x real time, not 16x. Ratio was " + ratio);

                clock.SetPaused(true);
                Assert.AreEqual(0f, Time.timeScale, 0.0001f, "pausing must freeze engine time too");

                clock.SetPaused(false);
                Assert.AreEqual(4f, Time.timeScale, 0.0001f, "resuming restores the chosen speed");
            }
            finally
            {
                Object.Destroy(host);
                Time.timeScale = 1f;
            }
        }

        [UnityTest]
        public IEnumerator DisabledPlayableClock_LeavesEngineTimeAlone()
        {
            var host = new GameObject("HeadlessClockHost");
            try
            {
                var clock = host.AddComponent<SimulationClock>();
                yield return null;

                Time.timeScale = 7f;
                clock.SetTimeScale(3f);
                Assert.AreEqual(
                    7f,
                    Time.timeScale,
                    0.0001f,
                    "a headless clock must not touch Time.timeScale; training owns it");
                Assert.AreEqual(3f, clock.TimeScale, 0.0001f);
            }
            finally
            {
                Object.Destroy(host);
                Time.timeScale = 1f;
            }
        }

        [UnityTest]
        public IEnumerator Death_RetiresOriginalRootAndLeavesExactlyOneCarcass()
        {
            var host = new GameObject("DeathLifecycleHost");
            var creature = new GameObject("LivingCreature");
            var definition = ScriptableObject.CreateInstance<SpeciesVitalsDefinition>();
            try
            {
                var tracker = host.AddComponent<PopulationTracker>();
                var hub = host.AddComponent<CreatureLifecycleHub>();
                hub.Bind(tracker);
                var identity = creature.AddComponent<CreatureIdentity>();
                identity.Assign(new CreatureId(9001), "test-species", CreatureRole.Herbivore);
                var vitals = creature.AddComponent<CreatureVitals>();
                vitals.Initialize(definition);
                creature.AddComponent<CarcassEmitter>();
                tracker.Register(identity.Id, identity.Role, identity.SpeciesId, false);
                hub.RegisterSpawned(creature);

                vitals.Die(DeathCause.Environmental);
                Assert.IsFalse(creature.activeSelf, "dead root must become invisible immediately");
                Assert.AreEqual(0, tracker.TotalAlive);
                Assert.AreEqual(1, CarcassFood.ActiveCount);
                Assert.AreEqual(1, hub.DeathsByCause[DeathCause.Environmental]);

                yield return null;
                Assert.IsTrue(creature == null, "dead root must be destroyed at frame end");
                Assert.AreEqual(1, CarcassFood.ActiveCount, "death must create exactly one carcass");
            }
            finally
            {
                var carcasses = Object.FindObjectsOfType<CarcassFood>();
                for (var i = 0; i < carcasses.Length; i++)
                    if (carcasses[i] != null) Object.Destroy(carcasses[i].gameObject);
                Object.Destroy(host);
                if (creature != null) Object.Destroy(creature);
                Object.Destroy(definition);
            }
        }

        static CountingTickable BuildHost(GameObject host, float timeScale)
        {
            var clock = host.AddComponent<SimulationClock>();
            clock.SetTimeScale(timeScale);
            var runner = host.AddComponent<SimulationRunner>();
            var counter = new CountingTickable();
            runner.Configure(clock, null);
            runner.RegisterTickable(counter);
            return counter;
        }

        sealed class CountingTickable : ISimulationTickable
        {
            public int Ticks { get; private set; }
            public float TotalDelta { get; private set; }

            public void Tick(float deltaTimeSeconds)
            {
                Ticks++;
                TotalDelta += deltaTimeSeconds;
            }
        }
    }
}
