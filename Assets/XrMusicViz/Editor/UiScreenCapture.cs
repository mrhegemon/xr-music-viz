using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.XR.Management;
using XrMusicViz.App;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// One PNG per UI screen, in the editor or from a player.
    /// Menu: XR Music Viz / Capture UI Screens.
    /// Batch (graphics on, no -nographics, no -quit — the capture exits the editor):
    /// Unity -projectPath . -executeMethod XrMusicViz.EditorTools.UiScreenCapture.CaptureFromBatch -uiCaptureDir docs/ui/images/desktop-macos
    /// Players: -uiCapture &lt;dir&gt; -uiCaptureQuit
    /// Android: am start --es uiCapture persistent --es uiCaptureQuit 1
    /// Flat desktop captures turn Standalone XR init off for the play session and restore it after,
    /// so a machine whose OpenXR active runtime is Meta XR Simulator still records the windowed panel.
    /// </summary>
    [InitializeOnLoad]
    public static class UiScreenCapture
    {
        const string DirKey = "XrMusicViz.UiCaptureDir";
        const string QuitKey = "XrMusicViz.UiCaptureQuitEditor";
        const string HoldKey = "XrMusicViz.UiCaptureHold";
        const string NoteKey = "XrMusicViz.UiCaptureNote";
        const string RestoreKey = "XrMusicViz.UiCaptureRestoreInit";

        static UiScreenCapture()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                RestoreStandaloneInitIfNeeded();
            }
        }

        [MenuItem("XR Music Viz/Capture UI Screens")]
        public static void CaptureFromMenu()
        {
            Begin("Builds/UiScreens/editor", quitEditor: false, hold: 0.15f, note: "editor menu");
        }

        /// <summary>
        /// Unity -projectPath . -executeMethod XrMusicViz.EditorTools.UiScreenCapture.CaptureFromBatch -uiCaptureDir &lt;abs-or-relative&gt;
        /// Optional: -uiCaptureHold 0.2 -uiCaptureNote "desktop"
        /// </summary>
        public static void CaptureFromBatch()
        {
            string dir = GetArg("-uiCaptureDir") ?? "Builds/UiScreens/editor";
            float hold = 0.15f;
            string holdArg = GetArg("-uiCaptureHold");
            if (!string.IsNullOrEmpty(holdArg)) float.TryParse(holdArg, out hold);
            Begin(dir, quitEditor: true, hold: hold, note: GetArg("-uiCaptureNote") ?? "editor batch");
        }

        static void Begin(string directory, bool quitEditor, float hold, string note)
        {
            directory = Path.GetFullPath(directory);
            Directory.CreateDirectory(directory);
            PrepareFlatPlayMode();
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            TrySetGameViewSize(1600, 900);
            SessionState.SetString(DirKey, directory);
            SessionState.SetBool(QuitKey, quitEditor);
            SessionState.SetFloat(HoldKey, hold);
            SessionState.SetString(NoteKey, note ?? "");
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("XR Music Viz: exit Play mode, then run Capture UI Screens again.");
                return;
            }

            Debug.Log("XR Music Viz: UI screen capture → " + directory);
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode) return;
            string dir = SessionState.GetString(DirKey, "");
            if (string.IsNullOrEmpty(dir)) return;
            SessionState.EraseString(DirKey);
            var host = new GameObject("UiScreenCaptureHost");
            host.AddComponent<CaptureHost>().Configure(
                dir,
                SessionState.GetBool(QuitKey, false),
                SessionState.GetFloat(HoldKey, 0.15f),
                SessionState.GetString(NoteKey, ""));
        }

        /// <summary>
        /// Keeps this play session Flat. The system OpenXR runtime on this machine is often
        /// Meta XR Simulator, which would otherwise turn the editor into an immersive session.
        /// The previous flag is written back when the capture finishes.
        /// </summary>
        static void PrepareFlatPlayMode()
        {
            XRGeneralSettings xr = StandaloneSettings();
            if (xr == null) return;
            SessionState.SetBool(RestoreKey, xr.InitManagerOnStart);
            if (!xr.InitManagerOnStart) return;
            xr.InitManagerOnStart = false;
            EditorUtility.SetDirty(xr);
            AssetDatabase.SaveAssets();
        }

        static void RestoreStandaloneInitIfNeeded()
        {
            if (!SessionState.GetBool(RestoreKey, false)) return;
            XRGeneralSettings xr = StandaloneSettings();
            if (xr != null && !xr.InitManagerOnStart)
            {
                xr.InitManagerOnStart = true;
                EditorUtility.SetDirty(xr);
                AssetDatabase.SaveAssets();
            }

            SessionState.EraseBool(RestoreKey);
        }

        internal static void RestoreAfterCapture()
        {
            RestoreStandaloneInitIfNeeded();
        }

        static XRGeneralSettings StandaloneSettings()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget per))
            {
                return null;
            }

            return per.SettingsForBuildTarget(BuildTargetGroup.Standalone);
        }

        internal static void TrySetGameViewSize(int width, int height)
        {
            try
            {
                Assembly asm = typeof(Editor).Assembly;
                System.Type sizesType = asm.GetType("UnityEditor.GameViewSizes");
                System.Type singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                object instance = singleton.GetProperty("instance").GetValue(null);
                System.Type groupType = asm.GetType("UnityEditor.GameViewSizeGroupType");
                object group = sizesType.GetMethod("GetGroup").Invoke(instance, new object[] { System.Enum.Parse(groupType, "Standalone") });
                System.Type sizeType = asm.GetType("UnityEditor.GameViewSize");
                System.Type kindType = asm.GetType("UnityEditor.GameViewSizeType");
                object size = sizeType.GetConstructor(new[] { kindType, typeof(int), typeof(int), typeof(string) })
                    .Invoke(new object[] { System.Enum.Parse(kindType, "FixedResolution"), width, height, "UI Capture" });
                group.GetType().GetMethod("AddCustomSize").Invoke(group, new[] { size });
                int index = (int)group.GetType().GetMethod("GetTotalCount").Invoke(group, null) - 1;
                System.Type gameViewType = asm.GetType("UnityEditor.GameView");
                EditorWindow gameView = EditorWindow.GetWindow(gameViewType, false, null, true);
                gameView.minSize = new Vector2(width, height);
                MethodInfo select = gameViewType.GetMethod("SizeSelectionCallback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                select.Invoke(gameView, new object[] { index, null });
                Debug.Log($"XR Music Viz: game view set to {width}x{height} (slot {index})");
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("XR Music Viz: could not set game view size: " + ex.Message);
            }
        }

        static string GetArg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, System.StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            }

            return null;
        }

        sealed class CaptureHost : MonoBehaviour
        {
            string _dir;
            bool _quitEditor;
            float _hold;
            string _note;
            bool _started;
            bool _sized;
            bool _finished;
            float _startedAt;

            public void Configure(string dir, bool quitEditor, float hold, string note)
            {
                _dir = dir;
                _quitEditor = quitEditor;
                _hold = hold;
                _note = note;
                DontDestroyOnLoad(gameObject);
            }

            void Update()
            {
                if (_finished) return;
                if (!_sized)
                {
                    _sized = true;
                    UiScreenCapture.TrySetGameViewSize(1600, 900);
                }

                if (!_started)
                {
                    MusicVizApp app = FindFirstObjectByType<MusicVizApp>();
                    if (app == null || !app.UiCaptureReady)
                    {
                        if (Time.realtimeSinceStartup > 240f) Finish(app == null ? "scene has no app" : "app was not ready");
                        return;
                    }

                    _started = true;
                    _startedAt = Time.realtimeSinceStartup;
                    app.RunUiScreenCapture(_dir, quitWhenDone: false, _hold, _note);
                    return;
                }

                if (UiCaptureLaunch.Completed || Time.realtimeSinceStartup - _startedAt > 180f)
                {
                    Finish(UiCaptureLaunch.Completed ? "done" : "timed out");
                }
            }

            void Finish(string reason)
            {
                if (_finished) return;
                _finished = true;
                Debug.Log("XR Music Viz: UI screen capture " + reason + " → " + _dir);
                EditorApplication.delayCall += () =>
                {
                    UiScreenCapture.RestoreAfterCapture();
                    EditorApplication.isPlaying = false;
                    if (_quitEditor) EditorApplication.Exit(0);
                };
            }
        }
    }
}
