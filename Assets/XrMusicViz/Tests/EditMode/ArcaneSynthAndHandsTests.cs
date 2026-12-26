using System.IO;
using NUnit.Framework;
using UnityEngine;
using XrMusicViz.App.Hands;
using XrMusicViz.Audio;

namespace XrMusicViz.Tests
{
    public sealed class ArcaneSynthAndHandsTests
    {
        [Test]
        public void ArcaneSynth_GeneratesAudioAcrossGroovesPadsAndAirHarp()
        {
            var synth = new ArcaneSynthInput(48000);
            synth.Start();
            var window = new float[2048];

            for (int g = 0; g < ArcaneSynthInput.GrooveNames.Length; g++)
            {
                synth.SetGroove((ArcaneSynthInput.GroovePreset)g);
                synth.SetBeatEnabled(true);
                synth.StepDeterministic(0.15f);
                Assert.That(synth.ReadLatest(window), Is.True, "groove " + g + " delivers PCM");
                float peak = PeakAbs(window);
                Assert.That(peak, Is.GreaterThan(0.01f), "groove " + g + " is audible");
                Assert.That(peak, Is.LessThanOrEqualTo(1.01f), "groove " + g + " stays clipped safely");
            }

            // Silence beat generator, trigger each of the 8 spatial pads, and verify finite audible output.
            synth.SetBeatEnabled(false);
            for (int pad = 0; pad < ArcanePadRig.PadCount; pad++)
            {
                synth.TriggerPad(pad, 0.95f);
                synth.StepDeterministic(0.05f);
                Assert.That(synth.ReadLatest(window), Is.True);
                Assert.That(PeakAbs(window), Is.GreaterThan(0.01f), "pad " + pad + " is audible");
            }

            // Continuous scale-quantized Air Harp gesture.
            synth.SetAirHarp(true, 0.65f, 0.8f);
            synth.StepDeterministic(0.08f);
            Assert.That(synth.ReadLatest(window), Is.True);
            Assert.That(PeakAbs(window), Is.GreaterThan(0.01f), "air harp is audible");
            synth.SetAirHarp(false, 0.5f, 0.5f);

            // Stereo WAV recording produces a valid RIFF/WAVE file.
            string tempWav = Path.Combine(Path.GetTempPath(), "arcane-synth-test.wav");
            synth.BeginRecording(0.25f);
            synth.TriggerPad(4, 0.9f);
            synth.StepDeterministic(0.12f);
            synth.EndRecordingToWav(tempWav);
            Assert.That(File.Exists(tempWav), Is.True, "wav written");
            byte[] header = File.ReadAllBytes(tempWav);
            Assert.That(header.Length, Is.GreaterThan(44 + 4096), "wav has audio payload");
            Assert.That((char)header[0] == 'R' && (char)header[1] == 'I' && (char)header[2] == 'F' && (char)header[3] == 'F', Is.True);
            File.Delete(tempWav);
            synth.Stop();
        }

        [Test]
        public void HandsPointer_VirtualOverrideTracksVelocity()
        {
            var pointer = new HandsPointer();
            var l0 = new HandsPointer.TipState { Tracked = true, IsHand = true, Position = new Vector3(0f, 1.2f, 0.4f), PalmPosition = new Vector3(0f, 1.2f, 0.36f), PalmNormal = Vector3.back };
            var r0 = new HandsPointer.TipState { Tracked = true, IsHand = true, Position = new Vector3(0.2f, 1.2f, 0.4f), PalmPosition = new Vector3(0.2f, 1.2f, 0.36f), PalmNormal = Vector3.back };
            pointer.SetVirtualOverride(true, l0, r0);
            pointer.Tick(1f / 60f);

            var r1 = r0;
            r1.Position += new Vector3(0.03f, 0f, 0f);
            pointer.SetVirtualOverride(true, l0, r1);
            pointer.Tick(1f / 60f);

            Assert.That(pointer.HandsSubsystemActive, Is.True);
            Assert.That(pointer.Right.Velocity.x, Is.GreaterThan(0.1f));
            pointer.ClearVirtualOverride();
        }

        static float PeakAbs(float[] samples)
        {
            float peak = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float a = Mathf.Abs(samples[i]);
                Assert.That(float.IsNaN(a) || float.IsInfinity(a), Is.False, "finite sample");
                if (a > peak) peak = a;
            }

            return peak;
        }
    }
}
