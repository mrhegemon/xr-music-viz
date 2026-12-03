using System.Text;

namespace XrMusicViz.Audio
{
    /// <summary>
    /// Formats loopback status for the flat HUD or world-space HUD hooks without owning hands UX.
    /// </summary>
    public static class LoopbackStatusPresenter
    {
        public static string FormatHudLine(LoopbackInput input)
        {
            if (input == null) return "Loopback: (none)";
            var sb = new StringBuilder(160);
            sb.Append("Loopback [").Append(input.PlatformLabel).Append("]: ");
            sb.Append(StateLabel(input.State));
            if (!string.IsNullOrEmpty(input.StatusMessage))
            {
                sb.Append(" — ").Append(input.StatusMessage);
            }
            return sb.ToString();
        }

        public static string StateLabel(LoopbackCaptureState state)
        {
            switch (state)
            {
                case LoopbackCaptureState.Unsupported: return "unsupported";
                case LoopbackCaptureState.Idle: return "idle";
                case LoopbackCaptureState.NeedsPermission: return "needs permission";
                case LoopbackCaptureState.AwaitingPermission: return "awaiting permission";
                case LoopbackCaptureState.PermissionDenied: return "permission denied";
                case LoopbackCaptureState.Starting: return "starting";
                case LoopbackCaptureState.Capturing: return "capturing";
                case LoopbackCaptureState.Error: return "error";
                case LoopbackCaptureState.DeviceMissing: return "device missing";
                default: return state.ToString();
            }
        }
    }
}
