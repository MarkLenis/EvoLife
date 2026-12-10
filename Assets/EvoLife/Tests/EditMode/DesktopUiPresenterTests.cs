using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using EvoLife.Common;
using EvoLife.UI;

namespace EvoLife.Tests
{
    public sealed class CreatureInspectorPresenterTests
    {
        [Test]
        public void Build_NoSelection_ShowsEmptyReason()
        {
            var model = CreatureInspectorPresenter.Build(null);
            Assert.IsFalse(model.HasSelection);
            Assert.AreEqual(CreatureInspectorPresenter.NoSelection, model.EmptyReason);
            Assert.AreEqual(CreatureInspectorPresenter.Unavailable, model.CreatureId);
            Assert.AreEqual(CanonicalTraitNames.InSchemaOrder.Length, model.Traits.Length);
        }

        [Test]
        public void Build_ClearedSelection_UsesClearedReason()
        {
            var model = CreatureInspectorPresenter.Build(new SelectedCreatureSnapshot
            {
                HasSelection = true,
                HostDestroyed = true
            });
            Assert.IsFalse(model.HasSelection);
            Assert.AreEqual(CreatureInspectorPresenter.SelectionCleared, model.EmptyReason);
        }

        [Test]
        public void Build_LivingCreature_CopiesIdentityBiologyAndPolicy()
        {
            var snapshot = LivingSnapshot();
            var model = CreatureInspectorPresenter.Build(snapshot);
            Assert.IsTrue(model.HasSelection);
            Assert.AreEqual("Creature:7", model.CreatureId);
            Assert.AreEqual("deer", model.Species);
            Assert.AreEqual("herbivore", model.Role);
            Assert.AreEqual("2", model.Generation);
            Assert.AreEqual("Creature:1", model.ParentA);
            Assert.AreEqual("Creature:2", model.ParentB);
            Assert.AreEqual("3", model.OffspringCount);
            Assert.AreEqual("ScriptedBaseline", model.PolicyKind);
            Assert.AreEqual(PolicyKindNames.ScriptedBaseline, model.PolicyWireName);
            Assert.AreEqual("alive", model.Alive);
            Assert.AreEqual("—", model.DeathCause);
            Assert.AreEqual("10 / 100", model.Age);
            Assert.AreEqual("80 / 100", model.Health);
            Assert.AreEqual("Walking", model.CurrentActivity);
            Assert.AreEqual("SeekFood", model.ScriptedMotive);
            Assert.AreEqual("0.50", model.Forward);
            Assert.AreEqual("eat", model.InteractionRequest);
            StringAssert.Contains("IDENTITY", model.SummaryText);
        }

        [Test]
        public void Build_DeadCreature_ShowsDeathCause()
        {
            var snapshot = LivingSnapshot();
            ((StubVitalState)snapshot.Vitals).IsAlive = false;
            ((StubVitalState)snapshot.Vitals).CauseOfDeath = DeathCause.Starvation;
            var model = CreatureInspectorPresenter.Build(snapshot);
            Assert.AreEqual("dead", model.Alive);
            Assert.AreEqual("starvation", model.DeathCause);
        }

        [Test]
        public void Build_SleepAndPackDiagnosticsAreVisible()
        {
            var snapshot = LivingSnapshot();
            snapshot.WorldPosition = new Vector3(3f, 0f, 4f);
            snapshot.Sleep = new StubSleepState
            {
                IsSleeping = true,
                SleepPhase = SleepPhase.Sleeping,
                SleepBoutKind = SleepBoutKind.Circadian,
                SleepRemainingSeconds = 12.5f,
                BedPosition = new Vector3(8f, 0f, 6f)
            };
            snapshot.SocialGroup = new StubSocialGroup
            {
                GroupId = 9,
                GroupMemberCount = 4,
                NearbyMemberCount = 2,
                IsGroupLeader = false,
                GroupCenter = Vector3.zero
            };

            var model = CreatureInspectorPresenter.Build(snapshot);
            Assert.That(model.SleepState, Is.EqualTo("Sleeping"));
            Assert.That(model.SleepBout, Is.EqualTo("Circadian"));
            Assert.That(model.SleepRemaining, Is.EqualTo("12.5 s"));
            Assert.That(model.SleepBed, Is.EqualTo("(8.0, 6.0)"));
            Assert.That(model.SocialGroupId, Is.EqualTo("9"));
            Assert.That(model.GroupSize, Is.EqualTo("4"));
            Assert.That(model.NearbyGroupMembers, Is.EqualTo("2"));
            Assert.That(model.GroupCenterDistance, Is.EqualTo("5.0 m"));
        }

