using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using EvoLife.Environment;

namespace EvoLife.EditorTools
{
    /// <summary>
    /// Opens EvoLifeDemo in Play Mode. NightStillCli.EnterPlayNight jumps to midnight
    /// and leaves the Editor open. Do not pass -batchmode.
    /// </summary>
    public static class NightStillCli
    {
        const string Scene = "Assets/EvoLife/Scenes/EvoLifeDemo.unity";
        const string PendingKey = "EvoLife.NightStill.Pending";
        const string PlayNightKey = "EvoLife.PlayNight.Pending";
        const string OutDir = "ObservationCaptures/NightMoonStills";

        [InitializeOnLoadMethod]
        static void Watch()
        {
            EditorApplication.playModeStateChanged -= OnPlay;
            EditorApplication.playModeStateChanged += OnPlay;
            EditorApplication.update -= OnUpdate;
            EditorApplication.update += OnUpdate;
        }

        public static void EnterPlay()
        {
            if (!EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single).IsValid())
                throw new System.InvalidOperationException("Failed to open " + Scene);

            FocusGameView();
            System.IO.Directory.CreateDirectory(Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../" + OutDir)));
            SessionState.SetBool(PendingKey, true);
            EditorApplication.isPlaying = true;
        }

        public static void EnterPlayNight()
        {
            SessionState.SetBool(PendingKey, false);
            if (!EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single).IsValid())
                throw new System.InvalidOperationException("Failed to open " + Scene);

            FocusGameView();
            SessionState.SetBool(PlayNightKey, true);
            EditorApplication.isPlaying = true;
        }

        static void OnPlay(PlayModeStateChange state)
        {
            if (SessionState.GetBool(PendingKey, false) && state == PlayModeStateChange.EnteredPlayMode)
                Debug.Log("NightStillCli entered Play Mode");
            if (SessionState.GetBool(PlayNightKey, false) && state == PlayModeStateChange.EnteredPlayMode)
                Debug.Log("NightStillCli entered Play Mode at night");
        }

        static void OnUpdate()
        {
            if (SessionState.GetBool(PendingKey, false))
            {
                var done = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../" + OutDir, "DONE.txt"));
                if (System.IO.File.Exists(done))
                {
                    SessionState.SetBool(PendingKey, false);
                    if (EditorApplication.isPlaying)
                        EditorApplication.isPlaying = false;
                    EditorApplication.delayCall += () => EditorApplication.Exit(0);
                    return;
                }
            }

            if (!SessionState.GetBool(PlayNightKey, false) || !EditorApplication.isPlaying) return;
            var dayNight = Object.FindAnyObjectByType<DayNightManager>();
            if (dayNight == null) return;
            dayNight.JumpToNormalizedTime(0.75f);
            SessionState.SetBool(PlayNightKey, false);
            Debug.Log("NightStillCli jumped to midnight");
        }

        static void FocusGameView()
        {
            var gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (gameViewType == null) return;
            var window = EditorWindow.GetWindow(gameViewType, false, "Game", true);
            window.Focus();
        }
    }
}

