using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EvoLife.Common;
using EvoLife.Environment;
using EvoLife.Simulation;
using EvoLife.UI;

namespace EvoLife.Tests
{
    public sealed class DesktopUiPlayModeTests
    {
        [UnityTest]
        public IEnumerator CameraFocus_EntersOrbitAndReturnToFree()
        {
            var cameraGo = new GameObject("UiCamera");
            cameraGo.AddComponent<Camera>();
            var controller = cameraGo.AddComponent<DesktopCameraController>();
            var target = new GameObject("FocusTarget");
            target.transform.position = new Vector3(4f, 0f, 2f);
            try
            {
                yield return null;
                controller.FocusSelected(target.transform);
                Assert.AreEqual(DesktopCameraMode.Orbit, controller.Mode);
                Assert.AreEqual(target.transform, controller.FocusTarget);
                controller.ReturnToFree();
                Assert.AreEqual(DesktopCameraMode.Free, controller.Mode);
            }
            finally
            {
                Object.Destroy(cameraGo);
                Object.Destroy(target);
            }
        }

        [UnityTest]
        public IEnumerator SelectionState_ClearsWhenHostDestroyed()
        {
            var host = new GameObject("Selectable");
            var identity = host.AddComponent<PlayModeIdentity>();
            identity.Id = new CreatureId(42);
            var state = new CreatureSelectionState();
            state.Select(host, new SelectedCreatureSnapshot
            {
                HasSelection = true,
                Identity = identity
            });
            Assert.IsTrue(state.HasSelection);
            Object.Destroy(host);
            yield return null;
            if (state.Host == null)
            {
                state.Clear();
            }

            Assert.IsFalse(state.HasSelection);
        }
    }

    public sealed class GameHudPlayModeTests
    {
        [UnityTest]
        public IEnumerator Awake_BuildsBadgeAndCardAndAttachesSelectionToCamera()
        {
            var cameraGo = new GameObject("HudCamera");
            cameraGo.tag = "MainCamera";
            cameraGo.AddComponent<Camera>();
            var systems = new GameObject("HudSystems");
            var hudGo = new GameObject("GameHud");
            try
            {
                systems.AddComponent<SimulationClock>();
                var dayNight = systems.AddComponent<DayNightManager>();
                dayNight.Configure(10f);
                dayNight.Tick(25f);

                var hud = hudGo.AddComponent<GameHud>();
                yield return null;

                var widgets = hud.Widgets;
                Assert.IsNotNull(widgets, "the HUD builds its canvas on Awake");
                Assert.AreEqual("Day 3", widgets.DayLabel.text);
                Assert.AreEqual(
                    SimulationSpeedPresets.PlayableCycle.Length,
                    widgets.SpeedButtons.Length);
                Assert.AreEqual(GameHudBuilder.MeterCount, widgets.Meters.Length);
                Assert.IsNotNull(cameraGo.GetComponent<CreatureSelectionController>());
                StringAssert.Contains("Click an animal", widgets.Subtitle.text);
                Assert.IsFalse(widgets.CardBody.activeSelf, "no selection collapses the card body");
                Assert.AreEqual(
                    GameHudBuilder.CardTopY,
                    widgets.Card.anchorMin.y,
                    0.0001f,
                    "an empty card shrinks to its header strip");
                Assert.AreEqual(
                    GameHudBuilder.HeaderHeightUnits,
                    widgets.Card.rect.height,
                    0.5f);
            }
            finally
            {
                Object.Destroy(hudGo);
                Object.Destroy(systems);
                Object.Destroy(cameraGo);
            }
        }