        [Test]
        public void Build_MissingAiDebug_MarksDecisionFieldsUnavailable()
        {
            var snapshot = LivingSnapshot();
            snapshot.AiDebug = null;
            snapshot.Activity = null;
            snapshot.Episode = null;
            snapshot.LivingOffspringCount = null;
            var model = CreatureInspectorPresenter.Build(snapshot);
            Assert.AreEqual(CreatureInspectorPresenter.Unavailable, model.ControlMode);
            Assert.AreEqual(CreatureInspectorPresenter.Unavailable, model.Forward);
            Assert.AreEqual(CreatureInspectorPresenter.Unavailable, model.ScriptedMotive);
            Assert.AreEqual(CreatureInspectorPresenter.Unavailable, model.CurrentActivity);
            Assert.AreEqual(CreatureInspectorPresenter.Unavailable, model.EpisodeReturn);
            Assert.AreEqual(CreatureInspectorPresenter.Unavailable, model.OffspringCount);
        }

        [Test]
        public void CanonicalTraits_AreLookedUpInSchemaOrder()
        {
            var genome = new StubGenomeTraits(
                (CanonicalTraitNames.MaximumAge, 9f),
                (CanonicalTraitNames.BaseMovementSpeed, 1.5f),
                (CanonicalTraitNames.Aggression, 0.4f));
            var traits = CreatureInspectorPresenter.BuildTraits(genome);
            Assert.AreEqual(CanonicalTraitNames.InSchemaOrder.Length, traits.Length);
            for (var i = 0; i < traits.Length; i++)
            {
                Assert.AreEqual(CanonicalTraitNames.InSchemaOrder[i], traits[i].Name);
            }

            Assert.IsTrue(traits[0].Found);
            Assert.AreEqual("1.5", traits[0].Value);
            Assert.IsFalse(traits[1].Found);
            Assert.AreEqual(CreatureInspectorPresenter.Unavailable, traits[1].Value);
        }

        [Test]
        public void CountLivingOffspring_MatchesParentIds()
        {
            var parent = new CreatureId(10);
            var views = new IAnalyticsCreatureView[]
            {
                new StubAnalyticsView
                {
                    Lineage = new StubLineage { ParentA = parent, ParentB = new CreatureId(11) }
                },
                new StubAnalyticsView
                {
                    Lineage = new StubLineage { ParentA = new CreatureId(3), ParentB = parent }
                },
                new StubAnalyticsView
                {
                    Lineage = new StubLineage { ParentA = new CreatureId(1), ParentB = new CreatureId(2) }
                }
            };
            Assert.AreEqual(2, CreatureInspectorPresenter.CountLivingOffspring(parent, views));
            Assert.AreEqual(0, CreatureInspectorPresenter.CountLivingOffspring(parent, null));
        }

        static SelectedCreatureSnapshot LivingSnapshot()
        {
            return new SelectedCreatureSnapshot
            {
                HasSelection = true,
                Identity = new StubIdentity
                {
                    Id = new CreatureId(7),
                    Role = CreatureRole.Herbivore,
                    SpeciesId = "deer"
                },
                Lineage = new StubLineage
                {
                    Generation = 2,
                    ParentA = new CreatureId(1),
                    ParentB = new CreatureId(2)
                },
                Policy = new StubPolicyOwner { PolicyKind = AgentPolicyKind.ScriptedBaseline },
                Vitals = new StubVitalState
                {
                    IsAlive = true,
                    Age = 10f,
                    MaxAge = 100f,
                    Health = 80f,
                    MaxHealth = 100f,
                    Hunger = 20f,
                    MaxHunger = 100f,
                    Thirst = 15f,
                    MaxThirst = 100f,
                    Energy = 50f,
                    MaxEnergy = 100f
                },
                Activity = new StubActivity { CurrentActivity = "Walking" },
                Genome = new StubGenomeTraits(
                    (CanonicalTraitNames.BaseMovementSpeed, 2f),
                    (CanonicalTraitNames.SprintSpeed, 4f)),
                Episode = new StubEpisodeMetrics { HasEpisodeReturn = false },
                AiDebug = new StubAiDebug
                {
                    ControlMode = "ScriptedBaseline",
                    BehaviorName = "EvoLifeHerbivore",
                    Forward = 0.5f,
                    Turn = -0.25f,
                    SprintOrEffort = 0.1f,
                    InteractionRequest = "eat",
                    HasScriptedMotive = true,
                    ScriptedMotive = "SeekFood"
                },
                LivingOffspringCount = 3
            };
        }
    }

