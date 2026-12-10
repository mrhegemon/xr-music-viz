namespace XrMusicViz.Core
{
    /// <summary>
    /// Per-frame features shared by every visualization. <see cref="SpectrumAnalyzer"/> rewrites all of
    /// them each frame from its own private state, so a consumer may scale or clamp them freely.
    /// Arrays are allocated once and reused.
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

        /// <summary>True on frames where that band jumped enough within a short fixed hop to count as an onset.</summary>
        public bool[] BandBeats { get; }

        /// <summary>
        /// Downsampled mono time-domain window in -1..1, starting at a rising zero crossing so
        /// oscilloscope-style visuals hold still.
        /// </summary>
        public float[] Waveform { get; }

        /// <summary>Overall loudness, 0..1, stretched over the recent dynamic range of the music.</summary>
        public float Loudness;

        /// <summary>Linear RMS of the analysis window, 0..1 (clamped), lightly smoothed.</summary>
        public float Rms;

        /// <summary>Mean of the low, mid and high bands, 0..1.</summary>
        public float Bass;
        public float Mid;
        public float Treble;

        /// <summary>Spectral flux (onset strength), 0..1. Independent of the frame rate.</summary>
        public float Flux;

        /// <summary>Spectral centroid mapped into 0..1 across the analyzer frequency range.</summary>
        public float Centroid;

        /// <summary>True only on the frame a bass onset was detected. For one-shot events such as emitting a burst.</summary>
        public bool Beat;

        /// <summary>One-frame onset flags for the mid and treble ranges.</summary>
        public bool MidBeat;
        public bool TrebleBeat;

        /// <summary>Strength of the detected bass beat, 0..1. Zero when <see cref="Beat"/> is false.</summary>
        public float BeatStrength;

        /// <summary>Bass beat envelope, 0..1, falling linearly. Use for size and brightness.</summary>
        public float Pulse;

        /// <summary>
        /// Onset envelopes, 0..1: jump on a hit and decay over about a quarter second. Use these, not the
        /// one-frame flags, for anything continuous (emission rates, brightness, width).
        /// </summary>
        public float BassHit;
        public float MidHit;
        public float TrebleHit;

        /// <summary>Slow loudness trend over a few seconds, 0..1. Rises in builds and drops in breakdowns.</summary>
        public float Energy;

        /// <summary>True after the input has been silent for a moment.</summary>
        public bool Silent;

        /// <summary>Seconds since the analyzer started.</summary>
        public float Time;
    }
}
