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
        /// Scales this frame's features. Call after the analyzer writes them.
        /// The next analysis frame replaces the values, so the gain does not stack.
        /// </summary>
        public static void Apply(AudioFeatures features, float gain)
        {
            if (features == null) return;
            if (gain < 0.25f) gain = 0.25f;
            if (gain > 1.6f) gain = 1.6f;
            Scale(features.Bands, gain);
            Scale(features.Peaks, gain);
            Scale(features.Waveform, gain);
            features.Bass = CoreMath.Clamp01(features.Bass * gain);
            features.Mid = CoreMath.Clamp01(features.Mid * gain);
            features.Treble = CoreMath.Clamp01(features.Treble * gain);
            features.Loudness = CoreMath.Clamp01(features.Loudness * gain);
            features.Rms = CoreMath.Clamp01(features.Rms * gain);
            features.Flux = CoreMath.Clamp01(features.Flux * gain);
            features.Pulse = CoreMath.Clamp01(features.Pulse * gain);
            features.BeatStrength = CoreMath.Clamp01(features.BeatStrength * gain);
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

    /// <summary>Median gap between bass beats, shown as BPM. Silent until two beats land in range.</summary>
    public sealed class TempoEstimator
    {
        readonly float[] _gaps;
        int _count;
        int _write;
        float _since = -1f;

        public TempoEstimator(int memory = 6)
        {
            if (memory < 2) memory = 2;
            _gaps = new float[memory];
        }

        public int Bpm { get; private set; }

        public void Tick(bool beat, float dt)
        {
            if (dt < 0f) dt = 0f;
            if (_since >= 0f) _since += dt;
            if (!beat) return;

            if (_since >= 0.28f && _since <= 1.6f)
            {
                _gaps[_write] = _since;
                _write = (_write + 1) % _gaps.Length;
                if (_count < _gaps.Length) _count++;
                float sum = 0f;
                for (int i = 0; i < _count; i++) sum += _gaps[i];
                int bpm = (int)(60f / (sum / _count) + 0.5f);
                if (bpm < 60) bpm = 60;
                if (bpm > 180) bpm = 180;
                Bpm = bpm;
            }

            _since = 0f;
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

            var features = new AudioFeatures(4, 8);
            features.Bass = 1f;
            features.Bands[0] = 0.8f;
            features.Pulse = 1f;
            MusicReadout.Apply(features, MusicReadout.FeelGain[0]);
            Expect(System.Math.Abs(features.Bass - 0.45f) < 0.001f, "calm bass");
            Expect(features.Bands[0] < 0.5f, "calm band");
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
