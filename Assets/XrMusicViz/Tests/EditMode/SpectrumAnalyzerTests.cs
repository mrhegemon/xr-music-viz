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

        [Test]
        public void Process_FillsWaveformBufferFromMonoWindow()
        {
            var analyzer = new SpectrumAnalyzer(SampleRate, FftSize, Bands);
            var window = new float[FftSize];
            for (int i = 0; i < window.Length; i++)
            {
                window[i] = (i / (float)window.Length) * 2f - 1f;
            }

            analyzer.Process(window, 1f / 60f);

            Assert.That(analyzer.Features.Waveform.Length, Is.EqualTo(SpectrumAnalyzer.DefaultWaveformSamples));
            Assert.That(analyzer.Features.Waveform[0], Is.EqualTo(window[0]).Within(1e-5f));
            Assert.That(analyzer.Features.Waveform[analyzer.Features.Waveform.Length - 1], Is.Not.EqualTo(0f));
        }

        [Test]
        public void HighSine_PushesCentroidTowardTreble()
        {
            var analyzer = new SpectrumAnalyzer(SampleRate, FftSize, Bands);
            var low = ToneWindow(220f);
            var high = ToneWindow(6000f);

            float lowCentroid = 0f;
            float highCentroid = 0f;
            for (int frame = 0; frame < 40; frame++)
            {
                analyzer.Process(low, 1f / 60f);
                lowCentroid = analyzer.Features.Centroid;
            }

            analyzer = new SpectrumAnalyzer(SampleRate, FftSize, Bands);
            for (int frame = 0; frame < 40; frame++)
            {
                analyzer.Process(high, 1f / 60f);
                highCentroid = analyzer.Features.Centroid;
            }

            Assert.That(highCentroid, Is.GreaterThan(lowCentroid + 0.15f));
        }

        [Test]
        public void BassPulseTrain_CanFireBassBeatWithoutAlwaysFiringTrebleBeat()
        {
            var analyzer = new SpectrumAnalyzer(SampleRate, FftSize, Bands);
            var silence = new float[FftSize];
            var kick = ToneWindow(80f);
            int bassBeats = 0;
            int trebleBeats = 0;

            for (int frame = 0; frame < 240; frame++)
            {
                float[] window = frame % 30 == 0 ? kick : silence;
                analyzer.Process(window, 1f / 60f);
                if (analyzer.Features.Beat) bassBeats++;
                if (analyzer.Features.TrebleBeat) trebleBeats++;
            }

            Assert.That(bassBeats, Is.GreaterThan(0));
            Assert.That(trebleBeats, Is.LessThan(bassBeats));
        }

        static float[] ToneWindow(float frequency)
        {
            var window = new float[FftSize];
            for (int i = 0; i < window.Length; i++)
            {
                window[i] = 0.6f * (float)Math.Sin(2.0 * Math.PI * frequency * i / SampleRate);
            }
            return window;
        }
    }
}
