namespace XrMusicViz.Core
{
    /// <summary>
    /// What Synesthesia, CSMIC, and the Vision Pro visualizers put on screen:
    /// a bass/mid/treble meter, a tempo, and a feel (intensity) the listener can turn down.
    /// </summary>
    public static class MusicReadout
    {
        public static readonly string[] FeelNames = { "Calm", "Normal", "Live" };
        public static readonly float[] FeelGain = { 0.45f, 1f, 1.4f };

        public static int WrapFeel(int index)
        {
            int n = FeelNames.Length;
            if (n == 0) return 0;
            int m = index % n;
            return m < 0 ? m + n : m;
        }

        public static string Meter(float level)
        {
            int filled = (int)(CoreMath.Clamp01(level) * 4f + 0.5f);
            if (filled < 0) filled = 0;
            if (filled > 4) filled = 4;
            return "####".Substring(0, filled) + "----".Substring(0, 4 - filled);
        }

        public static string Line(float bass, float mid, float treble, bool beat, int bpm, int feelIndex)
        {
            feelIndex = WrapFeel(feelIndex);
            string tempo = bpm > 0 ? bpm + " bpm" : "-- bpm";
            string beatWord = beat ? "  BEAT" : "";
            return FeelNames[feelIndex]
                + "  B" + Meter(bass)
                + " M" + Meter(mid)
                + " T" + Meter(treble)
                + "  " + tempo
                + beatWord;
        }

        /// <summary>
        /// Scales this frame's features. Call after the analyzer writes them; it keeps its own state,
        /// so the gain never feeds back. Calm (a gain below 0.6) also drops the one-frame beat flags,
        /// which removes bursts and snaps while the smooth envelopes keep moving.
        /// </summary>
        public static void Apply(AudioFeatures features, float gain)
        {
            if (features == null) return;
            if (gain < 0.25f) gain = 0.25f;
            if (gain > 1.6f) gain = 1.6f;
            Scale(features.Bands, gain);
            Scale(features.Peaks, gain);
            float[] wave = features.Waveform;
            for (int i = 0; i < wave.Length; i++)
            {
                float v = wave[i] * gain;
                wave[i] = v < -1f ? -1f : v > 1f ? 1f : v;
            }

            features.Bass = CoreMath.Clamp01(features.Bass * gain);
            features.Mid = CoreMath.Clamp01(features.Mid * gain);
            features.Treble = CoreMath.Clamp01(features.Treble * gain);
            features.Loudness = CoreMath.Clamp01(features.Loudness * gain);
            features.Rms = CoreMath.Clamp01(features.Rms * gain);
            features.Flux = CoreMath.Clamp01(features.Flux * gain);
            features.Pulse = CoreMath.Clamp01(features.Pulse * gain);
            features.BassHit = CoreMath.Clamp01(features.BassHit * gain);
            features.MidHit = CoreMath.Clamp01(features.MidHit * gain);
            features.TrebleHit = CoreMath.Clamp01(features.TrebleHit * gain);
            features.Energy = CoreMath.Clamp01(features.Energy * gain);
            features.BeatStrength = CoreMath.Clamp01(features.BeatStrength * gain);
            if (gain >= 0.6f) return;

            features.Beat = false;
            features.MidBeat = false;
            features.TrebleBeat = false;
            features.BeatStrength = 0f;
            for (int i = 0; i < features.BandBeats.Length; i++) features.BandBeats[i] = false;
        }

        static void Scale(float[] values, float gain)
        {
            if (values == null) return;
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = CoreMath.Clamp01(values[i] * gain);
            }
        }
    }

    /// <summary>
    /// Median gap between bass beats, shown as BPM. Silent until the gaps agree, and again once
    /// the beats stop.
    /// </summary>
    public sealed class TempoEstimator
    {
        const float ForgetAfterSeconds = 3f;

        readonly float[] _gaps;
        readonly float[] _sorted;
        int _count;
        int _write;
        float _since = -1f;

        public TempoEstimator(int memory = 12)
        {
            if (memory < 4) memory = 4;
            _gaps = new float[memory];
            _sorted = new float[memory];
        }

        public int Bpm { get; private set; }

        public void Reset()
        {
            _count = 0;
            _write = 0;
            _since = -1f;
            Bpm = 0;
        }

        public void Tick(bool beat, float dt)
        {
            if (dt < 0f) dt = 0f;
            if (_since >= 0f) _since += dt;
            if (_since > ForgetAfterSeconds) Reset();
            if (!beat) return;

            if (_since >= 0.28f && _since <= 1.6f)
            {
                // Fold half- and double-time gaps into one octave (80 to 160 BPM).
                float gap = _since;
                while (gap > 0.75f) gap *= 0.5f;
                while (gap < 0.375f) gap *= 2f;
                _gaps[_write] = gap;
                _write = (_write + 1) % _gaps.Length;
                if (_count < _gaps.Length) _count++;
                Estimate();
            }

            _since = 0f;
        }

        void Estimate()
        {
            if (_count < 4) return;
            System.Array.Copy(_gaps, _sorted, _count);
            System.Array.Sort(_sorted, 0, _count);
            float median = _sorted[_count / 2];
            int agreeing = 0;
            float sum = 0f;
            for (int i = 0; i < _count; i++)
            {
                if (System.Math.Abs(_sorted[i] - median) > median * 0.08f) continue;
                agreeing++;
                sum += _sorted[i];
            }

            // Show nothing rather than a number that jumps around.
            Bpm = agreeing * 2 >= _count ? (int)(60f / (sum / agreeing) + 0.5f) : 0;
        }
    }

    public static class MusicReadoutChecks
    {
        public static void Run()
        {
            Expect(MusicReadout.Meter(0f) == "----", "empty meter");
            Expect(MusicReadout.Meter(1f) == "####", "full meter");
            Expect(MusicReadout.Meter(0.5f) == "##--", "half meter");
            Expect(MusicReadout.Line(1f, 0f, 0f, true, 120, 0).Contains("Calm"), "calm name");
            Expect(MusicReadout.Line(1f, 0f, 0f, true, 120, 0).Contains("BEAT"), "beat word");
            Expect(MusicReadout.Line(1f, 0f, 0f, true, 120, 0).Contains("120 bpm"), "bpm text");

            var tempo = new TempoEstimator();
            tempo.Tick(true, 0.5f);
            for (int i = 0; i < 8; i++) tempo.Tick(true, 0.5f);
            Expect(tempo.Bpm == 120, "120 bpm from half-second gaps, got " + tempo.Bpm);
            tempo.Tick(false, 4f);
            Expect(tempo.Bpm == 0, "tempo forgotten after silence, got " + tempo.Bpm);

            var features = new AudioFeatures(4, 8);
            features.Bass = 1f;
            features.Bands[0] = 0.8f;
            features.Pulse = 1f;
            features.Beat = true;
            features.Waveform[0] = -0.5f;
            MusicReadout.Apply(features, MusicReadout.FeelGain[0]);
            Expect(System.Math.Abs(features.Bass - 0.45f) < 0.001f, "calm bass");
            Expect(features.Bands[0] < 0.5f, "calm band");
            Expect(!features.Beat, "calm drops beat snaps");
            Expect(features.Waveform[0] < 0f, "waveform keeps its sign");
            features.Bass = 1f;
            MusicReadout.Apply(features, MusicReadout.FeelGain[2]);
            Expect(features.Bass == 1f, "live clamps");
        }

        static void Expect(bool ok, string message)
        {
            if (!ok) throw new System.InvalidOperationException("music readout check failed: " + message);
        }
    }
}
