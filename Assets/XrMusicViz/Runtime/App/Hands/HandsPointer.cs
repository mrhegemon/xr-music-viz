using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

namespace XrMusicViz.App.Hands
{
    /// <summary>
    /// Prefer the tracked index finger on each side independently. A running hands subsystem
    /// can coexist with a live controller, or keep running while both hands are out of view.
    /// </summary>
    public sealed class HandsPointer
    {
        public struct TipState
        {
            public bool Tracked;
            /// <summary>First real sample after acquisition, a device change or a pose discontinuity.</summary>
            public bool Reacquired;
            /// <summary>Tracking interrupted a held pinch. This is not a deliberate release.</summary>
            public bool PinchCanceled;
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
        readonly List<InputDevice> _devices = new List<InputDevice>(4);
        readonly PointerFilter _leftFilter = new PointerFilter();
        readonly PointerFilter _rightFilter = new PointerFilter();
        XRHandSubsystem _hands;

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
            Camera cam = Camera.main;
            Transform head = cam != null ? cam.transform : null;
            Vector3? eye = head != null ? head.position : (Vector3?)null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_virtualOverride)
            {
                HandsSubsystemActive = _virtualLeft.IsHand || _virtualRight.IsHand;
                Left = _leftFilter.Step(new PointerSample { Tip = _virtualLeft }, safeDt, eye, scripted: true);
                Right = _rightFilter.Step(new PointerSample { Tip = _virtualRight }, safeDt, eye, scripted: true);
                return;
            }
#endif
            EnsureHandsSubsystem();
            HandsSubsystemActive = _hands != null && _hands.running;
            Left = _leftFilter.Step(SampleSide(Handedness.Left, head), safeDt, eye);
            Right = _rightFilter.Step(SampleSide(Handedness.Right, head), safeDt, eye);
        }

        void EnsureHandsSubsystem()
        {
            if (_hands != null && _hands.running) return;
            _handSubsystems.Clear();
            SubsystemManager.GetSubsystems(_handSubsystems);
            _hands = null;
            foreach (var subsystem in _handSubsystems)
            {
                if (subsystem == null || !subsystem.running) continue;
                _hands = subsystem;
                break;
            }
        }

        PointerSample SampleSide(Handedness side, Transform head)
        {
            bool left = side == Handedness.Left;
            if (HandsSubsystemActive)
            {
                XRHand hand = left ? _hands.leftHand : _hands.rightHand;
                if (hand.isTracked && hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose index))
                    return SampleHand(hand, index.position, left, head);
            }

            // A hand-tracking device and a controller can share a node. Query all devices
            // so that a stale hand pose cannot mask a tracked physical controller.
            _devices.Clear();
            InputDevices.GetDevicesAtXRNode(left ? XRNode.LeftHand : XRNode.RightHand, _devices);
            foreach (var device in _devices)
            {
                if (TryController(device, out PointerSample controller)) return controller;
            }
            return default;
        }

        static PointerSample SampleHand(XRHand hand, Vector3 index, bool left, Transform head)
        {
            var sample = new PointerSample();
            ref TipState tip = ref sample.Tip;
            tip.IsHand = true;
            tip.Tracked = true;
            tip.Position = index;
            tip.PalmPosition = index;
            if (hand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose palm))
            {
                tip.PalmPosition = palm.position;
                // A missing palm leaves a zero normal, which cannot summon the panel.
                tip.PalmNormal = -(palm.rotation * Vector3.up);
            }

            if (hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumb))
                sample.SetFingerDistance(Vector3.Distance(index, thumb.position));

            MetaAimHand aim = left ? MetaAimHand.left : MetaAimHand.right;
            if (aim != null && aim.added && aim.isTracked.isPressed)
            {
                MetaAimFlags flags = (MetaAimFlags)aim.aimFlags.ReadValue();
                if ((flags & MetaAimFlags.Valid) != 0)
                {
                    tip.AimValid = true;
                    sample.MetaAim = true;
                    tip.AimOrigin = aim.devicePosition.ReadValue();
                    tip.AimDirection = aim.deviceRotation.ReadValue() * Vector3.forward;
                    sample.AddMetaPinch(aim.pinchStrengthIndex.ReadValue(), (flags & MetaAimFlags.IndexPinching) != 0);
                    // Never interpret the headset's menu gesture as a click or flick.
                    if ((flags & (MetaAimFlags.MenuPressed | MetaAimFlags.SystemGesture)) != 0)
                        sample.HasPinch = false;
                }
            }

            if (!tip.AimValid && head != null && hand.GetJoint(XRHandJointID.IndexProximal).TryGetPose(out Pose knuckle))
            {
                Vector3 flatRight = Vector3.ProjectOnPlane(head.right, Vector3.up).normalized;
                Vector3 shoulder = head.position + Vector3.down * 0.18f + flatRight * (left ? -0.16f : 0.16f);
                Vector3 dir = knuckle.position - shoulder;
                tip.AimValid = dir.sqrMagnitude > 1e-4f;
                tip.AimOrigin = knuckle.position;
                tip.AimDirection = dir.normalized;
            }
            return sample;
        }

        static bool TryController(InputDevice device, out PointerSample sample)
        {
            sample = default;
            if (!device.isValid) return false;
            var role = device.characteristics;
            if ((role & InputDeviceCharacteristics.Controller) == 0 ||
                (role & InputDeviceCharacteristics.HandTracking) != 0) return false;
            if (device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked) return false;
            const InputTrackingState pose = InputTrackingState.Position | InputTrackingState.Rotation;
            if (device.TryGetFeatureValue(CommonUsages.trackingState, out InputTrackingState state) &&
                (state & pose) != pose) return false;
            if (!device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 pos) ||
                !device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rot)) return false;

            ref TipState tip = ref sample.Tip;
            tip.Tracked = true;
            tip.Position = pos + rot * new Vector3(0f, 0f, 0.06f);
            tip.PalmPosition = pos;
            tip.PalmNormal = rot * Vector3.up;
            tip.AimValid = true;
            tip.AimOrigin = pos;
            tip.AimDirection = rot * Vector3.forward;
            device.TryGetFeatureValue(CommonUsages.primary2DAxis, out tip.Thumbstick);

            bool hasGrip = device.TryGetFeatureValue(CommonUsages.grip, out float grip);
            bool hasTrigger = device.TryGetFeatureValue(CommonUsages.trigger, out float trigger);
            bool hasGripButton = device.TryGetFeatureValue(CommonUsages.gripButton, out bool gripButton);
            bool hasTriggerButton = device.TryGetFeatureValue(CommonUsages.triggerButton, out bool triggerButton);
            if (hasGrip || hasTrigger || hasGripButton || hasTriggerButton)
                sample.SetControllerPress(Mathf.Max(grip, trigger), gripButton || triggerButton);
            return true;
        }
    }
}
