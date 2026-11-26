using NUnit.Framework;
using XrMusicViz.Core;

namespace XrMusicViz.Tests
{
    public sealed class BeatDetectorTests
    {
        const float Dt = 1f / 60f;

        [Test]
        public void SteadyEnergy_NeverTriggersABeat()
        {
            var detector = new BeatDetector();
            int beats = 0;
            for (int i = 0; i < 600; i++)
            {
                if (detector.Update(1f, Dt, out _)) beats++;
            }
            Assert.That(beats, Is.EqualTo(0));
        }

        [Test]
        public void SpikesAfterWarmUp_EachFiresOneBeat()
        {
            var detector = new BeatDetector();
            int beats = 0;
            int expected = 0;
            for (int i = 0; i < 360; i++)
            {
                // A spike every 30 frames (0.5 s), starting after the 64-frame history has filled.
                bool spike = i >= 90 && i % 30 == 0;
                if (spike) expected++;

                float energy = spike ? 5f : 1f;
                if (detector.Update(energy, Dt, out float strength))
                {
                    beats++;
                    Assert.That(strength, Is.InRange(0f, 1f));
                }
            }
            Assert.That(beats, Is.EqualTo(expected));
        }

        [Test]
        public void RapidSpikes_AreRateLimitedByTheRefractoryPeriod()
        {
            var detector = new BeatDetector();
            var beatFrames = new System.Collections.Generic.List<int>();
            for (int i = 0; i < 180; i++)
            {
                // Spikes every 3 frames (0.05 s): far faster than the 0.18 s refractory period.
                float energy = i >= 90 && i % 3 == 0 ? 5f : 1f;
                if (detector.Update(energy, Dt, out _)) beatFrames.Add(i);
            }

            Assert.That(beatFrames.Count, Is.GreaterThan(0));
            for (int b = 1; b < beatFrames.Count; b++)
            {
                int gapFrames = beatFrames[b] - beatFrames[b - 1];
                Assert.That(gapFrames * Dt, Is.GreaterThanOrEqualTo(0.18f - 1e-3f));
            }
        }
    }
}
