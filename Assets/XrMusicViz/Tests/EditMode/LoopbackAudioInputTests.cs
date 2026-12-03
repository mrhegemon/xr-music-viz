using NUnit.Framework;
using XrMusicViz.Audio;
using XrMusicViz.Core;

namespace XrMusicViz.Tests
{
    public sealed class LoopbackAudioInputTests
    {
        const int SampleRate = 48000;
        const int FftSize = 2048;

        [Test]
        public void PcmRingBuffer_WritesAndReadsNewestWindow()
        {
            var ring = new PcmRingBuffer(1024);
            var block = new float[100];
            for (int i = 0; i < block.Length; i++) block[i] = i;

            ring.Write(block);
            Assert.That(ring.Count, Is.EqualTo(100));

            var window = new float[50];
            Assert.That(ring.TryReadLatest(window), Is.True);
            Assert.That(window[0], Is.EqualTo(50f).Within(1e-5f));
            Assert.That(window[49], Is.EqualTo(99f).Within(1e-5f));
        }

        [Test]
        public void PcmRingBuffer_DownmixesInterleavedStereo()
        {
            var ring = new PcmRingBuffer(256);
            var stereo = new float[] { 0f, 2f, 2f, 4f, 4f, 6f }; // frames (0,2), (2,4), (4,6) → mono 1,3,5
            ring.WriteInterleaved(stereo, 2);

            var mono = new float[3];
            Assert.That(ring.TryReadLatest(mono), Is.True);
            Assert.That(mono[0], Is.EqualTo(1f).Within(1e-5f));
            Assert.That(mono[1], Is.EqualTo(3f).Within(1e-5f));
            Assert.That(mono[2], Is.EqualTo(5f).Within(1e-5f));
        }

        [Test]
        public void LoopbackInput_FeedsSpectrumAnalyzer_FromSyntheticPcm()
        {
            var backend = new SimulatedLoopbackCapture(SampleRate, autoTone: false);
            var input = new LoopbackInput(backend);
            var analyzer = new SpectrumAnalyzer(SampleRate, FftSize, 48);
            var window = new float[FftSize];

            Assert.That(input.DisplayName, Is.EqualTo("Loopback"));
            Assert.That(input.IsAvailable, Is.True);

            input.Start();
            Assert.That(input.State, Is.EqualTo(LoopbackCaptureState.Capturing));

            // One second of 440 Hz tone — enough energy for non-zero loudness after processing.
            backend.PushTone(440f, SampleRate, amplitude: 0.5f);

            Assert.That(input.ReadLatest(window), Is.True);
            for (int frame = 0; frame < 30; frame++)
            {
                analyzer.Process(window, 1f / 60f);
            }

            Assert.That(analyzer.Features.Loudness, Is.GreaterThan(0.01f));
            Assert.That(analyzer.Features.Rms, Is.GreaterThan(0.01f));
        }

        [Test]
        public void LoopbackInput_PermissionDenial_IsMockableAndBlocksRead()
        {
            var backend = new SimulatedLoopbackCapture(SampleRate, autoTone: false);
            backend.SimulatePermissionDenial();
            var input = new LoopbackInput(backend);
            var window = new float[FftSize];

            input.Start();
            Assert.That(input.State, Is.EqualTo(LoopbackCaptureState.PermissionDenied));
            Assert.That(input.StatusMessage, Does.Contain("denied").IgnoreCase);
            Assert.That(input.IsRunning, Is.False);
            Assert.That(input.ReadLatest(window), Is.False);

            // Retry after denial can succeed.
            input.Start();
            Assert.That(input.State, Is.EqualTo(LoopbackCaptureState.Capturing));
            backend.PushTone(220f, FftSize);
            Assert.That(input.ReadLatest(window), Is.True);
        }

        [Test]
        public void LoopbackInput_UnsupportedBackend_IsNotAvailable()
        {
            var backend = new SimulatedLoopbackCapture(supported: false);
            var input = new LoopbackInput(backend);
            Assert.That(input.IsAvailable, Is.False);
            Assert.That(input.State, Is.EqualTo(LoopbackCaptureState.Unsupported));

            input.Start();
            Assert.That(input.IsRunning, Is.False);
        }

        [Test]
        public void IosLoopbackCapture_DocumentsPlatformLimit()
        {
            var ios = new IosLoopbackCapture();
            Assert.That(ios.IsSupported, Is.False);
            Assert.That(ios.State, Is.EqualTo(LoopbackCaptureState.Unsupported));
            Assert.That(ios.StatusMessage, Does.Contain("iOS").IgnoreCase);
            Assert.That(new LoopbackInput(ios).IsAvailable, Is.False);
        }

        [Test]
        public void SourceSwitching_LoopbackMicAndDemo_StayIndependent()
        {
            var loopbackBackend = new SimulatedLoopbackCapture(SampleRate, autoTone: false);
            var loopback = new LoopbackInput(loopbackBackend);
            var demo = new SyntheticInput(SampleRate, () => 1.0);
            var window = new float[FftSize];

            demo.Start();
            Assert.That(demo.ReadLatest(window), Is.True);
            float demoSample = window[0];
            demo.Stop();

            loopback.Start();
            loopbackBackend.PushTone(880f, FftSize, amplitude: 0.6f);
            Assert.That(loopback.ReadLatest(window), Is.True);
            Assert.That(window[0], Is.Not.EqualTo(demoSample));

            loopback.Stop();
            Assert.That(loopback.IsRunning, Is.False);

            demo.Start();
            Assert.That(demo.ReadLatest(window), Is.True);
            Assert.That(demo.IsRunning, Is.True);
        }

        [Test]
        public void LoopbackStatusPresenter_FormatsHudLine()
        {
            var backend = new SimulatedLoopbackCapture(SampleRate, autoTone: false);
            var input = new LoopbackInput(backend);
            input.Start();
            string line = LoopbackStatusPresenter.FormatHudLine(input);
            Assert.That(line, Does.Contain("Loopback"));
            Assert.That(line, Does.Contain("capturing").IgnoreCase);
            Assert.That(LoopbackStatusPresenter.StateLabel(LoopbackCaptureState.PermissionDenied),
                Is.EqualTo("permission denied"));
        }
    }
}
