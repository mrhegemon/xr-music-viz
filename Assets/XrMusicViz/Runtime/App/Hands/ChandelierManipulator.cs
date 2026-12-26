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
        bool _grabbing;
        bool _scaling;
        Vector3 _grabOffset;
        float _scaleGrabDistance = 1f;
        Vector3 _scaleGrab;
        float _baseScale = 1f;
        float _currentScale = 1f;

        const float GrabRadius = 0.55f;
        const float MinScale = 0.45f;
        const float MaxScale = 2.4f;

        public bool Pinned => _pinned;
        public bool IsManipulating => _grabbing || _scaling;
        public bool IsScaling => _scaling;
        public float Scale => _currentScale;

        public void Bind(Transform stage)
        {
            _stage = stage;
            if (_stage != null)
            {
                _baseScale = _stage.localScale.x;
                _currentScale = _baseScale;
            }
        }

        public void SetPinned(bool pinned)
        {
            _pinned = pinned;
            if (_pinned)
            {
                _grabbing = false;
                _scaling = false;
            }
        }

        public void TogglePin() => SetPinned(!_pinned);

        public void Tick(in HandsPointer.TipState left, in HandsPointer.TipState right, float dt)
        {
            if (_stage == null || _pinned) return;

            bool leftNear = left.Tracked && NearStage(left.Position);
            bool rightNear = right.Tracked && NearStage(right.Position);
            bool leftGrab = left.Pinching && leftNear;
            bool rightGrab = right.Pinching && rightNear;

            if (leftGrab && rightGrab)
            {
                float distance = Vector3.Distance(left.Position, right.Position);
                if (!_scaling)
                {
                    _scaling = true;
                    _grabbing = false;
                    _scaleGrabDistance = Mathf.Max(0.05f, distance);
                    _scaleGrab = _stage.localScale;
                }
                else
                {
                    float ratio = distance / _scaleGrabDistance;
                    float next = Mathf.Clamp(_scaleGrab.x * ratio, MinScale, MaxScale);
                    _currentScale = next;
                    _stage.localScale = Vector3.one * next;
                    _stage.position = (left.Position + right.Position) * 0.5f;
                }

                return;
            }

            _scaling = false;

            if (leftGrab || rightGrab)
            {
                Vector3 tip = leftGrab ? left.Position : right.Position;
                if (!_grabbing)
                {
                    _grabbing = true;
                    _grabOffset = _stage.position - tip;
                }
                else
                {
                    _stage.position = tip + _grabOffset;
                }

                return;
            }

            _grabbing = false;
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
