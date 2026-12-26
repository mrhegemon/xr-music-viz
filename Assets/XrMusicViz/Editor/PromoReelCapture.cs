using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using XrMusicViz.App;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Unity -batchmode -projectPath . -executeMethod XrMusicViz.EditorTools.PromoReelCapture.CaptureFromBatch
    ///   -promoReel &lt;folder&gt; [-promoClip vr-synth] [-promoFrames 48]
    /// Needs graphics. The capture exits the editor, so omit -quit.
    /// </summary>
    [InitializeOnLoad]
    public static class PromoReelCapture
    {
        const string QuitKey = "XrMusicViz.PromoQuitEditor";
        static double _startTime;

        static PromoReelCapture()
        {
            // Entering Play mode reloads the domain. Keep the request in SessionState
            // and register the completion check on the other side of that reload.
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("XR Music Viz/Capture Dynamic Promo Reel")]
        public static void CaptureFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Begin(false);
        }

        public static void CaptureFromBatch() => Begin(true);

        static void Begin(bool quitEditor)
        {
            string dir = Path.GetFullPath(MusicVizApp.PromoOutputDirectory() ?? "Builds/Promo/dynamic-frames");
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            SessionState.SetString(MusicVizApp.PromoDirectoryKey, dir);
            SessionState.SetBool(QuitKey, quitEditor);
            SessionState.EraseInt(MusicVizApp.PromoResultKey);
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (string.IsNullOrEmpty(SessionState.GetString(MusicVizApp.PromoDirectoryKey, ""))) return;
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                _startTime = EditorApplication.timeSinceStartup;
                EditorApplication.update += PollDone;
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.update -= PollDone;
                SessionState.EraseString(MusicVizApp.PromoDirectoryKey);
                SessionState.EraseInt(MusicVizApp.PromoResultKey);
                SessionState.EraseBool(QuitKey);
                UserSettings.Disabled = false;
            }
        }

        static void PollDone()
        {
            // Rely on completion of this take. Never accept a WAV from a prior run.
            int result = SessionState.GetInt(MusicVizApp.PromoResultKey, -1);
            if (result < 0)
            {
                if (EditorApplication.timeSinceStartup - _startTime < 900.0) return;
                Debug.LogError("XR Music Viz: promo capture timed out.");
                result = 1;
            }
            EditorApplication.update -= PollDone;
            bool quitEditor = SessionState.GetBool(QuitKey, false);
            EditorApplication.ExitPlaymode();
            if (quitEditor) EditorApplication.Exit(result);
        }
    }
}
