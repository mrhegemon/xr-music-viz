using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

namespace XrMusicViz.App.Hands
{
    /// <summary>
    /// Tracks left/right interaction tips, pinch/grip state and a far-pointing aim ray from XR Hands
    /// while the hand subsystem is running, otherwise from controller poses and grip/trigger
    /// input; both hands switch together. Feeds the world HUD (poke and point-and-pinch),
    /// chandelier grab and the creature hand points.
    /// </summary>
    public sealed class HandsPointer
    {
        public struct TipState
        {
            public bool Tracked;
            public Vector3 Position;
            public bool Pinching;
            public float PinchStrength;
            public bool IsHand;
            /// <summary>Far-pointing ray (Meta aim pose, shoulder-to-knuckle fallback, or controller forward).</summary>
            public bool AimValid;
            public Vector3 AimOrigin;
            public Vector3 AimDirection;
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

        public void Tick()
        {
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

            if (!hand.isTracked) return;

            XRHandJoint index = hand.GetJoint(XRHandJointID.IndexTip);
            XRHandJoint thumb = hand.GetJoint(XRHandJointID.ThumbTip);
            if (!index.TryGetPose(out Pose indexPose)) return;

            tip.Tracked = true;
            tip.Position = indexPose.position;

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

            InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            if (!device.isValid) return;
            if (!device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 pos)) return;
            if (!device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rot)) return;

            // Tip slightly forward of the controller for poke / grab.
            tip.Tracked = true;
            tip.Position = pos + rot * new Vector3(0f, 0f, 0.06f);
            tip.AimValid = true;
            tip.AimOrigin = pos;
            tip.AimDirection = rot * Vector3.forward;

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
