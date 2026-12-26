using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

namespace XrMusicViz.App.Hands
{
    /// <summary>
    /// Tracks left/right interaction tips, palm pose, velocity, pinch/grip state, thumbstick, and a
    /// far-pointing aim ray from XR Hands while the hand subsystem is running, otherwise from controller
    /// poses and grip/trigger input. Also supports a virtual pose override for simulator promo capture
    /// and automated tests.
    /// </summary>
    public sealed class HandsPointer
    {
        public struct TipState
        {
            public bool Tracked;
            public Vector3 Position;
            public Vector3 PalmPosition;
            public Vector3 PalmNormal;
            public bool PalmUpToHead;
            public Vector3 Velocity;
            public bool Pinching;
            public float PinchStrength;
            public bool IsHand;
            /// <summary>Far-pointing ray (Meta aim pose, shoulder-to-knuckle fallback, or controller forward).</summary>
            public bool AimValid;
            public Vector3 AimOrigin;
            public Vector3 AimDirection;
            public Vector2 Thumbstick;
        }

        public TipState Left;
        public TipState Right;
        public bool HandsSubsystemActive { get; private set; }

        readonly List<XRHandSubsystem> _handSubsystems = new List<XRHandSubsystem>();
        XRHandSubsystem _hands;

        const float PinchDistanceOn = 0.025f;
        const float PinchDistanceOff = 0.035f;
        const float GripThreshold = 0.55f;

        bool _leftPinchLatch;
        bool _rightPinchLatch;
        Vector3 _prevLeftPos;
        Vector3 _prevRightPos;
        bool _hadLeftPos;
        bool _hadRightPos;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool VirtualOverrideActive => _virtualOverride;
        bool _virtualOverride;
        TipState _virtualLeft;
        TipState _virtualRight;

        public void SetVirtualOverride(bool active, in TipState left, in TipState right)
        {
            _virtualOverride = active;
            _virtualLeft = left;
            _virtualRight = right;
        }

        public void ClearVirtualOverride()
        {
            _virtualOverride = false;
        }
#endif

        public void Tick(float dt = 1f / 72f)
        {
            float safeDt = Mathf.Max(1f / 240f, dt);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_virtualOverride)
            {
                HandsSubsystemActive = _virtualLeft.IsHand || _virtualRight.IsHand;
                Left = _virtualLeft;
                Right = _virtualRight;
                UpdateVelocity(ref Left, ref _prevLeftPos, ref _hadLeftPos, safeDt);
                UpdateVelocity(ref Right, ref _prevRightPos, ref _hadRightPos, safeDt);
                EvaluatePalmToHead(ref Left);
                EvaluatePalmToHead(ref Right);
                return;
            }
#endif

            EnsureHandsSubsystem();
            HandsSubsystemActive = _hands != null && _hands.running;

            if (HandsSubsystemActive)
            {
                SampleHand(Handedness.Left, ref Left, ref _leftPinchLatch);
                SampleHand(Handedness.Right, ref Right, ref _rightPinchLatch);
            }
            else
            {
                SampleController(XRNode.LeftHand, ref Left, ref _leftPinchLatch);
                SampleController(XRNode.RightHand, ref Right, ref _rightPinchLatch);
            }

            UpdateVelocity(ref Left, ref _prevLeftPos, ref _hadLeftPos, safeDt);
            UpdateVelocity(ref Right, ref _prevRightPos, ref _hadRightPos, safeDt);
            EvaluatePalmToHead(ref Left);
            EvaluatePalmToHead(ref Right);
        }

        static void UpdateVelocity(ref TipState tip, ref Vector3 prev, ref bool hadPrev, float dt)
        {
            if (!tip.Tracked)
            {
                tip.Velocity = Vector3.zero;
                hadPrev = false;
                return;
            }

            if (hadPrev)
            {
                Vector3 instant = (tip.Position - prev) / dt;
                // Exponential smoothing suppresses joint jitter while preserving snappy strikes/flicks.
                tip.Velocity = Vector3.Lerp(tip.Velocity, Vector3.ClampMagnitude(instant, 8f), 1f - Mathf.Exp(-dt * 22f));
            }
            else
            {
                tip.Velocity = Vector3.zero;
            }

            prev = tip.Position;
            hadPrev = true;
        }

        static void EvaluatePalmToHead(ref TipState tip)
        {
            tip.PalmUpToHead = false;
            if (!tip.Tracked) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 toEye = cam.transform.position - tip.PalmPosition;
            if (toEye.sqrMagnitude < 0.01f) return;
            float align = Vector3.Dot(tip.PalmNormal.normalized, toEye.normalized);
            tip.PalmUpToHead = align > 0.62f && !tip.Pinching;
        }

        void EnsureHandsSubsystem()
        {
            if (_hands != null && _hands.running) return;

            _handSubsystems.Clear();
            SubsystemManager.GetSubsystems(_handSubsystems);
            _hands = null;
            for (int i = 0; i < _handSubsystems.Count; i++)
            {
                if (_handSubsystems[i] != null && _handSubsystems[i].running)
                {
                    _hands = _handSubsystems[i];
                    break;
                }
            }

            if (_hands == null && _handSubsystems.Count > 0)
            {
                _hands = _handSubsystems[0];
            }
        }

