using System;
using NUnit.Framework;
using XrMusicViz.Core;

namespace XrMusicViz.Tests
{
    public sealed class SpectrumAnalyzerTests
    {
        const int SampleRate = 48000;
        const int FftSize = 2048;
        const int Bands = 48;

        [Test]
        public void SineTone_LightsUpTheBandThatContainsIt()
        {
            var analyzer = new SpectrumAnalyzer(SampleRate, FftSize, Bands);
            var window = new float[FftSize];
            const float frequency = 1500f;   // exactly bin 64 at 48 kHz / 2048
            for (int i = 0; i < window.Length; i++)
            {
                window[i] = 0.5f * (float)Math.Sin(2.0 * Math.PI * frequency * i / SampleRate);
            }

            for (int frame = 0; frame < 30; frame++)
            {
                analyzer.Process(window, 1f / 60f);
            }

            float[] bands = analyzer.Features.Bands;
            int expected = analyzer.BandIndexForFrequency(frequency);
            int loudest = 0;
            for (int b = 1; b < bands.Length; b++)
            {
                if (bands[b] > bands[loudest]) loudest = b;
            }

            Assert.That(loudest, Is.EqualTo(expected));
            Assert.That(bands[expected], Is.GreaterThan(0.9f));
        }

        [Test]
        public void Silence_KeepsEveryBandAtZero()
        {
            var analyzer = new SpectrumAnalyzer(SampleRate, FftSize, Bands);
            var window = new float[FftSize];

            for (int frame = 0; frame < 60; frame++)
            {
                analyzer.Process(window, 1f / 60f);
            }

            foreach (float level in analyzer.Features.Bands)
            {
                Assert.That(level, Is.LessThan(0.01f));
            }
            Assert.That(analyzer.Features.Loudness, Is.LessThan(0.01f));
        }

        [Test]
        public void BandIndex_IsMonotonicAcrossTheAudibleRange()
        {
            var analyzer = new SpectrumAnalyzer(SampleRate, FftSize, Bands);
            int previous = -1;
            for (float hz = 20f; hz <= 16000f; hz *= 1.05f)
            {
                int index = analyzer.BandIndexForFrequency(hz);
                Assert.That(index, Is.GreaterThanOrEqualTo(previous), $"band index fell at {hz} Hz");
                previous = index;
            }
        }

        [Test]
        public void ChangingSampleRate_DoesNotPermanentlyNarrowTheRange()
        {
            var analyzer = new SpectrumAnalyzer(SampleRate, FftSize, Bands);
            float maxAt48k = analyzer.MaxHz;

            analyzer.SetSampleRate(8000);
            analyzer.SetSampleRate(SampleRate);

            Assert.That(analyzer.MaxHz, Is.EqualTo(maxAt48k).Within(0.5f));
        }
    }
}