    public sealed class PolicyDisplayFormatterTests
    {
        [Test]
        public void FormatKind_DoesNotRankPolicies()
        {
            Assert.AreEqual("ScriptedBaseline", PolicyDisplayFormatter.FormatKind(AgentPolicyKind.ScriptedBaseline));
            Assert.AreEqual("LearnedPpo", PolicyDisplayFormatter.FormatKind(AgentPolicyKind.LearnedPpo));
            Assert.AreEqual(PolicyKindNames.LearnedPpo, PolicyDisplayFormatter.FormatWireName(AgentPolicyKind.LearnedPpo));
            StringAssert.Contains("model-a", PolicyDisplayFormatter.FormatKindAndModel(AgentPolicyKind.LearnedPpo, "model-a"));
            Assert.AreEqual("ScriptedBaseline", PolicyDisplayFormatter.FormatKindAndModel(AgentPolicyKind.ScriptedBaseline, "model-a"));
        }

        [Test]
        public void FormatKind_NullOwner_IsUnavailable()
        {
            Assert.AreEqual(PolicyDisplayFormatter.Unavailable, PolicyDisplayFormatter.FormatKind((IPolicyKindOwner)null));
            Assert.AreEqual(PolicyDisplayFormatter.Unavailable, PolicyDisplayFormatter.FormatModelId(""));
        }
    }

    public sealed class RatioFormatterTests
    {
        [Test]
        public void PredatorPrey_ZeroPopulation_IsNotAvailable()
        {
            Assert.AreEqual(RatioFormatter.NotAvailable, RatioFormatter.PredatorPrey(0, 0));
        }

        [Test]
        public void PredatorPrey_ZeroDenominator_IsNotAvailable()
        {
            Assert.AreEqual(RatioFormatter.NotAvailable, RatioFormatter.PredatorPrey(4, 0));
        }

        [Test]
        public void PredatorPrey_NormalRatio()
        {
            Assert.AreEqual("0.25", RatioFormatter.PredatorPrey(1, 4));
        }
    }

    public sealed class EventPanelPresenterTests
    {
        [Test]
        public void FormatActiveList_Empty_IsNone()
        {
            Assert.AreEqual("none", EventPanelPresenter.FormatActiveList(null, 10f));
            Assert.AreEqual("none", EventPanelPresenter.FormatActiveList(new IReadOnlyEnvironmentalEvent[0], 10f));
        }

        [Test]
        public void FormatActiveList_IncludesRemainingDuration()
        {
            var events = new IReadOnlyEnvironmentalEvent[]
            {
                new StubEvent
                {
                    Kind = EnvironmentalEventKind.Drought,
                    IsActive = true,
                    StartedAtSimulationTime = 5f,
                    EndsAtSimulationTime = 20f
                },
                new StubEvent
                {
                    Kind = EnvironmentalEventKind.Wildfire,
                    IsActive = true,
                    StartedAtSimulationTime = 10f,
                    EndsAtSimulationTime = 10f
                }
            };
            var text = EventPanelPresenter.FormatActiveList(events, 8f);
            StringAssert.Contains("drought (12.0s remaining)", text);
            StringAssert.Contains("wildfire", text);
        }

        [Test]
        public void TriggerableKinds_CoverConfiguredEvents()
        {
            Assert.AreEqual(5, EventPanelPresenter.TriggerableKinds.Length);
            Assert.AreEqual("heat_wave", EventPanelPresenter.FormatKind(EnvironmentalEventKind.HeatWave));
        }
    }

    public sealed class EcosystemHudPresenterTests
    {
        [Test]
        public void Build_ListsEverySpeciesAndOverallPopulation()
        {
            var population = new StubPopulation
            {
                HerbivoreCount = 2,
                PredatorCount = 1,
                TotalAlive = 3,
                Births = 5,
                Deaths = 2
            };
            var views = new IAnalyticsCreatureView[]
            {
                new StubAnalyticsView { Identity = new StubIdentity { SpeciesId = "deer", Role = CreatureRole.Herbivore } },
                new StubAnalyticsView { Identity = new StubIdentity { SpeciesId = "deer", Role = CreatureRole.Herbivore } },
                new StubAnalyticsView { Identity = new StubIdentity { SpeciesId = "wolf", Role = CreatureRole.Predator } }
            };

            var model = EcosystemHudPresenter.Build(population, null, views, null, 0f);

            StringAssert.Contains("3 ALIVE", model.PopulationTitle);
            StringAssert.Contains("deer (prey): 2", model.SpeciesBreakdown);
            StringAssert.Contains("wolf (predator): 1", model.SpeciesBreakdown);
            StringAssert.Contains("Births 5", model.SpeciesBreakdown);
            StringAssert.Contains("Deaths 2", model.SpeciesBreakdown);
        }