        void SampleHand(Handedness handedness, ref TipState tip, ref bool pinchLatch)
        {
            XRHand hand = handedness == Handedness.Left ? _hands.leftHand : _hands.rightHand;
            tip.IsHand = true;
            tip.Tracked = false;
            tip.Pinching = false;
            tip.PinchStrength = 0f;
            tip.AimValid = false;
            tip.Thumbstick = Vector2.zero;

            if (!hand.isTracked) return;

            XRHandJoint index = hand.GetJoint(XRHandJointID.IndexTip);
            XRHandJoint thumb = hand.GetJoint(XRHandJointID.ThumbTip);
            if (!index.TryGetPose(out Pose indexPose)) return;

            tip.Tracked = true;
            tip.Position = indexPose.position;

            if (hand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose palmPose))
            {
                tip.PalmPosition = palmPose.position;
                // Unity XR Hands Palm joint has -up pointing out of the palm face.
                tip.PalmNormal = -(palmPose.rotation * Vector3.up);
            }
            else
            {
                tip.PalmPosition = indexPose.position;
                tip.PalmNormal = Vector3.up;
            }

            if (thumb.TryGetPose(out Pose thumbPose))
            {
                float distance = Vector3.Distance(indexPose.position, thumbPose.position);
                float strength = Mathf.Clamp01(1f - (distance / PinchDistanceOff));
                tip.PinchStrength = strength;
                if (pinchLatch)
                {
                    pinchLatch = distance < PinchDistanceOff;
                }
                else
                {
                    pinchLatch = distance < PinchDistanceOn;
                }

                tip.Pinching = pinchLatch;
            }

            TryMetaAimPinch(handedness, ref tip, ref pinchLatch);
            if (!tip.AimValid) FallbackAim(handedness, hand, ref tip);
        }

        static void FallbackAim(Handedness handedness, XRHand hand, ref TipState tip)
        {
            Camera cam = Camera.main;
            if (cam == null || !hand.GetJoint(XRHandJointID.IndexProximal).TryGetPose(out Pose knuckle)) return;
            Transform h = cam.transform;
            Vector3 flatRight = Vector3.ProjectOnPlane(h.right, Vector3.up).normalized;
            Vector3 shoulder = h.position + Vector3.down * 0.18f + flatRight * (handedness == Handedness.Left ? -0.16f : 0.16f);
            Vector3 dir = knuckle.position - shoulder;
            if (dir.sqrMagnitude < 1e-4f) return;
            tip.AimValid = true;
            tip.AimOrigin = knuckle.position;
            tip.AimDirection = dir.normalized;
        }

        static void TryMetaAimPinch(Handedness handedness, ref TipState tip, ref bool pinchLatch)
        {
            MetaAimHand aim = handedness == Handedness.Left ? MetaAimHand.left : MetaAimHand.right;
            if (aim == null || !aim.added) return;

            MetaAimFlags aimFlags = (MetaAimFlags)aim.aimFlags.ReadValue();
            if ((aimFlags & MetaAimFlags.Valid) != 0)
            {
                Quaternion r = aim.deviceRotation.ReadValue();
                tip.AimValid = true;
                tip.AimOrigin = aim.devicePosition.ReadValue();
                tip.AimDirection = r * Vector3.forward;
            }

            float indexPinch = aim.pinchStrengthIndex.ReadValue();
            if (indexPinch > tip.PinchStrength) tip.PinchStrength = indexPinch;

            MetaAimFlags flags = (MetaAimFlags)aim.aimFlags.ReadValue();
            bool metaPinch = (flags & MetaAimFlags.IndexPinching) != 0 || indexPinch >= 0.9f;
            if (metaPinch)
            {
                pinchLatch = true;
                tip.Pinching = true;
            }
        }

        void SampleController(XRNode node, ref TipState tip, ref bool pinchLatch)
        {
            tip.IsHand = false;
            tip.AimValid = false;
            tip.Tracked = false;
            tip.Pinching = false;
            tip.PinchStrength = 0f;
            tip.Thumbstick = Vector2.zero;

            InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            if (!device.isValid) return;
            if (!device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 pos)) return;
            if (!device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rot)) return;

            // Tip slightly forward of the controller for ergonomic poke / drum strike / grab.
            tip.Tracked = true;
            tip.Position = pos + rot * new Vector3(0f, 0f, 0.06f);
            tip.PalmPosition = pos;
            tip.PalmNormal = rot * Vector3.up;
            tip.AimValid = true;
            tip.AimOrigin = pos;
            tip.AimDirection = rot * Vector3.forward;

            if (device.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 axis))
            {
                tip.Thumbstick = axis;
            }

            float grip = 0f;
            float trigger = 0f;
            if (device.TryGetFeatureValue(CommonUsages.grip, out float g)) grip = g;
            if (device.TryGetFeatureValue(CommonUsages.trigger, out float t)) trigger = t;
            bool gripButton = device.TryGetFeatureValue(CommonUsages.gripButton, out bool gb) && gb;

            tip.PinchStrength = Mathf.Max(grip, trigger);
            bool pressed = gripButton || tip.PinchStrength >= GripThreshold;
            if (pinchLatch)
            {
                pinchLatch = tip.PinchStrength >= GripThreshold * 0.75f || gripButton;
            }
            else
            {
                pinchLatch = pressed;
            }

            tip.Pinching = pinchLatch;
        }
    }
}
