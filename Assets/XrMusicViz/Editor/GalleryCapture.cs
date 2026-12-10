using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.XR.Management;
using XrMusicViz.App;
using XrMusicViz.Audio;
using XrMusicViz.Core;
using XrMusicViz.Look;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Renders every visual in Play mode with a bundled sample track at a fixed playhead, so two runs
    /// of the same code show the same music. Each visual gets stills framed on its bounds, the app's own
    /// flat-screen view, the view of a headset user looking up at it, and a cost line (renderers,
    /// triangles, particles, Tick CPU and managed allocations) in report.json. With -galleryThumbs the
    /// flat-screen view is also written as the scene browser's thumbnail.
    /// Batch (graphics on, no -nographics, no -quit; the capture exits the editor):
    /// Unity -batchmode -projectPath . -executeMethod XrMusicViz.EditorTools.GalleryCapture.CaptureFromBatch
    ///   -galleryDir &lt;dir&gt; [-galleryOnly 0,5,12] [-galleryWarmup 4] [-galleryStart 45] [-galleryTrack dopamine]
    ///   [-galleryPalette 0] [-galleryBackground solid] [-galleryWidth 960] [-galleryHeight 600] [-galleryFrames 3]
    ///   [-galleryThumbs Assets/XrMusicViz/Resources/Thumbs]
    /// </summary>
    [InitializeOnLoad]
    public static class GalleryCapture
    {
        const string ArgsKey = "XrMusicViz.GalleryArgs";
        // A file, not SessionState: it has to survive the editor being killed mid-capture.
        const string RestoreMarker = "Library/XrMusicViz.GalleryRestoreInit";

        // True while this capture is the reason the app is not reading or saving the developer's choices.
        static bool _settingsSuppressed;

        static GalleryCapture()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (!EditorApplication.isPlayingOrWillChangePlaymode) RestoreStandaloneInit();
            // Entering Play mode reloads the domain: the capture is still pending in SessionState, but the
            // static that keeps the developer's saved choices out of it has been reset.
            else if (!string.IsNullOrEmpty(SessionState.GetString(ArgsKey, ""))) SuppressSavedChoices();
        }

        [MenuItem("XR Music Viz/Capture Visual Gallery")]
        public static void CaptureFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("XR Music Viz: stop Play mode before capturing the gallery.");
                return;
            }

            // Begin opens Main.unity in place of whatever is open.
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Begin(new Settings { Dir = "Builds/Gallery", QuitEditor = false });
        }

        // A capture shows every visual on the same music from the same start, so it must not apply what the
        // developer chose last (auto-advance would switch visuals mid-capture) or overwrite it afterwards.
        static void SuppressSavedChoices()
        {
            UserSettings.Disabled = true;
            _settingsSuppressed = true;
        }

        public static void CaptureFromBatch()
        {
            var s = new Settings { QuitEditor = true, Dir = Arg("-galleryDir") ?? "Builds/Gallery" };
            s.Only = Arg("-galleryOnly") ?? "";
            s.Track = Arg("-galleryTrack") ?? "dopamine";
            s.Background = Arg("-galleryBackground") ?? "solid";
            s.Warmup = ArgFloat("-galleryWarmup", s.Warmup);
            s.Start = ArgFloat("-galleryStart", s.Start);
            s.Palette = (int)ArgFloat("-galleryPalette", s.Palette);
            s.Width = (int)ArgFloat("-galleryWidth", s.Width);
            s.Height = (int)ArgFloat("-galleryHeight", s.Height);
            s.Frames = (int)ArgFloat("-galleryFrames", s.Frames);
            s.Thumbs = Arg("-galleryThumbs") ?? "";
            Begin(s);
        }

        [Serializable]
        sealed class Settings
        {
            public string Dir = "Builds/Gallery";
            public bool QuitEditor;
            public string Only = "";
            public string Track = "dopamine";
            public string Background = "solid";
            public float Warmup = 4f;
            public float Start = 45f;
            public int Palette;
            public int Width = 960;
            public int Height = 600;
            public int Frames = 3;
            public string Thumbs = "";
        }

        static void Begin(Settings s)
        {
            s.Dir = Path.GetFullPath(s.Dir);
            Directory.CreateDirectory(s.Dir);
            if (!string.IsNullOrEmpty(s.Thumbs))
            {
                s.Thumbs = Path.GetFullPath(s.Thumbs);
                Directory.CreateDirectory(s.Thumbs);
            }
            DisableStandaloneInit();
            SuppressSavedChoices();
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetString(ArgsKey, JsonUtility.ToJson(s));
            Debug.Log("XR Music Viz: gallery capture → " + s.Dir);
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                // Stopped by hand, or finished: put back what the capture changed. A domain reload does not
                // always happen on the way out, so the static constructor cannot be relied on for this.
                RestoreStandaloneInit();
                if (_settingsSuppressed)
                {
                    UserSettings.Disabled = false;
                    _settingsSuppressed = false;
                }

                return;
            }

            if (change != PlayModeStateChange.EnteredPlayMode) return;
            string json = SessionState.GetString(ArgsKey, "");
            if (string.IsNullOrEmpty(json)) return;
            SessionState.EraseString(ArgsKey);
            var host = new GameObject("GalleryCaptureHost").AddComponent<Host>();
            host.Settings = JsonUtility.FromJson<Settings>(json);
        }

        // The system OpenXR runtime on a dev Mac is often Meta XR Simulator, which would turn the
        // editor session immersive. Keep the capture flat and put the flag back afterwards.
        static void DisableStandaloneInit()
        {
            XRGeneralSettings xr = StandaloneSettings();
            if (xr == null || !xr.InitManagerOnStart) return;
            File.WriteAllText(RestoreMarker, "1");
            xr.InitManagerOnStart = false;
            EditorUtility.SetDirty(xr);
            AssetDatabase.SaveAssets();
        }

        static void RestoreStandaloneInit()
        {
            if (!File.Exists(RestoreMarker)) return;
            XRGeneralSettings xr = StandaloneSettings();
            if (xr != null && !xr.InitManagerOnStart)
            {
                xr.InitManagerOnStart = true;
                EditorUtility.SetDirty(xr);
                AssetDatabase.SaveAssets();
            }

            File.Delete(RestoreMarker);
        }

        static XRGeneralSettings StandaloneSettings()
        {
            return EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget per)
                ? per.SettingsForBuildTarget(BuildTargetGroup.Standalone)
                : null;
        }

        static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            }

            return null;
        }

        static float ArgFloat(string name, float fallback)
        {
            return float.TryParse(Arg(name), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;
        }

        /// <summary>A sample track read at a playhead that restarts for every visual.</summary>
        sealed class TrackInput : IAudioInput
        {
            readonly AudioClip _clip;
            readonly float _start;
            readonly ClipWindowReader _reader = new ClipWindowReader();
            float _origin;

            public TrackInput(AudioClip clip, float start)
            {
                _clip = clip;
                _start = start;
            }

            public string DisplayName => "Capture (" + _clip.name + ")";
            public bool IsAvailable => true;
            public bool IsRunning => true;
            public int SampleRate => _clip.frequency;
            public void Start() => Restart();
            public void Stop() { }
            public void Restart() => _origin = Time.time;

            public bool ReadLatest(float[] destination)
            {
                float seconds = _start + (Time.time - _origin);
                return _reader.ReadWindow(_clip, (int)(seconds * _clip.frequency), destination);
            }
        }

        sealed class Host : MonoBehaviour
        {
            public Settings Settings;
            float _progressAt;

            void Awake() => Progress();

            void Progress() => _progressAt = Time.realtimeSinceStartup;

            // A coroutine that stops being resumed cannot report itself, so watch from Update.
            void Update()
            {
                if (_progressAt <= 0f || Time.realtimeSinceStartup - _progressAt < 120f) return;
                _progressAt = 0f;
                Debug.LogError("XR Music Viz: gallery capture stalled for 120 s");
                bool quit = Settings.QuitEditor;
                EditorApplication.delayCall += () =>
                {
                    RestoreStandaloneInit();
                    EditorApplication.isPlaying = false;
                    if (quit) EditorApplication.Exit(2);
                };
            }

            IEnumerator Start()
            {
                int exit = 1;
                IEnumerator run = Run();
                while (true)
                {
                    object current;
                    try
                    {
                        if (!run.MoveNext()) { exit = 0; break; }
                        current = run.Current;
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e);
                        break;
                    }

                    yield return current;
                }

                Debug.Log("XR Music Viz: gallery capture finished with " + exit);
                bool quit = Settings.QuitEditor;
                EditorApplication.delayCall += () =>
                {
                    RestoreStandaloneInit();
                    EditorApplication.isPlaying = false;
                    if (quit) EditorApplication.Exit(exit);
                };
            }

            IEnumerator Run()
            {
                MusicVizApp app = null;
                float deadline = Time.realtimeSinceStartup + 180f;
                while (app == null || !app.UiCaptureReady)
                {
                    if (Time.realtimeSinceStartup > deadline) throw new TimeoutException("app was not ready");
                    app = FindFirstObjectByType<MusicVizApp>();
                    yield return null;
                }

                Progress();
                Debug.Log("XR Music Viz: gallery app ready");
                Application.targetFrameRate = 60;
                QualitySettings.vSyncCount = 0;

                AudioClip clip = LoadTrack(Settings.Track);
                clip.LoadAudioData();
                deadline = Time.realtimeSinceStartup + 60f;
                while (clip.loadState == AudioDataLoadState.Loading)
                {
                    if (Time.realtimeSinceStartup > deadline) throw new TimeoutException("sample track did not load");
                    yield return null;
                }

                if (clip.loadState != AudioDataLoadState.Loaded) throw new InvalidOperationException("sample track failed to load");
                Progress();
                Debug.Log("XR Music Viz: gallery track loaded " + clip.name);
                var input = new TrackInput(clip, Settings.Start);
                app.UseCaptureSource(input);
                app.SetCaptureLook(Settings.Palette, ParseBackground(Settings.Background));

                GameObject hud = GameObject.Find("WorldSpaceHud");
                if (hud != null) hud.SetActive(false);

                var camera = new GameObject("Gallery Camera").AddComponent<Camera>();
                camera.enabled = false;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 200f;
                camera.stereoTargetEye = StereoTargetEyeMask.None;
                var target = new RenderTexture(Settings.Width, Settings.Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                camera.targetTexture = target;

                // The app's own camera renders to a texture of the same shape, so it frames for that shape.
                Camera main = Camera.main;
                var appTarget = new RenderTexture(Settings.Width, Settings.Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                if (main != null) main.targetTexture = appTarget;

                var report = new StringBuilder("[\n");
                List<int> indices = Indices(Settings.Only, app.VisualCount);
                for (int n = 0; n < indices.Count; n++)
                {
                    int i = indices[n];
                    app.SelectVisualByIndex(i);
                    input.Restart();
                    float until = Time.time + Settings.Warmup;
                    while (Time.time < until) yield return null;

                    string name = app.VisualNameAt(i);
                    string stem = i.ToString("00") + "-" + Slug(name);
                    Bounds bounds = VisualBounds(app.CurrentVisualRoot);

                    for (int f = 0; f < Mathf.Max(1, Settings.Frames); f++)
                    {
                        if (f > 0)
                        {
                            float next = Time.time + 0.37f;
                            while (Time.time < next) yield return null;
                        }

                        // Not WaitForEndOfFrame: it never resumes in batch mode. Shoot() renders by hand.
                        yield return null;
                        Frame(camera, bounds);
                        Shoot(camera, target, Path.Combine(Settings.Dir, stem + "-" + (char)('a' + f) + ".png"));
                    }

                    if (main != null)
                    {
                        Shoot(main, appTarget, Path.Combine(Settings.Dir, stem + "-app.png"));
                        if (!string.IsNullOrEmpty(Settings.Thumbs))
                            WriteThumbnail(appTarget, Path.Combine(Settings.Thumbs, HudCopy.ThumbnailKey(name) + ".jpg"));
                    }

                    Headset(app, camera);
                    Shoot(camera, target, Path.Combine(Settings.Dir, stem + "-view.png"));
                    app.EndHeadsetCapture();

                    int allocations = app.MeasureVisualTick(120, out double ms);
                    Cost cost = Measure(app.CurrentVisualRoot, camera);
                    report.Append(n == 0 ? "" : ",\n");
                    report.AppendFormat(CultureInfo.InvariantCulture,
                        "  {{\"index\": {0}, \"name\": \"{1}\", \"stem\": \"{2}\", \"renderers\": {3}, \"triangles\": {4}, \"particles\": {5}, \"materials\": {6}, \"shaders\": \"{7}\", \"tickMs\": {8:0.000}, \"allocationsPer120Ticks\": {9}, \"boundsSize\": [{10:0.00}, {11:0.00}, {12:0.00}]}}",
                        i, name, stem, cost.Renderers, cost.Triangles, cost.Particles, cost.Materials, cost.Shaders, ms, allocations,
                        bounds.size.x, bounds.size.y, bounds.size.z);
                    Progress();
                    Debug.Log($"XR Music Viz gallery {n + 1}/{indices.Count}: {name}");
                }

                report.Append("\n]\n");
                File.WriteAllText(Path.Combine(Settings.Dir, "report.json"), report.ToString());
                camera.targetTexture = null;
                target.Release();
                if (main != null) main.targetTexture = null;
                appTarget.Release();
            }

            static AudioClip LoadTrack(string contains)
            {
                foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/XrMusicViz/Audio" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetFileName(path).IndexOf(contains, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    }
                }

                throw new InvalidOperationException("no sample track matches " + contains);
            }

            static BackgroundController.BackgroundMode ParseBackground(string name)
            {
                return Enum.TryParse(name, true, out BackgroundController.BackgroundMode mode)
                    ? mode
                    : BackgroundController.BackgroundMode.Solid;
            }

            static List<int> Indices(string only, int count)
            {
                var list = new List<int>();
                foreach (string part in only.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (int.TryParse(part.Trim(), out int i) && i >= 0 && i < count) list.Add(i);
                }

                if (list.Count == 0)
                {
                    for (int i = 0; i < count; i++) list.Add(i);
                }

                return list;
            }

            static Bounds VisualBounds(Transform root)
            {
                var bounds = new Bounds(root != null ? root.position : Vector3.zero, Vector3.zero);
                if (root == null) return bounds;
                bool any = false;
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled) continue;
                    Bounds b = r.bounds;
                    if (b.size.magnitude > 30f) continue;
                    if (!any) { bounds = b; any = true; }
                    else bounds.Encapsulate(b);
                }

                return bounds;
            }

            /// <summary>Frames the visual from below and in front, where a standing viewer would be.</summary>
            static void Frame(Camera camera, Bounds bounds)
            {
                camera.fieldOfView = 50f;
                float radius = Mathf.Clamp(bounds.extents.magnitude, 0.35f, 5f);
                float distance = radius / Mathf.Sin(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.82f;
                Vector3 direction = Quaternion.Euler(-24f, 0f, 0f) * Vector3.forward;
                camera.transform.position = bounds.center - direction * distance;
                camera.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
                Prepare(camera);
            }

            /// <summary>What a standing headset user sees looking up at the overhead stage.</summary>
            static void Headset(MusicVizApp app, Camera camera)
            {
                var eye = new Vector3(0f, 1.6f, 0f);
                Vector3 stage = app.PoseForHeadsetCapture(eye);
                camera.fieldOfView = 90f;
                camera.transform.position = eye;
                Vector3 to = stage - eye;
                camera.transform.rotation = Quaternion.Euler(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, 0f, 0f);
                Prepare(camera);
            }

            static void WriteThumbnail(RenderTexture source, string path)
            {
                // Two halvings-or-less keep thin glowing lines from breaking up.
                RenderTexture half = RenderTexture.GetTemporary(640, 400, 0, RenderTextureFormat.ARGB32);
                RenderTexture small = RenderTexture.GetTemporary(320, 200, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(source, half);
                Graphics.Blit(half, small);
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = small;
                var image = new Texture2D(small.width, small.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, small.width, small.height), 0, 0);
                image.Apply();
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(half);
                RenderTexture.ReleaseTemporary(small);
                File.WriteAllBytes(path, image.EncodeToJPG(84));
                Destroy(image);
            }

            static void Prepare(Camera camera)
            {
                Camera main = Camera.main;
                camera.clearFlags = CameraClearFlags.SolidColor;
                Color background = main != null ? main.backgroundColor : Color.black;
                background.a = 1f;
                camera.backgroundColor = background;
            }

            static void Shoot(Camera camera, RenderTexture target, string path)
            {
                camera.Render();
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                RenderTexture.active = previous;
                File.WriteAllBytes(path, image.EncodeToPNG());
                Destroy(image);
            }

            struct Cost
            {
                public int Renderers;
                public int Triangles;
                public int Particles;
                public int Materials;
                public string Shaders;
            }

            static Cost Measure(Transform root, Camera camera)
            {
                var cost = new Cost { Shaders = "" };
                if (root == null) return cost;
                var materials = new HashSet<Material>();
                var shaders = new SortedSet<string>();
                var baked = new Mesh();
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled) continue;
                    cost.Renderers++;
                    foreach (Material m in r.sharedMaterials)
                    {
                        if (m == null) continue;
                        materials.Add(m);
                        if (m.shader != null) shaders.Add(m.shader.name);
                    }

                    switch (r)
                    {
                        case LineRenderer line:
                            baked.Clear();
                            line.BakeMesh(baked, camera, false);
                            cost.Triangles += (int)(baked.vertexCount > 0 ? baked.GetIndexCount(0) / 3 : 0);
                            break;
                        case TrailRenderer trail:
                            baked.Clear();
                            trail.BakeMesh(baked, camera, false);
                            cost.Triangles += (int)(baked.vertexCount > 0 ? baked.GetIndexCount(0) / 3 : 0);
                            break;
                        case ParticleSystemRenderer particles:
                            var system = particles.GetComponent<ParticleSystem>();
                            if (system != null)
                            {
                                cost.Particles += system.particleCount;
                                cost.Triangles += system.particleCount * 2;
                            }

                            break;
                        default:
                            var filter = r.GetComponent<MeshFilter>();
                            if (filter != null && filter.sharedMesh != null)
                            {
                                Mesh mesh = filter.sharedMesh;
                                for (int s = 0; s < mesh.subMeshCount; s++) cost.Triangles += (int)(mesh.GetIndexCount(s) / 3);
                            }

                            break;
                    }
                }

                DestroyImmediate(baked);
                cost.Materials = materials.Count;
                cost.Shaders = string.Join("; ", shaders);
                return cost;
            }

            static string Slug(string name)
            {
                var sb = new StringBuilder();
                foreach (char c in name.ToLowerInvariant())
                {
                    if (char.IsLetterOrDigit(c)) sb.Append(c);
                    else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
                }

                return sb.ToString().Trim('-');
            }
        }
    }
}
