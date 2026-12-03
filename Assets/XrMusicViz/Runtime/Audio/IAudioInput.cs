namespace XrMusicViz.Audio
{
    /// <summary>
    /// A source of mono audio the analyzer can read. Implementations: live microphone,
    /// the built-in demo signal, looped audio clips, and system / loopback capture.
    /// </summary>
    public interface IAudioInput
    {
        /// <summary>Name shown in the UI.</summary>
        string DisplayName { get; }

        /// <summary>True when the source can run right now (device present, permission granted, clip loaded).</summary>
        bool IsAvailable { get; }

        /// <summary>True while the source is delivering audio.</summary>
        bool IsRunning { get; }

        /// <summary>Sample rate of the samples returned by <see cref="ReadLatest"/>.</summary>
        int SampleRate { get; }

        void Start();

        void Stop();

        /// <summary>Fills <paramref name="destination"/> with the newest mono samples. Returns false if no data is ready.</summary>
        bool ReadLatest(float[] destination);
    }
}
