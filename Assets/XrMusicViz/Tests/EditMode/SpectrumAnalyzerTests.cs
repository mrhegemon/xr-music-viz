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
        public void Waveform_StartsAtARisingZeroCrossingAndKeepsBothSigns()
        {
            var analyzer = new SpectrumAnalyzer(SampleRate, FftSize, Bands);
            var window = new float[FftSize];
            for (int i = 0; i < window.Length; i++)
            {
                // A phase offset, so the window does not already start at a crossing.
                window[i] = 0.5f * (float)Math.Sin(2.0 * Math.PI * 220.0 * i / SampleRate + 2.0);
            }

            analyzer.Process(window, 1f / 60f);

            float[] wave = analyzer.Features.Waveform;
            Assert.That(wave.Length, Is.EqualTo(SpectrumAnalyzer.DefaultWaveformSamples));
            Assert.That(wave[0], Is.InRange(-0.01f, 0.1f));
            Assert.That(wave[2], Is.GreaterThan(wave[0]));
            float min = 0f;
            float max = 0f;
            foreach (float v in wave)
            {
                min = Math.Min(min, v);
                max = Math.Max(max, v);
            }

            Assert.That(max, Is.GreaterThan(0.45f));
            Assert.That(min, Is.LessThan(-0.45f));
        }

        [Test]
        public void FeelGain_DoesNotFeedBackIntoTheAnalyzer()
        {
            var analyzer = new SpectrumAnalyzer(SampleRate, FftSize, Bands);
            var tone = ToneWindow(440f);
            for (int frame = 0; frame < 120; frame++)
            {
                analyzer.Process(tone, 1f / 60f);
                MusicReadout.Apply(analyzer.Features, MusicReadout.FeelGain[2]);
            }

            var silence = new float[FftSize];
            for (int frame = 0; frame < 180; frame++)
            {
                analyzer.Process(silence, 1f / 60f);
                MusicReadout.Apply(analyzer.Features, MusicReadout.FeelGain[2]);
            }

            foreach (float level in analyzer.Features.Bands)
            {
                Assert.That(level, Is.LessThan(0.01f));
            }

            Assert.That(analyzer.Features.Silent, Is.True);
        }

        [Test]
        public void QuietTreble_StillMovesBesideLoudBass()
        {
            var analyzer = new SpectrumAnalyzer(SampleRate, FftSize, Bands);
            var window = new float[FftSize];
            for (int i = 0; i < window.Length; i++)
            {
                double t = (double)i / SampleRate;
                window[i] = (float)(0.6 * Math.Sin(2.0 * Math.PI * 80.0 * t) + 0.012 * Math.Sin(2.0 * Math.PI * 6000.0 * t));
            }

            for (int frame = 0; frame < 60; frame++)
            {
                analyzer.Process(window, 1f / 60f);
            }

            // 34 dB below the bass: the old single ceiling showed almost nothing here.
            Assert.That(analyzer.Features.Bands[analyzer.BandIndexForFrequency(6000f)], Is.GreaterThan(0.5f));
        }

        [Test]
        public void BassOnsets_FireTheSameAtHighAndLowFrameRates()
        {
            int slow = CountKicks(30);
            int fast = CountKicks(120);
            Assert.That(slow, Is.GreaterThan(5));
            Assert.That(fast, Is.InRange(slow - 1, slow + 1));
        }

        // Eight seconds of a kick every half second, analysed at a given frame rate.
        static int CountKicks(int fps)
        {
            var analyzer = new SpectrumAnalyzer(SampleRate, FftSize, Bands);
            var window = new float[FftSize];
            int beats = 0;
            for (int frame = 0; frame < 8 * fps; frame++)
            {
                int end = (int)((frame + 1) * (double)SampleRate / fps);
                for (int k = 0; k < FftSize; k++)
                {
                    int s = end - FftSize + k;
                    double inBeat = s >= 0 ? s % (SampleRate / 2) / (double)SampleRate : 1.0;
                    window[k] = inBeat < 0.12 ? (float)(0.7 * Math.Exp(-inBeat * 30.0) * Math.Sin(2.0 * Math.PI * 60.0 * inBeat)) : 0f;
                }

                analyzer.Process(window, 1f / fps);
                if (analyzer.Features.Beat) beats++;
            }

            return beats;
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
