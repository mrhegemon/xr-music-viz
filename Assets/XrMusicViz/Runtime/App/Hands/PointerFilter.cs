using UnityEngine;
using TipState = XrMusicViz.App.Hands.HandsPointer.TipState;

#if UNITY_EDITOR
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("XrMusicViz.Tests.EditMode")]
#endif

namespace XrMusicViz.App.Hands
{
    /// <summary>Merge available pinch measurements before applying hysteresis once per side.</summary>
    internal struct PointerSample
    {
        public TipState Tip;
        public bool MetaAim;
        public bool HasPinch;
        public bool Press;
        public bool Hold;

        public void SetFingerDistance(float metres)
        {
            HasPinch = true;
            Tip.PinchStrength = Mathf.InverseLerp(0.038f, 0.012f, metres);
            Press = metres < 0.025f;
            Hold = metres < 0.035f;
        }

        public void AddMetaPinch(float strength, bool pressed)
        {
            HasPinch = true;
            Tip.PinchStrength = Mathf.Max(Tip.PinchStrength, Mathf.Clamp01(strength));
            Press |= pressed || strength >= 0.9f;
            Hold |= pressed || strength >= 0.7f;
        }

        public void SetControllerPress(float strength, bool button)
        {
            HasPinch = true;
            Tip.PinchStrength = button ? 1f : Mathf.Clamp01(strength);
            Press = Tip.PinchStrength >= 0.55f;
            Hold = Tip.PinchStrength >= 0.41f;
        }
    }

    /// <summary>One independent history per side. No held input is replayed after a gap.</summary>
    internal sealed class PointerFilter
    {
        TipState _last;
        Vector3 _previousPosition;
        bool _wasScripted;
        bool _hadMetaAim;
        bool _pinchReady;
        bool _stickReady;

        public TipState Step(in PointerSample sample, float dt, Vector3? eye, bool scripted = false)
        {
            TipState tip = sample.Tip;
            if (!tip.Tracked)
            {
                _last = new TipState { PinchCanceled = _last.Pinching };
                return _last;
            }

            Vector3 delta = tip.Position - _previousPosition;
            _previousPosition = tip.Position;
            float maxTravel = Mathf.Max(0.10f, dt * 8f);
            bool reset = !_last.Tracked || _last.IsHand != tip.IsHand || _wasScripted != scripted ||
                dt >= 0.1f || delta.sqrMagnitude > maxTravel * maxTravel;

            if (!scripted)
            {
                tip.Reacquired = reset;
                tip.PinchCanceled = _last.Pinching && (reset || !sample.HasPinch);
                // A hand can return with its fingers still together. Wait for a real
                // release, including after losing only the thumb joint.
                if (reset || !sample.HasPinch) _pinchReady = false;
                if (sample.HasPinch && !sample.Hold) _pinchReady = true;
                tip.Pinching = _pinchReady && (_last.Pinching ? sample.Hold : sample.Press);
                if (!_pinchReady) tip.PinchStrength = 0f;
                if (reset) _stickReady = false;
                if (tip.Thumbstick.sqrMagnitude < 0.16f) _stickReady = true;
                if (!_stickReady) tip.Thumbstick = Vector2.zero;
                if (!reset) SmoothPose(ref tip, dt, sample.MetaAim == _hadMetaAim);
            }

            // Keep the velocity independent of visual filtering for musical strikes.
            tip.Velocity = reset || tip.PinchCanceled ? Vector3.zero : Vector3.Lerp(_last.Velocity,
                Vector3.ClampMagnitude(delta / dt, 8f), 1f - Mathf.Exp(-dt * 22f));
            tip.PalmUpToHead = false;
            if (eye.HasValue && tip.IsHand && !tip.Pinching && tip.PalmNormal.sqrMagnitude > 0.01f)
            {
                Vector3 toEye = eye.Value - tip.PalmPosition;
                float threshold = !reset && _last.PalmUpToHead ? 0.53f : 0.68f;
                tip.PalmUpToHead = toEye.sqrMagnitude >= 0.01f &&
                    Vector3.Dot(tip.PalmNormal.normalized, toEye.normalized) > threshold;
            }
            _wasScripted = scripted;
            _hadMetaAim = sample.MetaAim;
            _last = tip;
            return tip;
        }

        void SmoothPose(ref TipState tip, float dt, bool sameAim)
        {
            // Strong damping for a resting pointer, quickly reduced for intentional motion.
            // Never sweep the cursor between a lost Meta ray and the knuckle fallback.
            float move = Blend((_last.Position - tip.Position).sqrMagnitude, 0.015f, dt);
            tip.Position = Vector3.Lerp(_last.Position, tip.Position, move);
            if (tip.PalmNormal != Vector3.zero && _last.PalmNormal != Vector3.zero)
            {
                tip.PalmPosition = Vector3.Lerp(_last.PalmPosition, tip.PalmPosition, move);
                tip.PalmNormal = Direction(_last.PalmNormal, tip.PalmNormal, dt);
            }
            if (!sameAim || !tip.AimValid || !_last.AimValid) return;
            float aim = Blend((_last.AimOrigin - tip.AimOrigin).sqrMagnitude, 0.02f, dt);
            tip.AimOrigin = Vector3.Lerp(_last.AimOrigin, tip.AimOrigin, aim);
            tip.AimDirection = Direction(_last.AimDirection, tip.AimDirection, dt);
        }

        static Vector3 Direction(Vector3 from, Vector3 to, float dt)
        {
            float blend = Blend((from - to).sqrMagnitude, 0.14f, dt);
            return Vector3.Lerp(from, to, blend).normalized;
        }

        static float Blend(float squaredError, float fastAt, float dt)
        {
            float rate = Mathf.Lerp(26f, 180f, squaredError / (fastAt * fastAt));
            return 1f - Mathf.Exp(-dt * rate);
        }
    }
}
