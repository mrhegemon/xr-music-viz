using UnityEngine;
using UnityEngine.XR;

namespace XrMusicViz.App.Hands
{
    /// <summary>
    /// Grab / move / two-hand scale / pin the overhead chandelier stage using hands or controller grips.
    /// </summary>
    public sealed class ChandelierManipulator
    {
        Transform _stage;
        bool _pinned;
        bool _leftHeld;
        bool _rightHeld;
        Vector3 _grabOffset;
        float _scaleGrabDistance = 1f;
        Vector3 _scaleGrab;
        float _currentScale = 1f;

        const float GrabRadius = 0.55f;
        const float MinScale = 0.45f;
        const float MaxScale = 2.4f;

        public bool Pinned => _pinned;
        public bool IsManipulating => _leftHeld || _rightHeld;
        public bool IsScaling => _leftHeld && _rightHeld;
        public float Scale => _currentScale;

        public void Bind(Transform stage)
        {
            _stage = stage;
            _leftHeld = _rightHeld = false;
            if (_stage != null) _currentScale = _stage.localScale.x;
        }

        public void SetPinned(bool pinned)
        {
            _pinned = pinned;
            if (_pinned) _leftHeld = _rightHeld = false;
        }

        public void TogglePin() => SetPinned(!_pinned);

        public bool CanGrab(in HandsPointer.TipState tip) =>
            !_pinned && _stage != null && tip.Tracked && tip.Pinching && NearStage(tip.Position);

        public void Tick(in HandsPointer.TipState left, in HandsPointer.TipState right, float dt,
            bool allowLeft = true, bool allowRight = true)
        {
            if (_stage == null || _pinned) return;

            bool leftGrab = allowLeft && left.Tracked && !left.Reacquired && left.Pinching
                && (_leftHeld || NearStage(left.Position));
            bool rightGrab = allowRight && right.Tracked && !right.Reacquired && right.Pinching
                && (_rightHeld || NearStage(right.Position));
            bool changed = leftGrab != _leftHeld || rightGrab != _rightHeld;
            _leftHeld = leftGrab;
            _rightHeld = rightGrab;
            if (!IsManipulating) return;

            // Rebase whenever a hand joins, departs or changes sides. Keep the original
            // offset from the midpoint so two hands never teleport the sculpture.
            Vector3 anchor = IsScaling ? (left.Position + right.Position) * 0.5f
                : leftGrab ? left.Position : right.Position;
            if (changed)
            {
                _grabOffset = _stage.position - anchor;
                if (IsScaling)
                {
                    _scaleGrabDistance = Mathf.Max(0.05f, Vector3.Distance(left.Position, right.Position));
                    _scaleGrab = _stage.localScale;
                }
                return;
            }

            _stage.position = anchor + _grabOffset;
            if (IsScaling)
            {
                float ratio = Mathf.Max(0.05f, Vector3.Distance(left.Position, right.Position)) / _scaleGrabDistance;
                _currentScale = Mathf.Clamp(_scaleGrab.x * ratio, MinScale, MaxScale);
                _stage.localScale = Vector3.one * _currentScale;
            }
        }

        /// <summary>Controller menu button rising edge → recenter request helper.</summary>
        public static bool MenuWasPressedThisFrame(ref bool wasPressed)
        {
            bool pressed = MenuPressed(XRNode.LeftHand) || MenuPressed(XRNode.RightHand);
            bool rising = pressed && !wasPressed;
            wasPressed = pressed;
            return rising;
        }

        static bool MenuPressed(XRNode node)
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            return device.isValid && device.TryGetFeatureValue(CommonUsages.menuButton, out bool v) && v;
        }

        bool NearStage(Vector3 tip)
        {
            Vector3 closest = _stage.position;
            // Soft vertical cylinder around the chandelier.
            Vector3 flat = tip;
            flat.y = closest.y;
            float radial = Vector3.Distance(flat, closest);
            float vertical = Mathf.Abs(tip.y - closest.y);
            return radial <= GrabRadius * Mathf.Max(0.75f, _currentScale) && vertical <= 0.75f * Mathf.Max(0.75f, _currentScale);
        }
    }
}
