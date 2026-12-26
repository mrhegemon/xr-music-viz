#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using XrMusicViz.Audio;
using XrMusicViz.App.Hands;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.App
{
    public sealed partial class MusicVizApp
    {
        bool _uiCaptureRunning;
        string _uiCaptureDirectory;
        bool _uiCaptureHideScreen;

        public bool UiCaptureReady => _ready;

        // --- Hooks for the editor gallery capture (XrMusicViz.EditorTools.GalleryCapture). ---

        public int VisualCount => _visuals?.Length ?? 0;

        public string VisualNameAt(int index) =>
            _visuals != null && index >= 0 && index < _visuals.Length ? _visuals[index].Name : string.Empty;

        public Transform CurrentVisualRoot => _visualHolder != null ? _visualHolder.transform : null;

        /// <summary>Feeds the analyzer from an input that is not in the source list.</summary>
        public void UseCaptureSource(IAudioInput input) => SelectSource(input);

        public void SetCaptureLook(int paletteIndex, BackgroundController.BackgroundMode mode)
        {
            _paletteIndex = Mathf.Clamp(paletteIndex, 0, _palettes.Length - 1);
            ApplyLook();
            UiSetBackground(mode);
        }

        /// <summary>
        /// Runs the active visual's Tick <paramref name="ticks"/> times and returns how many managed
        /// allocations happened (the plan's budget is zero in steady state).
        /// </summary>
        public int MeasureVisualTick(int ticks, out double msPerTick)
        {
            msPerTick = 0;
            if (_visual == null || ticks <= 0) return 0;
            AudioFeatures features = _analyzer.Features;
            Palette palette = _palettes[_paletteIndex];
            UnityEngine.Profiling.Recorder allocations = UnityEngine.Profiling.Recorder.Get("GC.Alloc");
            allocations.enabled = false;
            allocations.FilterToCurrentThread();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            allocations.enabled = true;
            for (int i = 0; i < ticks; i++) _visual.Tick(features, palette, 1f / 72f);
            allocations.enabled = false;
            watch.Stop();
            allocations.CollectFromAllThreads();
            msPerTick = watch.Elapsed.TotalMilliseconds / ticks;
            return allocations.sampleBlockCount;
        }

        /// <summary>Editor menu entry. Players use <see cref="UiCaptureLaunch"/> from Boot instead.</summary>
        public void RunUiScreenCapture(string directory, bool quitWhenDone, float holdSeconds, string note)
        {
            if (_uiCaptureRunning || !_ready) return;
            StartCoroutine(CaptureUiScreens(directory, quitWhenDone, holdSeconds, note));
        }

        /// <summary>1600x900, or the size given as "-uiCaptureSize 390x844" (a phone, say).</summary>
        static void CaptureSize(out int width, out int height)
        {
            width = 1600;
            height = 900;
            string arg = GetArg("-uiCaptureSize");
            if (string.IsNullOrEmpty(arg)) return;
            string[] parts = arg.ToLowerInvariant().Split('x');
            if (parts.Length == 2 && int.TryParse(parts[0], out int w) && int.TryParse(parts[1], out int h) && w >= 240 && h >= 240)
            {
                width = w;
                height = h;
            }
        }

        IEnumerator CaptureUiScreens(string directory, bool quitWhenDone, float holdSeconds, string note)
        {
            _uiCaptureRunning = true;
            UiCaptureLaunch.Completed = false;
            if (string.IsNullOrEmpty(directory)) directory = UiCaptureLaunch.PersistentDirectory();
            _uiCaptureDirectory = directory;
            Directory.CreateDirectory(directory);

            if (UseWindowedResolution())
            {
                CaptureSize(out int width, out int height);
                Screen.SetResolution(width, height, FullScreenMode.Windowed);
                yield return null;
            }

            // Opening placement runs for 1.5 s. Wait it out so the HUD sits in its rest pose.
            yield return new WaitForSecondsRealtime(2.1f);

            bool immersive = _xrMode == XrMode.Immersive;
            var lines = new List<string>
            {
                "note: " + (note ?? ""),
                "mode: " + _xrMode,
                "platform: " + Application.platform,
                "resolution: " + Screen.width + "x" + Screen.height,
                "primary: " + (immersive ? "world-hud" : "onscreen-panel"),
                "capture: unity-game-view"
            };

            // Panel shots hide the world HUD, and the world-HUD shot hides the screen panel,
            // so each file is one surface. In play both are visible at once.
            _worldHud.SetVisible(false);
            _uiCaptureHideScreen = false;
            yield return null;
            yield return Shoot("onscreen-panel", FullScreen(), lines, holdSeconds);

            if (_ui != null)
            {
                _ui.OpenBrowser();
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shoot("scene-browser", FullScreen(), lines, holdSeconds);
                _ui.CloseSheets();
                _ui.OpenLook();
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shoot("look-sheet", FullScreen(), lines, holdSeconds);
                _ui.CloseSheets();
                _ui.OpenSources();
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shoot("source-sheet", FullScreen(), lines, holdSeconds);
                _ui.CloseSheets();
                _ui.OpenHelp();
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shoot("help-sheet", FullScreen(), lines, holdSeconds);
                _ui.CloseSheets();
            }

            _uiCaptureHideScreen = true;
            _worldHud.SetVisible(true);
            MarkDirty();
            yield return new WaitForSecondsRealtime(0.6f);
            // A flat orbit camera points above the anchored lectern. Frame the panel
            // face-on for this diagnostic shot only. Never move it on a headset.
            Camera view = Camera.main;
            if (_surface == DevicePresentation.Surface.Flat && view != null)
            {
                float distance = Mathf.Max(WorldSpaceHud.PanelH, 0.4f / view.aspect) /
                    (1.65f * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad));
                _worldHud.Root.SetPositionAndRotation(view.transform.position + view.transform.forward * distance,
                    view.transform.rotation);
                lines.Add("world-hud: flat preview, camera aligned");
            }
            yield return Shoot("world-hud", WorldRectOrFull(), lines, holdSeconds);
            _worldHud.RequestPlace();
            // Flat/phone: remaining shots are the on-screen panel. Immersive: they are the world HUD.
            _uiCaptureHideScreen = immersive;
            _worldHud.SetVisible(immersive);
            yield return null;

            string sourceBefore = _source?.DisplayName ?? "none";
            CycleSource();
            yield return null;
            lines.Add("source-from: " + sourceBefore);
            lines.Add("source-to: " + (_source?.DisplayName ?? "none"));
            yield return Shoot("source", StateRect(immersive), lines, holdSeconds);

            string visualBefore = _visual?.Name ?? "none";
            string paletteBefore = PaletteName();
            SelectVisualByIndex(_visualIndex + 1);
            CyclePalette();
            yield return null;
            lines.Add("visual-from: " + visualBefore);
            lines.Add("visual-to: " + (_visual?.Name ?? "none"));
            lines.Add("palette-from: " + paletteBefore);
            lines.Add("palette-to: " + PaletteName());
            yield return Shoot("visual-palette", StateRect(immersive), lines, holdSeconds);

            yield return ShootFeel(0, "feel-calm", immersive, lines, holdSeconds);
            yield return ShootFeel(1, "feel-normal", immersive, lines, holdSeconds);
            yield return ShootFeel(2, "feel-live", immersive, lines, holdSeconds);

            SelectSyntheticDemo();
            yield return new WaitForSecondsRealtime(0.3f);
            lines.Add("meter-source: " + (_source?.DisplayName ?? "none"));
            yield return ShootMusicMeter(immersive, lines, holdSeconds);

            BackgroundController.BackgroundMode backgroundBefore = _background.Mode;
            BackgroundController.BackgroundMode backgroundNext = backgroundBefore == BackgroundController.BackgroundMode.Gradient
                ? BackgroundController.BackgroundMode.Synthwave
                : BackgroundController.BackgroundMode.Gradient;
            UiSetBackground(backgroundNext);
            yield return null;
            lines.Add("background-from: " + backgroundBefore);
            lines.Add("background-to: " + _background.Mode);
            yield return Shoot("background", StateRect(immersive), lines, holdSeconds);

            _chandelier.SetPinned(false);
            _placementTimer = 0f;
            PlaceStage();
            MarkDirty();
            yield return null;
            lines.Add("recenter: PlaceStage");
            yield return Shoot("recenter", StateRect(immersive), lines, holdSeconds);

            bool selectedLoopback = SelectLoopback();
            lines.Add("loopback-selected: " + selectedLoopback);
            yield return new WaitForSecondsRealtime(0.45f);
            lines.Add("loopback-line: " + LoopbackHudLine);
            yield return Shoot("loopback-status", StateRect(immersive), lines, holdSeconds);
            _worldHud.SetVisible(immersive);
            _uiCaptureHideScreen = false;

            var manifest = new StringBuilder();
            for (int i = 0; i < lines.Count; i++) manifest.AppendLine(lines[i]);
            File.WriteAllText(Path.Combine(directory, "manifest.txt"), manifest.ToString());
            TryExportCopies(directory);
            Debug.Log("UI-CAPTURE-DONE " + directory);
            UiCaptureLaunch.Completed = true;

            if (quitWhenDone)
            {
                yield return new WaitForSecondsRealtime(0.4f);
                Application.Quit();
            }
        }

        IEnumerator ShootFeel(int index, string name, bool immersive, List<string> lines, float holdSeconds)
        {
            UiSetFeel(index);
            yield return null;
            lines.Add(name + ": " + MusicReadout.FeelNames[MusicReadout.WrapFeel(_feelIndex)]);
            yield return Shoot(name, StateRect(immersive), lines, holdSeconds);
        }

        IEnumerator ShootMusicMeter(bool immersive, List<string> lines, float holdSeconds)
        {
            UiSetFeel(1);
            float deadline = Time.realtimeSinceStartup + 8f;
            bool caughtBeat = false;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return new WaitForEndOfFrame();
                if (_analyzer != null && _analyzer.Features != null && _analyzer.Features.Beat)
                {
                    caughtBeat = true;
                    break;
                }
            }

            lines.Add("music-line: " + CurrentMusicLine());
            lines.Add("music-beat-frame: " + caughtBeat);
            lines.Add("music-bpm: " + _tempo.Bpm);
            yield return ShootImmediate("music-meter", StateRect(immersive), lines, holdSeconds);
        }

        IEnumerator Shoot(string name, Rect guiRect, List<string> lines, float holdSeconds)
        {
            _ui?.NoteActivity();
            MarkDirty();
            RefreshWorldHudStatus();
            yield return null;
            yield return new WaitForEndOfFrame();
            Announce(name);
            if (holdSeconds > 0f) yield return new WaitForSecondsRealtime(holdSeconds);
            yield return new WaitForEndOfFrame();
            lines.Add(Describe(name, SaveCrop(name, guiRect)));
        }

        IEnumerator ShootImmediate(string name, Rect guiRect, List<string> lines, float holdSeconds)
        {
            MarkDirty();
            RefreshWorldHudStatus();
            Announce(name);
            lines.Add(Describe(name, SaveCrop(name, guiRect)));
            if (holdSeconds > 0f) yield return new WaitForSecondsRealtime(holdSeconds);
        }

        void Announce(string name)
        {
            Debug.Log("UI-CAPTURE-STATE " + name);
            try
            {
                File.WriteAllText(Path.Combine(_uiCaptureDirectory, "current.txt"), name);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("XR Music Viz: ui capture state file: " + ex.Message);
            }
        }

        string Describe(string name, string path)
        {
            return "file: " + name + ".png"
                + " music=\"" + CurrentMusicLine() + "\""
                + " source=\"" + (_source?.DisplayName ?? "none") + "\""
                + " visual=\"" + (_visual?.Name ?? "none") + "\""
                + " palette=\"" + PaletteName() + "\""
                + " background=\"" + _background.Mode + "\""
                + " feel=\"" + MusicReadout.FeelNames[MusicReadout.WrapFeel(_feelIndex)] + "\""
                + " saved=" + path;
        }

        Rect StateRect(bool immersive) => immersive ? WorldRectOr(FullScreen()) : FullScreen();

        static Rect FullScreen() => new Rect(0f, 0f, Screen.width, Screen.height);

        Rect WorldRectOrFull() => WorldRectOr(FullScreen());

        Rect WorldRectOr(Rect fallback)
        {
            Camera cam = Camera.main;
            if (_worldHud.TryScreenRect(cam, 16f, out Rect world) && world.width >= 40f && world.height >= 40f)
            {
                return ClampToScreen(world);
            }

            return ClampToScreen(fallback);
        }

        static Rect ClampToScreen(Rect rect)
        {
            float x = Mathf.Clamp(rect.x, 0f, Mathf.Max(0f, Screen.width - 1f));
            float y = Mathf.Clamp(rect.y, 0f, Mathf.Max(0f, Screen.height - 1f));
            float w = Mathf.Clamp(rect.width, 1f, Screen.width - x);
            float h = Mathf.Clamp(rect.height, 1f, Screen.height - y);
            return new Rect(x, y, w, h);
        }

        string SaveCrop(string name, Rect guiRect)
        {
            Texture2D full = ScreenCapture.CaptureScreenshotAsTexture();
            Texture2D shot = CropGui(full, guiRect);
            string path = Path.Combine(_uiCaptureDirectory, name + ".png");
            File.WriteAllBytes(path, shot.EncodeToPNG());
            Destroy(shot);
            Destroy(full);
            return path;
        }

        static Texture2D CropGui(Texture2D full, Rect gui)
        {
            if (full == null) return new Texture2D(1, 1, TextureFormat.RGBA32, false);
            int x = Mathf.Clamp(Mathf.FloorToInt(gui.x), 0, Mathf.Max(0, full.width - 1));
            int guiY = Mathf.Clamp(Mathf.FloorToInt(gui.y), 0, Mathf.Max(0, full.height - 1));
            int w = Mathf.Clamp(Mathf.CeilToInt(gui.width), 1, full.width - x);
            int h = Mathf.Clamp(Mathf.CeilToInt(gui.height), 1, full.height - guiY);
            int texY = full.height - guiY - h;
            if (texY < 0)
            {
                h += texY;
                texY = 0;
            }

            if (w < 1) w = 1;
            if (h < 1) h = 1;
            Color[] pixels = full.GetPixels(x, texY, w, h);
            var cropped = new Texture2D(w, h, TextureFormat.RGBA32, false);
            cropped.SetPixels(pixels);
            cropped.Apply();
            return cropped;
        }

        void SelectSyntheticDemo()
        {
            for (int i = 0; i < _sources.Count; i++)
            {
                if (_sources[i] is SyntheticInput)
                {
                    SelectSource(_sources[i]);
                    return;
                }
            }
        }

        static bool UseWindowedResolution()
        {
            if (Application.isEditor) return true;
            return Application.platform == RuntimePlatform.OSXPlayer
                || Application.platform == RuntimePlatform.WindowsPlayer
                || Application.platform == RuntimePlatform.LinuxPlayer;
        }

        static void TryExportCopies(string directory)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            string export = "/sdcard/Download/xrmusicviz-ui";
            try
            {
                Directory.CreateDirectory(export);
                string[] files = Directory.GetFiles(directory);
                for (int i = 0; i < files.Length; i++)
                {
                    File.Copy(files[i], Path.Combine(export, Path.GetFileName(files[i])), true);
                }

                Debug.Log("UI-CAPTURE-EXPORT " + export);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("UI-CAPTURE-EXPORT failed: " + ex.Message);
            }
#else
            Debug.Log("UI-CAPTURE-DIR " + directory);
#endif
        }
    }
}
#endif
