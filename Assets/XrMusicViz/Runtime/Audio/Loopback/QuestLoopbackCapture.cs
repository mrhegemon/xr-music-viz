namespace XrMusicViz.Audio
{
    /// <summary>
    /// Quest / Android XR adapter. Uses the same AudioPlaybackCapture + MediaProjection path as phones
    /// when the headset OS exposes it. Many Quest apps opt out of capture; treat Loopback as best-effort.
    /// </summary>
    public sealed class QuestLoopbackCapture : AndroidLoopbackCapture
    {
        public QuestLoopbackCapture() : base(questFlavor: true)
        {
        }

        public override string PlatformLabel => "Quest";
    }
}