        [Test]
        public void Build_ExposesSeasonProgressAndEcologicalEffects()
        {
            var seasons = new StubSeason
            {
                Season = SeasonKind.Autumn,
                NormalizedSeason = 0.375f,
                ForageMultiplier = 0.72f,
                TemperatureNormalized = 0.45f
            };

            var model = EcosystemHudPresenter.Build(null, seasons, null, null, 0f);

            StringAssert.Contains("Autumn", model.SeasonLabel);
            StringAssert.Contains("38%", model.SeasonLabel);
            StringAssert.Contains("Forage 0.72x", model.SeasonDetails);
            StringAssert.Contains("Temperature 45%", model.SeasonDetails);
            Assert.AreEqual(0.375f, model.NormalizedSeason, 0.0001f);
        }
    }

    public sealed class SimulationControlPresenterTests
    {
        [Test]
        public void SpeedPresets_AreOneTwoFiveTen()
        {
            CollectionAssert.AreEqual(
                new[] { 1f, 2f, 5f, 10f },
                SimulationSpeedPresets.Values);
        }

        [Test]
        public void PlayableCycle_IsOneTwoFour()
        {
            CollectionAssert.AreEqual(
                new[] { 1f, 2f, 4f },
                SimulationSpeedPresets.PlayableCycle);
        }

        [Test]
        public void Build_ReadsClockAndMarksReloadRequired()
        {
            var clock = new StubClock { SimulationTimeSeconds = 12.5f, TimeScale = 2f, IsPaused = true };
            var model = SimulationControlPresenter.Build(clock, "run-a", "drought", "Running");
            Assert.AreEqual(12.5f, model.SimulationTimeSeconds);
            Assert.AreEqual(2f, model.TimeScale);
            Assert.IsTrue(model.IsPaused);
            Assert.AreEqual("paused", model.StatusLabel);
            Assert.AreEqual("run-a", model.ExperimentName);
            Assert.AreEqual("drought", model.Scenario);
            Assert.AreEqual("Running", model.RunState);
            Assert.IsTrue(model.RestartRequiresSceneReload);
            StringAssert.Contains("Reload the scene", model.RestartNote);
        }

        [Test]
        public void PauseResumeAndSpeed_UseClockControl()
        {
            var clock = new StubClock { TimeScale = 1f };
            SimulationControlPresenter.Pause(clock);
            Assert.IsTrue(clock.IsPaused);
            SimulationControlPresenter.Resume(clock);
            Assert.IsFalse(clock.IsPaused);
            SimulationControlPresenter.SetSpeed(clock, 5f);
            Assert.AreEqual(5f, clock.TimeScale);
        }
    }

    public sealed class ChartRingBufferTests
    {
        [Test]
        public void Capacity_IsBoundedAndDropsOldest()
        {
            var buffer = new ChartRingBuffer(3);
            Assert.AreEqual(3, buffer.Capacity);
            buffer.Push(1f);
            buffer.Push(2f);
            buffer.Push(3f);
            buffer.Push(4f);
            Assert.AreEqual(3, buffer.Count);
            var copy = new float[8];
            var written = buffer.CopyChronological(copy);
            Assert.AreEqual(3, written);
            Assert.AreEqual(2f, copy[0]);
            Assert.AreEqual(3f, copy[1]);
            Assert.AreEqual(4f, copy[2]);
            Assert.AreEqual(4f, buffer.Latest());
        }

        [Test]
        public void Sampler_RespectsIntervalAndCapacity()
        {
            var sampler = new DashboardChartSampler(4);
            Assert.AreEqual(4, sampler.Capacity);
            var model = new DashboardModel
            {
                HerbivoresAlive = 1,
                PredatorsAlive = 2,
                Births = 3,
                Deaths = 4,
                PlantAbundance = "0.50"
            };
            Assert.IsTrue(sampler.TrySample(0f, model, 1f, 1.5f));
            Assert.IsFalse(sampler.TrySample(0.5f, model, 1f, 1.5f));
            Assert.IsTrue(sampler.TrySample(1f, model, 1f, 1.6f));
            StringAssert.Contains("1", sampler.HerbivoreSparkline());
        }
    }

    public sealed class DashboardPresenterTests
    {
        [Test]
        public void Build_ZeroPopulation_SafeRatios()
        {
            var model = DashboardPresenter.Build(new DashboardInputs
            {
                Population = new StubPopulation(),
                Clock = new StubClock()
            });
            Assert.AreEqual(0, model.TotalAlive);
            Assert.AreEqual(RatioFormatter.NotAvailable, model.PredatorPreyRatio);
            Assert.AreEqual(DashboardPresenter.Unavailable, model.PlantAbundance);
        }

        [Test]
        public void MeanTrait_AveragesLivingGenomes()
        {
            var views = new IAnalyticsCreatureView[]
            {
                new StubAnalyticsView
                {
                    GenomeTraits = new StubGenomeTraits((CanonicalTraitNames.BaseMovementSpeed, 2f))
                },
                new StubAnalyticsView
                {
                    GenomeTraits = new StubGenomeTraits((CanonicalTraitNames.BaseMovementSpeed, 4f))
                }
            };
            Assert.AreEqual(3f, DashboardPresenter.MeanTrait(views, CanonicalTraitNames.BaseMovementSpeed));
            Assert.IsNull(DashboardPresenter.MeanTrait(views, "missing"));
        }
    }

