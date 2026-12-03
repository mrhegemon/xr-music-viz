namespace XrMusicViz.Core
{
    /// <summary>
    /// Per-frame features shared by every visualization. Written by <see cref="SpectrumAnalyzer"/>;
    /// visuals only read it. Arrays are allocated once and reused.
    /// </summary>
    public sealed class AudioFeatures
    {
        public AudioFeatures(int bandCount, int waveformSamples = 128)
        {
            BandCount = bandCount;
            Bands = new float[bandCount];
            Peaks = new float[bandCount];
            BandBeats = new bool[bandCount];
            Waveform = new float[waveformSamples];
        }

        public int BandCount { get; }

        /// <summary>Log-spaced band levels, 0..1, smoothed with attack and release.</summary>
        public float[] Bands { get; }

        /// <summary>Peak hold of <see cref="Bands"/> with a slow fall.</summary>
        public float[] Peaks { get; }

        /// <summary>True on frames where that band's raw mean jumped enough to count as an onset.</summary>
        public bool[] BandBeats { get; }

        /// <summary>
        /// Downsampled mono time-domain window in roughly -1..1.
        /// Used for oscilloscope / circular / spherical waveform visuals.
        /// </summary>
        public float[] Waveform { get; }

        /// <summary>Overall loudness, 0..1, smoothed.</summary>
        public float Loudness;

        /// <summary>Linear RMS of the analysis window, 0..1 (clamped).</summary>
        public float Rms;

        /// <summary>Mean of the low, mid and high bands, 0..1.</summary>
        public float Bass;
        public float Mid;
        public float Treble;

        /// <summary>Spectral flux (onset strength), 0..1.</summary>
        public float Flux;

        /// <summary>Spectral centroid mapped into 0..1 across the analyzer frequency range.</summary>
        public float Centroid;

        /// <summary>True only on the frame a bass-oriented beat was detected.</summary>
        public bool Beat;

        /// <summary>Beat flags for mid and treble ranges (parity with multi-range beat tools).</summary>
        public bool MidBeat;
        public bool TrebleBeat;

        /// <summary>Strength of the detected bass beat, 0..1. Zero when <see cref="Beat"/> is false.</summary>
        public float BeatStrength;

        /// <summary>Decaying beat envelope, 0..1. Use this for smooth reactions.</summary>
        public float Pulse;

        /// <summary>Seconds since the analyzer started.</summary>
        public float Time;
    }
}
