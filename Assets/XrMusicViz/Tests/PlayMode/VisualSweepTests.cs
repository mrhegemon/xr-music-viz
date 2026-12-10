using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using XrMusicViz.Core;
using XrMusicViz.Look;
using XrMusicViz.Visuals;

namespace XrMusicViz.Tests
{
    /// <summary>
    /// Builds every catalog visual, runs it through silence, loud music with beats, a hand and a frame
    /// hitch, then tears it down. Unity fails the test on any error or exception log.
    /// </summary>
    public sealed class VisualSweepTests
    {
        const int Frames = 90;

        [UnityTest]
        public IEnumerator EveryVisual_RunsQuietAndLoud()
        {
            var solid = new Material(Shader.Find("Unlit/Color"));
            var textured = new Material(Shader.Find("Unlit/Texture"));
            var context = new VisualContext
            {
                BarMaterial = VisualUtil.SolidMaterial(solid),
                TexturedMaterial = textured,
                BandCount = 48
            };
            var features = new AudioFeatures(48);
            Palette[] palettes = Palette.Presets();
            VisualBase[] visuals = VisualCatalog.CreateAll();

            for (int v = 0; v < visuals.Length; v++)
            {
                VisualBase visual = visuals[v];
                var root = new GameObject(visual.Name);
                visual.Build(root.transform, context);
                Assert.That(visual.Framing.Radius, Is.InRange(0.1f, 10f), visual.Name + " framing radius");
                foreach (float aspect in new[] { 0.46f, 1.6f })
                    Assert.That(visual.Framing.FitRadius(60f, aspect), Is.InRange(0.2f, visual.Framing.Radius + 0.001f), visual.Name + " fit radius at aspect " + aspect);

                for (int frame = 0; frame < Frames; frame++)
                {
                    Fill(features, frame < 20 ? 0f : 1f, frame);
                    var hand = new VisualHandPoint
                    {
                        Active = frame > 45,
                        LocalPosition = new Vector3(0.3f * Mathf.Sin(frame * 0.2f), 0f, 0.1f),
                        Pinching = frame > 60,
                        Strength = 1f
                    };
                    visual.SetHandPoints(hand, default);
                    visual.Tick(features, palettes[v % palettes.Length], frame == 50 ? 0.25f : 1f / 72f);
                    if (frame % 30 == 29) yield return null;
                }

                Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
                Assert.That(renderers.Length, Is.GreaterThan(0), visual.Name + " draws nothing");
                foreach (Renderer renderer in renderers)
                {
                    Assert.That(renderer.sharedMaterial, Is.Not.Null, visual.Name + "/" + renderer.name + " has no material");
                    Vector3 size = renderer.bounds.size;
                    float sum = size.x + size.y + size.z;
                    Assert.That(float.IsNaN(sum) || float.IsInfinity(sum), Is.False, visual.Name + "/" + renderer.name + " bounds");
                }

                visual.Teardown();
                Object.Destroy(root);
                yield return null;
                Assert.That(context.BarMaterial != null, Is.True, visual.Name + " destroyed the shared material");
            }

            Object.Destroy(solid);
            Object.Destroy(textured);
        }

        static void Fill(AudioFeatures f, float level, int frame)
        {
            for (int i = 0; i < f.BandCount; i++)
            {
                f.Bands[i] = level * (0.35f + 0.65f * Mathf.Abs(Mathf.Sin(i * 0.37f + frame * 0.11f)));
                f.Peaks[i] = Mathf.Min(1f, f.Bands[i] * 1.1f);
                f.BandBeats[i] = level > 0f && frame % 12 == 0 && i % 6 == 0;
            }

            for (int i = 0; i < f.Waveform.Length; i++) f.Waveform[i] = level * Mathf.Sin(i * 0.2f + frame);

            bool beat = level > 0f && frame % 24 == 0;
            float pulse = level * Mathf.Max(0f, 1f - (frame % 24) / 12f);
            f.Loudness = level * 0.9f;
            f.Rms = level * 0.6f;
            f.Bass = level * 0.8f;
            f.Mid = level * 0.7f;
            f.Treble = level * 0.6f;
            f.Centroid = 0.5f;
            f.Flux = level * 0.5f;
            f.Energy = level * 0.7f;
            f.Silent = level <= 0f;
            f.Beat = beat;
            f.MidBeat = level > 0f && frame % 18 == 0;
            f.TrebleBeat = level > 0f && frame % 9 == 0;
            f.BeatStrength = beat ? 1f : 0f;
            f.Pulse = pulse;
            f.BassHit = pulse;
            f.MidHit = pulse * 0.7f;
            f.TrebleHit = pulse * 0.5f;
            f.Time = frame / 72f;
        }
    }
}
