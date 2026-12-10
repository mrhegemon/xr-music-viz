using System.IO;
using NUnit.Framework;
using UnityEngine;
using XrMusicViz.Audio;
using XrMusicViz.Core;

namespace XrMusicViz.Tests
{
    public sealed class AudioInputTests
    {
        [Test]
        public void ClipWindow_WrapsAroundTheEndOfAMonoLoop()
        {
            const int length = 1000;
            AudioClip clip = AudioClip.Create("mono-ramp", length, 1, 48000, false);
            var data = new float[length];
            for (int i = 0; i < length; i++) data[i] = i / 1000f;
            clip.SetData(data, 0);

            var reader = new ClipWindowReader();
            var window = new float[100];
            Assert.That(reader.ReadWindow(clip, 50, window), Is.True);

            // Frames 950..999, then 0..49.
            Assert.That(window[0], Is.EqualTo(0.950f).Within(1e-6f));
            Assert.That(window[49], Is.EqualTo(0.999f).Within(1e-6f));
            Assert.That(window[50], Is.EqualTo(0.000f).Within(1e-6f));
            Assert.That(window[99], Is.EqualTo(0.049f).Within(1e-6f));
        }

        [Test]
        public void ClipWindow_DownmixesStereoAndIndexesByFrame()
        {
            const int frames = 1000;
            AudioClip clip = AudioClip.Create("stereo-ramp", frames, 2, 48000, false);
            var data = new float[frames * 2];
            for (int f = 0; f < frames; f++)
            {
                data[2 * f] = f / 1000f;   // left ramps 0..1
                data[2 * f + 1] = 1f;      // right is constant 1
            }
            clip.SetData(data, 0);

            var reader = new ClipWindowReader();
            var window = new float[100];
            Assert.That(reader.ReadWindow(clip, 50, window), Is.True);

            // Mono = (left + right) / 2. Window starts at frame 950 and wraps to frame 0 at index 50.
            Assert.That(window[0], Is.EqualTo((0.950f + 1f) / 2f).Within(1e-5f));
            Assert.That(window[50], Is.EqualTo((0.000f + 1f) / 2f).Within(1e-5f));
            Assert.That(window[99], Is.EqualTo((0.049f + 1f) / 2f).Within(1e-5f));
        }

        [Test]
        public void SampleTracks_AreReferencedByTheSceneInOrder()
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            string scene = File.ReadAllText(Path.Combine(root, "Assets", "Scenes", "Main.unity"));
            Assert.DoesNotThrow(() => DemoTracks.ValidateBundle(root, scene));
            Assert.That(DemoTracks.All.Length, Is.EqualTo(7));
        }

        [Test]
        public void StoreSubmission_MatchesTheCommittedTree()
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            Assert.DoesNotThrow(() => StoreSubmissionChecks.Run(root));
        }

        [Test]
        public void SyntheticInput_IsDeterministicAndWithinRange()
        {
            var input = new SyntheticInput(48000, () => 0.0);
            var first = new float[2048];
            var second = new float[2048];

            input.Render(first, 3.0);
            input.Render(second, 3.0);

            CollectionAssert.AreEqual(first, second);

            double energy = 0.0;
            foreach (float sample in first)
            {
                Assert.That(sample, Is.InRange(-1f, 1f));
                energy += sample * sample;
            }
            Assert.That(System.Math.Sqrt(energy / first.Length), Is.GreaterThan(0.01));
        }
    }
}