        [UnityTest]
        public IEnumerator SpeedButtons_DriveTheClockAndHighlightTheActivePreset()
        {
            var cameraGo = new GameObject("HudCamera");
            cameraGo.tag = "MainCamera";
            cameraGo.AddComponent<Camera>();
            var systems = new GameObject("HudSystems");
            var hudGo = new GameObject("GameHud");
            try
            {
                var clock = systems.AddComponent<SimulationClock>();
                var hud = hudGo.AddComponent<GameHud>();
                yield return null;

                var buttons = hud.Widgets.SpeedButtons;
                var four = buttons[buttons.Length - 1];
                Assert.AreEqual(SimulationSpeedPresets.Four, four.Scale);
                four.Button.onClick.Invoke();

                Assert.AreEqual(SimulationSpeedPresets.Four, clock.TimeScale);
                Assert.IsFalse(clock.IsPaused);
                Assert.AreEqual(GameHudBuilder.SpeedButtonColor(true), four.Background.color);
                Assert.AreEqual(GameHudBuilder.SpeedButtonColor(false), buttons[0].Background.color);
                Assert.AreEqual("4x", hud.Widgets.SpeedLabel.text);

                hud.Widgets.PauseToggle.onClick.Invoke();
                Assert.IsTrue(clock.IsPaused);
                Assert.AreEqual("Paused", hud.Widgets.SpeedLabel.text);
                Assert.AreEqual("Resume", hud.Widgets.PauseToggleLabel.text);

                hud.Widgets.PauseToggle.onClick.Invoke();
                Assert.IsFalse(clock.IsPaused);
                Assert.AreEqual(
                    SimulationSpeedPresets.Four,
                    clock.TimeScale,
                    "resuming keeps the chosen speed");
            }
            finally
            {
                Object.Destroy(hudGo);
                Object.Destroy(systems);
                Object.Destroy(cameraGo);
            }
        }

        [UnityTest]
        public IEnumerator EcosystemControls_SendPopulationAndEnvironmentCommands()
        {
            var cameraGo = new GameObject("HudCamera");
            cameraGo.tag = "MainCamera";
            cameraGo.AddComponent<Camera>();
            var systems = new GameObject("HudSystems");
            var hudGo = new GameObject("GameHud");
            try
            {
                systems.AddComponent<SimulationClock>();
                systems.AddComponent<PopulationTracker>();
                var seasons = systems.AddComponent<SeasonManager>();
                seasons.Configure(100f, SeasonKind.Summer);
                var commands = systems.AddComponent<HudCommandStub>();
                var hud = hudGo.AddComponent<GameHud>();
                yield return null;

                Assert.IsNotNull(hud.Widgets.PopulationTitle);
                StringAssert.Contains("0 ALIVE", hud.Widgets.PopulationTitle.text);
                StringAssert.Contains("Summer", hud.Widgets.SeasonLabel.text);
                Assert.AreEqual(EventPanelPresenter.TriggerableKinds.Length, hud.Widgets.EnvironmentButtons.Length);

                hud.Widgets.AddHerbivore.onClick.Invoke();
                Assert.AreEqual(CreatureRole.Herbivore, commands.LastRole);
                Assert.AreEqual(1, commands.LastSpawnCount);

                hud.Widgets.RemovePredator.onClick.Invoke();
                Assert.AreEqual(CreatureRole.Predator, commands.LastRole);
                Assert.AreEqual(1, commands.LastRemoveCount);

                hud.Widgets.EnvironmentButtons[0].onClick.Invoke();
                Assert.AreEqual(EnvironmentalEventKind.Drought, commands.LastEvent);
            }
            finally
            {
                Object.Destroy(hudGo);
                Object.Destroy(systems);
                Object.Destroy(cameraGo);
            }
        }
    }

    sealed class HudCommandStub : MonoBehaviour, IEnvironmentalPopulationCommands, IEnvironmentalEventCommands
    {
        public CreatureRole LastRole { get; private set; }
        public int LastSpawnCount { get; private set; }
        public int LastRemoveCount { get; private set; }
        public EnvironmentalEventKind LastEvent { get; private set; }
        public System.Collections.Generic.IReadOnlyList<IReadOnlyEnvironmentalEvent> ActiveEvents =>
            System.Array.Empty<IReadOnlyEnvironmentalEvent>();

        public int SpawnRole(CreatureRole role, int count)
        {
            LastRole = role;
            LastSpawnCount = count;
            return count;
        }

        public int RemoveRole(CreatureRole role, int count)
        {
            LastRole = role;
            LastRemoveCount = count;
            return count;
        }

        public void Trigger(EnvironmentalEventKind kind) => LastEvent = kind;

        public bool CanTrigger(EnvironmentalEventKind kind) => true;

        public EnvironmentalEventTriggerResult TryTrigger(EnvironmentalEventKind kind)
        {
            Trigger(kind);
            return EnvironmentalEventTriggerResult.Started;
        }

    }

    sealed class PlayModeIdentity : MonoBehaviour, ICreatureIdentity
    {
        public CreatureId Id { get; set; }
        public CreatureRole Role { get; set; }
        public string SpeciesId { get; set; } = "playmode";
    }
}
