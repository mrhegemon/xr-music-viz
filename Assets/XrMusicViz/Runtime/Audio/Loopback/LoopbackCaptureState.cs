namespace XrMusicViz.Audio
{
    /// <summary>High-level status for HUD / permission UX around system-audio (loopback) capture.</summary>
    public enum LoopbackCaptureState
    {
        Unsupported = 0,
        Idle = 1,
        NeedsPermission = 2,
        AwaitingPermission = 3,
        PermissionDenied = 4,
        Starting = 5,
        Capturing = 6,
        Error = 7,
        DeviceMissing = 8
    }
}
