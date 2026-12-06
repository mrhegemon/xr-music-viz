using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;
using XrMusicViz.Visuals;

namespace XrMusicViz.EditorTools
{
    /// <summary>
    /// Renders still frames of one visual with synthetic music, for side-by-side comparison with
    /// the Tónandi references without entering Play mode or putting on a headset.
    /// Batch: -executeMethod XrMusicViz.EditorTools.GroveStill.RenderFromBatch -groveStillDir &lt;dir&gt;
    /// </summary>
    public static class GroveStill
    {
        [MenuItem("XR Music Viz/Render Grove Stills")]
        public static void RenderFromMenu() => Render("Builds/GroveStills");

        public static void RenderFromBatch()
        {
            string dir = "Builds/GroveStills";
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-groveStillDir") dir = args[i + 1];
            int code = 0;
            try { Render(dir); }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        static void Render(string dir)
        {
            Directory.CreateDirectory(dir);
            var bar = AssetDatabase.LoadAssetAtPath<Material>("Assets/XrMusicViz/Materials/Bar.mat");
            var tex = AssetDatabase.LoadAssetAtPath<Material>("Assets/XrMusicViz/Materials/TexturedUnlit.mat");
            var root = new GameObject("Grove Still Root").transform;
            root.position = new Vector3(0f, 2.4f, 0f);
            var visual = new TonandiGroveVisual();
            visual.Build(root, new VisualContext { BarMaterial = bar, TexturedMaterial = tex, BandCount = 48 });
            Palette[] palettes = Palette.Presets();

            var camGo = new GameObject("Grove Still Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.015f, 0.02f, 0.03f);
            cam.fieldOfView = 70f;
            cam.nearClipPlane = 0.05f;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;

            var features = new AudioFeatures(48, 128);
            (string name, Vector3 eye, Vector3 look, int palette)[] shots =
            {
                ("grove-wide", new Vector3(0f, 1.5f, -4.2f), new Vector3(0f, 1.3f, 0f), 0),
                ("grove-low", new Vector3(1.2f, 0.9f, -2.4f), new Vector3(-0.4f, 1.6f, 0.5f), 1),
                ("grove-up", new Vector3(-0.6f, 1.2f, -1.2f), new Vector3(0.3f, 2.2f, 0.6f), 2),
            };

            float time = 0f;
            foreach (var shot in shots)
            {
                Palette pal = palettes[shot.palette % palettes.Length];
                for (int f = 0; f < 240; f++)
                {
                    time += 1f / 60f;
                    Fill(features, time);
                    visual.Tick(features, pal, 1f / 60f);
                }

                camGo.transform.position = shot.eye;
                camGo.transform.LookAt(shot.look);
                cam.Render();
                RenderTexture.active = rt;
                var img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                img.Apply();
                File.WriteAllBytes(Path.Combine(dir, shot.name + ".png"), img.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(img);
                Debug.Log("GroveStill wrote " + shot.name);
            }

            RenderTexture.active = null;
            visual.Teardown();
            UnityEngine.Object.DestroyImmediate(root.gameObject);
            UnityEngine.Object.DestroyImmediate(camGo);
            rt.Release();
        }

        /// <summary>A slow swelling phrase with a kick every half second.</summary>
        static void Fill(AudioFeatures f, float t)
        {
            float swell = 0.5f + 0.5f * Mathf.Sin(t * 0.4f);
            float kick = Mathf.Exp(-((t % 0.5f) * 9f));
            f.Bass = Mathf.Clamp01(0.3f + 0.5f * kick * swell);
            f.Mid = Mathf.Clamp01(0.35f + 0.3f * swell);
            f.Treble = Mathf.Clamp01(0.25f + 0.35f * Mathf.PerlinNoise(t * 2f, 0.3f));
            for (int i = 0; i < f.BandCount; i++)
            {
                float u = i / (float)(f.BandCount - 1);
                float level = u < 0.34f ? f.Bass : u < 0.67f ? f.Mid : f.Treble;
                f.Bands[i] = level * (0.7f + 0.3f * Mathf.PerlinNoise(u * 6f, t));
                f.Peaks[i] = f.Bands[i];
            }

            for (int i = 0; i < f.Waveform.Length; i++) f.Waveform[i] = Mathf.Sin(i * 0.21f + t * 9f) * (0.2f + f.Bass);
            f.Loudness = (f.Bass + f.Mid + f.Treble) / 3f;
            f.Rms = f.Loudness;
            f.Centroid = f.Treble;
            f.Beat = (t % 0.5f) < 1f / 60f;
            f.Flux = f.Beat ? 0.8f : 0.08f;
        }
    }
}