    public sealed class CreatureSelectionStateTests
    {
        [Test]
        public void Clear_EmitsChangedAndDropsSelection()
        {
            var host = new GameObject("SelectionHost");
            try
            {
                var state = new CreatureSelectionState();
                var fires = 0;
                state.Changed += () => fires++;
                state.Select(host, new SelectedCreatureSnapshot { HasSelection = true });
                Assert.AreEqual(1, fires);
                Assert.IsTrue(state.HasSelection);
                state.Clear();
                Assert.AreEqual(2, fires);
                Assert.IsFalse(state.HasSelection);
                Assert.IsFalse(CreatureInspectorPresenter.Build(state.Snapshot).HasSelection);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }

    public sealed class AiDebugVisualizationSettingsTests
    {
        [Test]
        public void ShouldDraw_DisabledByDefaultAndSelectedOnly()
        {
            AiDebugVisualizationSettings.GlobalEnabled = false;
            AiDebugVisualizationSettings.SelectedCreatureOnly = true;
            Assert.IsFalse(AiDebugVisualizationSettings.ShouldDraw(true));
            AiDebugVisualizationSettings.GlobalEnabled = true;
            Assert.IsTrue(AiDebugVisualizationSettings.ShouldDraw(true));
            Assert.IsFalse(AiDebugVisualizationSettings.ShouldDraw(false));
            AiDebugVisualizationSettings.SelectedCreatureOnly = false;
            Assert.IsTrue(AiDebugVisualizationSettings.ShouldDraw(false));
            AiDebugVisualizationSettings.GlobalEnabled = false;
            AiDebugVisualizationSettings.SelectedCreatureOnly = true;
        }
    }

    public sealed class WorldClockPresenterTests
    {
        [Test]
        public void Build_NoDayNight_ReportsUnknownDayButKeepsSpeed()
        {
            var model = WorldClockPresenter.Build(null, new StubClock { TimeScale = 4f });
            Assert.IsFalse(model.HasDayNight);
            Assert.AreEqual(WorldClockPresenter.UnknownDay, model.DayLabel);
            Assert.AreEqual("4x", model.SpeedLabel);
        }

        [Test]
        public void Build_ReadsDayNumberPhaseAndClockFace()
        {
            var dayNight = new StubDayNightState
            {
                DayNumber = 4,
                NormalizedTimeOfDay = 0.75f,
                IsNight = true
            };
            var model = WorldClockPresenter.Build(dayNight, new StubClock { TimeScale = 2f });
            Assert.AreEqual(4, model.DayNumber);
            Assert.AreEqual("Day 4", model.DayLabel);
            Assert.AreEqual("Night", model.PhaseLabel);
            Assert.AreEqual("00:00", model.TimeOfDayLabel);
            Assert.AreEqual("2x", model.SpeedLabel);
        }

        [Test]
        public void Build_PausedClock_ReportsPausedRatherThanScale()
        {
            var model = WorldClockPresenter.Build(
                new StubDayNightState(),
                new StubClock { TimeScale = 2f, IsPaused = true });
            Assert.IsTrue(model.IsPaused);
            Assert.AreEqual("Paused", model.SpeedLabel);
            Assert.AreEqual(2f, model.TimeScale);
        }

        [Test]
        public void FormatTimeOfDay_PutsSunriseAtSixAndNoonAtTwelve()
        {
            Assert.AreEqual("06:00", WorldClockPresenter.FormatTimeOfDay(0f), "cycle start is sunrise");
            Assert.AreEqual("12:00", WorldClockPresenter.FormatTimeOfDay(0.25f), "the lighting curve peaks at solar noon");
            Assert.AreEqual("18:00", WorldClockPresenter.FormatTimeOfDay(0.5f), "the night phase starts at dusk");
            Assert.AreEqual("00:00", WorldClockPresenter.FormatTimeOfDay(0.75f), "midnight is the darkest point");
        }

        [Test]
        public void FormatTimeOfDay_ClampsOutOfRangeInputToACycleBoundary()
        {
            // Both ends of the cycle are sunrise, so clamping either way lands on 06:00.
            Assert.AreEqual("06:00", WorldClockPresenter.FormatTimeOfDay(-1f));
            Assert.AreEqual("06:00", WorldClockPresenter.FormatTimeOfDay(2f));
        }

        [Test]
        public void ClockFace_AgreesWithThePhaseLabel()
        {
            for (var t = 0f; t < 1f; t += 0.05f)
            {
                var model = WorldClockPresenter.Build(
                    new StubDayNightState { NormalizedTimeOfDay = t, IsNight = t >= 0.5f },
                    new StubClock());
                var hour = int.Parse(model.TimeOfDayLabel.Substring(0, 2));
                var darkHour = hour >= 18 || hour < 6;
                Assert.AreEqual(
                    model.IsNight,
                    darkHour,
                    "at t=" + t + " the label said " + model.PhaseLabel + " " + model.TimeOfDayLabel);
            }
        }

        [Test]
        public void IsSpeedSelected_MatchesActivePreset()
        {
            Assert.IsTrue(WorldClockPresenter.IsSpeedSelected(2f, SimulationSpeedPresets.Two));
            Assert.IsFalse(WorldClockPresenter.IsSpeedSelected(2f, SimulationSpeedPresets.Four));
        }
    }

    public sealed class CreatureHudPresenterTests
    {
        [Test]
        public void Build_NoSelection_PromptsTheClick()
        {
            var model = CreatureHudPresenter.Build(null);
            Assert.IsFalse(model.HasSelection);
            Assert.AreEqual(CreatureHudPresenter.NoSelection, model.EmptyReason);
            Assert.AreEqual(GameHudBuilder.MeterCount, model.Meters.Length);
            Assert.IsFalse(model.Meters[0].HasValue);
        }

        [Test]
        public void Build_DestroyedHost_ReportsSelectionLost()
        {
            var model = CreatureHudPresenter.Build(new CreatureHudInputs
            {
                Selection = new SelectedCreatureSnapshot { HasSelection = true, HostDestroyed = true }
            });
            Assert.IsFalse(model.HasSelection);
            Assert.AreEqual(CreatureHudPresenter.SelectionLost, model.EmptyReason);
        }

        [Test]
        public void Build_LivingCreature_TitlesTypesAndMeters()
        {
            var model = CreatureHudPresenter.Build(Inputs());
            Assert.IsTrue(model.HasSelection);
            Assert.AreEqual("Deer #7", model.Title);
            Assert.AreEqual("Herbivore", model.TypeLabel);
            Assert.AreEqual(CreatureRole.Herbivore, model.Role);
            Assert.IsTrue(model.IsAlive);
            StringAssert.Contains("Gen 2", model.Subtitle);
            StringAssert.Contains("Grazing", model.StatusLine);

            CollectionAssert.AreEqual(
                new[] { "Health", "Hunger", "Thirst", "Energy", "Age" },
                System.Array.ConvertAll(model.Meters, m => m.Label));
        }

        [Test]
        public void Meters_ScoreNeedsByPolarity()
        {
            var vitals = new StubVitalState
            {
                Health = 90f,
                Hunger = 85f,
                Thirst = 60f,
                Energy = 12f,
                Age = 50f
            };
            var meters = CreatureHudPresenter.BuildMeters(vitals, 100f);
            Assert.AreEqual(HudMeterSeverity.Good, meters[0].Severity);
            Assert.AreEqual(HudMeterSeverity.Critical, meters[1].Severity, "a nearly full hunger bar is critical");
            Assert.AreEqual(HudMeterSeverity.Caution, meters[2].Severity);
            Assert.AreEqual(HudMeterSeverity.Critical, meters[3].Severity, "a nearly empty energy bar is critical");
            Assert.AreEqual(HudMeterSeverity.Neutral, meters[4].Severity);
            Assert.AreEqual(0.85f, meters[1].Fill, 0.0001f);
            StringAssert.Contains("85%", meters[1].Value);
        }

        [Test]
        public void Meters_MissingCapacityIsUnknownRatherThanFull()
        {
            var meters = CreatureHudPresenter.BuildMeters(
                new StubVitalState { MaxHealth = 0f, MaxAge = 0f },
                0f);
            Assert.IsFalse(meters[0].HasValue);
            Assert.AreEqual(HudMeterSeverity.Unknown, meters[0].Severity);
            Assert.AreEqual(0f, meters[0].Fill);
            Assert.IsFalse(meters[4].HasValue);
        }

        [Test]
        public void AgeMeter_ReadsInDaysWhenDayLengthIsKnown()
        {
            var inputs = Inputs();
            ((StubVitalState)inputs.Selection.Vitals).Age = 240f;
            ((StubVitalState)inputs.Selection.Vitals).MaxAge = 600f;
            inputs.DayDurationSeconds = 120f;
            var age = CreatureHudPresenter.Build(inputs).Meters[4];
            StringAssert.Contains("2.0d / 5.0d", age.Value);
            StringAssert.Contains("adult", age.Value);
        }

        [Test]
        public void AgeMeter_FallsBackToSecondsWithoutADayLength()
        {
            var inputs = Inputs();
            inputs.DayDurationSeconds = 0f;
            StringAssert.Contains("10s / 100s", CreatureHudPresenter.Build(inputs).Meters[4].Value);
        }

        [Test]
        public void Facts_CoverLineageIntentAndThreat()
        {
            var facts = CreatureHudPresenter.Build(Inputs()).Facts;
            var lookup = new Dictionary<string, string>();
            for (var i = 0; i < facts.Length; i++)
            {
                lookup[facts[i].Label] = facts[i].Value;
            }

            Assert.AreEqual("Creature:7", lookup["ID"]);
            Assert.AreEqual("deer", lookup["Species"]);
            Assert.AreEqual("2", lookup["Generation"]);
            Assert.AreEqual("Creature:1 + Creature:2", lookup["Parents"]);
            Assert.AreEqual("3", lookup["Offspring"]);
            Assert.AreEqual("Grazing", lookup["Doing"]);
            StringAssert.Contains("12.5m", lookup["Threat"]);
            Assert.IsFalse(lookup.ContainsKey("Died of"), "a living animal has no cause of death");
        }

        [Test]
        public void Facts_FounderAndClearThreatReadPlainly()
        {
            var inputs = Inputs();
            inputs.Selection.Lineage = new StubLineage { Generation = 0 };
            inputs.Selection.Threat = new StubThreatResponse { HasThreat = false };
            var facts = CreatureHudPresenter.Build(inputs).Facts;
            var lookup = new Dictionary<string, string>();
            for (var i = 0; i < facts.Length; i++)
            {
                lookup[facts[i].Label] = facts[i].Value;
            }

            Assert.AreEqual("founder", lookup["Parents"]);
            Assert.AreEqual("clear", lookup["Threat"]);
        }

        [Test]
        public void Build_DeadCreature_AddsDeathCause()
        {
            var inputs = Inputs();
            var vitals = (StubVitalState)inputs.Selection.Vitals;
            vitals.IsAlive = false;
            vitals.CauseOfDeath = DeathCause.Starvation;
            var model = CreatureHudPresenter.Build(inputs);
            Assert.IsFalse(model.IsAlive);
            StringAssert.Contains("dead", model.Subtitle);
            var facts = model.Facts;
            Assert.AreEqual("Died of", facts[facts.Length - 1].Label);
            Assert.AreEqual("starvation", facts[facts.Length - 1].Value);
        }

        [Test]
        public void Build_PredatorWithoutSpecies_FallsBackToRoleTitle()
        {
            var inputs = Inputs();
            inputs.Selection.Identity = new StubIdentity
            {
                Id = new CreatureId(9),
                Role = CreatureRole.Predator,
                SpeciesId = ""
            };
            var model = CreatureHudPresenter.Build(inputs);
            Assert.AreEqual("Predator", model.Title);
            Assert.AreEqual(CreatureRole.Predator, model.Role);
        }

        [Test]
        public void LifeStage_TracksTheAgeFraction()
        {
            Assert.AreEqual("juvenile", CreatureHudPresenter.LifeStage(0.1f));
            Assert.AreEqual("adult", CreatureHudPresenter.LifeStage(0.5f));
            Assert.AreEqual("elder", CreatureHudPresenter.LifeStage(0.95f));
        }

        static CreatureHudInputs Inputs()
        {
            return new CreatureHudInputs
            {
                DayDurationSeconds = 0f,
                Selection = new SelectedCreatureSnapshot
                {
                    HasSelection = true,
                    Identity = new StubIdentity
                    {
                        Id = new CreatureId(7),
                        Role = CreatureRole.Herbivore,
                        SpeciesId = "deer"
                    },
                    Lineage = new StubLineage
                    {
                        Generation = 2,
                        ParentA = new CreatureId(1),
                        ParentB = new CreatureId(2)
                    },
                    Policy = new StubPolicyOwner { PolicyKind = AgentPolicyKind.ScriptedBaseline },
                    Vitals = new StubVitalState
                    {
                        IsAlive = true,
                        Health = 80f,
                        Hunger = 20f,
                        Thirst = 15f,
                        Energy = 50f,
                        Age = 10f,
                        MaxAge = 100f
                    },
                    Activity = new StubActivity { CurrentActivity = "Grazing" },
                    Intent = new StubAnimalIntent { Intent = AnimalIntentKind.Forage },
                    Threat = new StubThreatResponse
                    {
                        HasThreat = true,
                        ThreatResponse = ThreatResponseKind.Flee,
                        ThreatDistance = 12.5f
                    },
                    LivingOffspringCount = 3,
                    Genome = new StubGenomeTraits(
                        (CanonicalTraitNames.BaseMovementSpeed, 1.2f),
                        (CanonicalTraitNames.BodySize, 0.9f))
                }
            };
        }

        [Test]
        public void Facts_IncludeGenomeTraits()
        {
            var facts = CreatureHudPresenter.Build(Inputs()).Facts;
            var lookup = new Dictionary<string, string>();
            for (var i = 0; i < facts.Length; i++)
            {
                lookup[facts[i].Label] = facts[i].Value;
            }

            Assert.AreEqual("9 traits", lookup["Genetics"]);
            Assert.AreEqual("1.2", lookup["  Speed"]);
            Assert.AreEqual("0.9", lookup["  Body size"]);
            Assert.AreEqual(CreatureInspectorPresenter.Unavailable, lookup["  Vision"]);
        }
    }

    public sealed class CreatureIconFactoryTests
    {
        [Test]
        public void ForRole_CachesOneSpritePerRole()
        {
            var herbivore = CreatureIconFactory.ForRole(CreatureRole.Herbivore);
            var predator = CreatureIconFactory.ForRole(CreatureRole.Predator);
            Assert.IsNotNull(herbivore);
            Assert.IsNotNull(predator);
            Assert.AreNotSame(herbivore, predator);
            Assert.AreSame(herbivore, CreatureIconFactory.ForRole(CreatureRole.Herbivore));
            Assert.AreEqual(CreatureIconFactory.IconSize, herbivore.texture.width);
        }
    }

    sealed class StubActivity : IReadOnlyCreatureActivity
    {
        public string CurrentActivity { get; set; }
    }

    sealed class StubAnimalIntent : IReadOnlyAnimalIntent
    {
        public AnimalIntentKind Intent { get; set; }
        public Vector3 GoalPosition { get; set; }
        public bool HasGoal { get; set; }
        public float IntentAgeSeconds { get; set; }
    }

    sealed class StubSleepState : IReadOnlySleepState
    {
        public bool IsSleeping { get; set; }
        public float SleepRemainingSeconds { get; set; }
        public float SleepAnimationPlaybackRate { get; set; } = 1f;
        public SleepPhase SleepPhase { get; set; }
        public SleepBoutKind SleepBoutKind { get; set; }
        public Vector3 BedPosition { get; set; }
        public string SleepInterruptionReason { get; set; }
    }

    sealed class StubSocialGroup : ISocialGroupView
    {
        public int GroupId { get; set; }
        public bool IsGroupLeader { get; set; }
        public int GroupMemberCount { get; set; }
        public int NearbyMemberCount { get; set; }
        public Vector3 GroupCenter { get; set; }
        public Vector3 GroupHeading { get; set; }
        public Vector3 LeaderPosition { get; set; }
        public int FormationIndex { get; set; }
        public Vector3 NearestMemberDirection { get; set; }
        public float NearestMemberDistance { get; set; }
        public Vector3 SeparationDirection { get; set; }
        public float SeparationStrength { get; set; }
    }

    sealed class StubThreatResponse : IReadOnlyThreatResponse
    {
        public ThreatResponseKind ThreatResponse { get; set; }
        public bool HasThreat { get; set; }
        public Vector3 ThreatPosition { get; set; }
        public float ThreatDistance { get; set; }
        public bool ThreatIsActivelyHunting { get; set; }
    }

    sealed class StubAiDebug : IReadOnlyCreatureAiDebug
    {
        public string ControlMode { get; set; }
        public string BehaviorName { get; set; }
        public float Forward { get; set; }
        public float Turn { get; set; }
        public float SprintOrEffort { get; set; }
        public string InteractionRequest { get; set; }
        public bool HasScriptedMotive { get; set; }
        public string ScriptedMotive { get; set; }
        public float SensoryRange { get; set; }
        public float InteractionRange { get; set; }
        public float HeadingX { get; set; }
        public float HeadingZ { get; set; }
        public SensedTargetDebug NearestFood { get; set; }
        public SensedTargetDebug NearestWater { get; set; }
        public SensedTargetDebug NearestHerbivore { get; set; }
        public SensedTargetDebug NearestPredator { get; set; }
        public bool HasHeuristicTarget { get; set; }
        public SensedTargetDebug HeuristicTarget { get; set; }
    }

    sealed class StubEvent : IReadOnlyEnvironmentalEvent
    {
        public int EventId { get; set; }
        public EnvironmentalEventKind Kind { get; set; }
        public float StartedAtSimulationTime { get; set; }
        public float EndsAtSimulationTime { get; set; }
        public bool IsActive { get; set; }
    }

    sealed class StubClock : ISimulationClockControl
    {
        public float SimulationTimeSeconds { get; set; }
        public float DeltaTimeSeconds { get; set; }
        public float TimeScale { get; set; } = 1f;
        public bool IsPaused { get; set; }

        public void SetPaused(bool paused) => IsPaused = paused;

        public void SetTimeScale(float scale) => TimeScale = scale;
    }
}
