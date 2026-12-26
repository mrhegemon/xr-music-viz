using UnityEngine;

namespace XrMusicViz.App.Hands
{
    /// <summary>Route a pinch once, including its release. A held pinch cannot change owners.</summary>
    public struct PinchCapture
    {
        public enum Target { None, Panel, Pads, Stage, Air, Canceled }

        Target _held;
        public bool BlockPanel => _held != Target.None && _held != Target.Panel;
        public bool BlockPads => _held != Target.None && _held != Target.Pads;

        public Target Cancel()
        {
            if (_held != Target.None) _held = Target.Canceled;
            return Target.Canceled;
        }

        public Target Tick(in HandsPointer.TipState tip, bool panel, bool pads, bool stage)
        {
            if (!tip.Tracked || tip.Reacquired || tip.PinchCanceled)
            {
                _held = tip.Pinching ? Target.Canceled : Target.None;
                return Target.Canceled;
            }

            if (tip.Pinching && _held == Target.None)
                _held = panel ? Target.Panel : pads ? Target.Pads : stage ? Target.Stage : Target.Air;

            var owner = _held;
            if (!tip.Pinching) _held = Target.None;
            return owner;
        }
    }

    public struct PalmSummon
    {
        float _hold;
        float _away;
        bool _summoned;

        public bool Pending => !_summoned && _hold > 0.1f;

        public bool Tick(in HandsPointer.TipState left, bool busy, float dt)
        {
            // A missing hand, accidental pinch or momentary wobble cannot re-arm a held palm.
            if (!left.Tracked || !left.IsHand || left.Reacquired || left.Pinching || busy
                || left.PalmNormal.sqrMagnitude < 0.01f)
            {
                _away = _hold = 0f;
                return false;
            }
            if (!left.PalmUpToHead)
            {
                _hold = 0f;
                _away += dt;
                if (_away >= 0.16f) _summoned = false;
                return false;
            }

            _away = 0f;
            if (_summoned) return false;
            _hold += dt;
            if (_hold < 0.42f) return false;
            _summoned = true;
            return true;
        }
    }

    /// <summary>One strike per finger approach or ray pinch, independent of its neighbour.</summary>
    public struct PadPress
    {
        bool _armed;

        public bool Tick(in HandsPointer.TipState tip, float depth)
        {
            if (!tip.Tracked || tip.Reacquired || tip.PinchCanceled)
            {
                _armed = false;
                return false;
            }
            if (!tip.Pinching && depth < -0.016f) _armed = true;
            if (!_armed || (!tip.Pinching && depth < -0.008f)) return false;
            _armed = false;
            return true;
        }
    }

    /// <summary>
    /// The right pinch starts undecided. A quick lateral motion can change scenes on release.
    /// A steady hold starts the synth instead and keeps it until release.
    /// </summary>
    public struct AirGesture
    {
        const float SwipeDistance = 0.10f;
        const float SwipeWindow = 0.5f;
        const float HarpDelay = 0.28f;

        Vector3 _start;
        Vector3 _right;
        float _elapsed;
        int _direction;
        bool _holding;
        bool _offerHarp;
        public bool HarpPlaying { get; private set; }

        public string Hint => HarpPlaying ? "Air harp · Up/down pitch · Sideways tone"
            : _direction > 0 ? "Release for next scene"
            : _direction < 0 ? "Release for previous scene"
            : _holding && _elapsed < SwipeWindow ? (_offerHarp ? "Swipe for scene · Hold for harp" : "Swipe sideways to change scene")
            : string.Empty;

        public int Tick(in HandsPointer.TipState tip, PinchCapture.Target owner,
            Vector3 headRight, bool harpAvailable, float dt)
        {
            if (owner != PinchCapture.Target.Air || !tip.Tracked || tip.Reacquired || tip.PinchCanceled)
            {
                this = default;
                return 0;
            }

            if (!tip.Pinching)
            {
                // Use the last pinched pose. Straightening the index finger can move its tip
                // several centimetres, especially on a frame with a low-confidence joint.
                int change = _holding && _elapsed + dt <= SwipeWindow ? _direction : 0;
                this = default;
                return change;
            }

            if (!_holding)
            {
                _holding = true;
                _offerHarp = harpAvailable;
                _start = tip.Position;
                _right = Vector3.ProjectOnPlane(headRight, Vector3.up).normalized;
                return 0;
            }

            _elapsed += dt;
            Vector3 delta = tip.Position - _start;
            float x = Vector3.Dot(delta, _right);
            // Require a clearly sideways motion, measured along the original head orientation.
            bool lateral = x * x >= 0.68f * delta.sqrMagnitude;
            if (_offerHarp && harpAvailable && _elapsed >= HarpDelay
                && (!lateral || Mathf.Abs(x) < 0.06f || _elapsed > SwipeWindow))
                HarpPlaying = true;

            bool swipe = !HarpPlaying && _elapsed >= 0.05f && _elapsed < SwipeWindow
                && lateral && Mathf.Abs(x) >= SwipeDistance;
            _direction = swipe ? (x > 0f ? 1 : -1) : 0;
            return 0;
        }
    }

    /// <summary>One scene or sensitivity step per excursion, with a neutral zone for re-arming.</summary>
    public struct StickStep
    {
        bool _latched;

        public int Tick(in HandsPointer.TipState tip, float axis)
        {
            if (!tip.Tracked || tip.Reacquired || tip.IsHand || tip.Pinching)
                _latched = true;
            else if (Mathf.Abs(axis) < 0.35f) _latched = false;
            else if (!_latched && Mathf.Abs(axis) > 0.72f)
            {
                _latched = true;
                return axis > 0f ? 1 : -1;
            }
            return 0;
        }
    }
}
