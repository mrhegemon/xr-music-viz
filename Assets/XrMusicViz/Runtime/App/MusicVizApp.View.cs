using UnityEngine;
using UnityEngine.InputSystem;
using XrMusicViz.Core;
using XrMusicViz.Visuals;

namespace XrMusicViz.App
{
    /// <summary>
    /// Where the visual sits and how it is looked at. A headset keeps the stage overhead; phone AR hangs it
    /// in front of the camera; a flat screen keeps it still and orbits the camera around it.
    /// </summary>
    public sealed partial class MusicVizApp
    {
        static readonly Vector3 FlatPivot = new Vector3(0f, 1.6f, 0f);

        Transform _frame;          // holds the visual: centred on the stage and turned toward the viewer
        Vector3 _anchorEye;
        Vector3 _anchorForward = Vector3.forward;

        float _orbitYaw;
        float _orbitYawGoal;
        float _orbitPitch = 18f;
        float _orbitPitchGoal = 18f;
        float _orbitZoom = 1f;
        float _orbitZoomGoal = 1f;
        float _orbitRadius = 1.5f;
        float _orbitIdle;
        float _orbitSway;
        float _swayPhase;
        bool _pressOnScene;
        bool _touching;
        float _touchTravel;
        float _touchTime;
        float _pinchSpan;
        Vector2 _lastTouch;

        VisualFraming CurrentFraming() => _visual != null ? _visual.Framing : new VisualFraming(1.5f);

        static StagePose PoseFor(VisualFraming framing)
        {
            switch (framing.Placement)
            {
                case StagePlacement.Panel: return StageLayout.Panel(framing.Radius);
                case StagePlacement.Room: return StageLayout.Room();
                case StagePlacement.Ground: return StageLayout.Ground(framing.Radius, framing.LookUp);
                default: return StageLayout.Floating(framing.Radius, framing.LookUp);
            }
        }

        void PlaceStage()
        {
            Camera cam = Camera.main;
            if (cam == null || _stage == null) return;
            // The floor rings follow the stage's placement: every frame at the start, then on each recentre.
            if (_surface != DevicePresentation.Surface.Flat) _vrRoom.Recentre();
            if (_chandelier.Pinned) return;

            Vector3 forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();

            switch (_surface)
            {
                case DevicePresentation.Surface.Flat:
                    _stage.SetPositionAndRotation(FlatPivot, Quaternion.identity);
                    _background.Face(Vector3.forward);
                    break;
                case DevicePresentation.Surface.Augmented:
                    _anchorEye = cam.transform.position;
                    _anchorForward = forward;
                    PlaceInFront();
                    _background.Face(forward);
                    break;
                default:
                    PlaceOverhead(cam, forward);
                    _background.Face(forward);
                    break;
            }

            ApplyFraming();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        static bool CaptureLookUp => HasArg("-captureLookUp");
#else
        static bool CaptureLookUp => false;
#endif

        void PlaceOverhead(Camera cam, Vector3 forward)
        {
            if (overheadChandeliers)
            {
                // Above and slightly forward, so looking ahead still sees the lower part of it;
                // look up and walk around for the rest.
                if (CaptureLookUp)
                {
                    // Face-on for documentation captures (same geometry, camera-relative).
                    _stage.position = cam.transform.position
                        + cam.transform.forward * 1.7f
                        + cam.transform.up * 0.35f;
                    _stage.rotation = Quaternion.LookRotation(cam.transform.forward, cam.transform.up);
                    return;
                }

                _stage.position = cam.transform.position
                    + Vector3.up * chandelierHeight
                    + forward * chandelierForward;
            }
            else
            {
                _stage.position = cam.transform.position + forward * visualDistance;
            }

            _stage.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }

        void PlaceInFront()
        {
            StagePose pose = PoseFor(CurrentFraming());
            _stage.position = _anchorEye + _anchorForward * pose.Distance + Vector3.up * pose.Height;
            _stage.rotation = Quaternion.LookRotation(_anchorForward, Vector3.up);
        }

        /// <summary>Degrees the front of the visual tips toward the floor under an overhead stage.</summary>
        float OverheadTilt(VisualFraming framing)
        {
            // Sculptures hang upright overhead, as they always have. Flat pictures and scenes with a floor
            // would be seen edge-on or from underneath, so those are turned to face the viewer.
            if (framing.Placement != StagePlacement.Panel && framing.Placement != StagePlacement.Ground) return 0f;
            float elevation = overheadChandeliers && !CaptureLookUp
                ? Mathf.Atan2(chandelierHeight, chandelierForward) * Mathf.Rad2Deg
                : 0f;
            return framing.Placement == StagePlacement.Panel ? elevation : elevation - framing.LookUp;
        }

        /// <summary>Centres the visual on the stage and turns it for this kind of screen.</summary>
        void ApplyFraming()
        {
            if (_frame == null) return;
            VisualFraming framing = CurrentFraming();
            float tilt = 0f;
            if (_surface == DevicePresentation.Surface.Augmented) tilt = PoseFor(framing).Tilt;
            else if (_surface == DevicePresentation.Surface.Immersive) tilt = OverheadTilt(framing);

            Quaternion rotation = Quaternion.Euler(-tilt, 0f, 0f);
            _frame.localRotation = rotation;
            _frame.localPosition = -(rotation * new Vector3(0f, framing.CenterY, 0f));
        }

        /// <summary>Called after a new visual is built: it may want a different distance and angle.</summary>
        void FrameNewVisual()
        {
            if (_surface == DevicePresentation.Surface.Augmented && !_chandelier.Pinned) PlaceInFront();
            ApplyFraming();
            ResetOrbit();
        }

        void ResetOrbit()
        {
            _orbitYawGoal = 0f;
            _orbitPitchGoal = CurrentFraming().LookUp;
            _orbitZoomGoal = 1f;
            _orbitIdle = 0f;
        }

        /// <summary>Back to the starting view: the camera on flat screens, the stage elsewhere.</summary>
        void ResetView()
        {
            ResetOrbit();
            PlaceStage();
        }

        void UpdateFlatCamera(float dt)
        {
            Camera cam = Camera.main;
            if (cam == null || _stage == null) return;
            VisualFraming framing = CurrentFraming();

            float ease = 1f - Mathf.Exp(-dt * 5f);
            _orbitRadius = Mathf.Lerp(_orbitRadius, framing.FitRadius(cam.fieldOfView, cam.aspect), ease);
            _orbitYaw = Mathf.LerpAngle(_orbitYaw, _orbitYawGoal, ease);
            _orbitPitch = Mathf.Lerp(_orbitPitch, _orbitPitchGoal, ease);
            _orbitZoom = Mathf.Lerp(_orbitZoom, _orbitZoomGoal, ease);

            // A slow sway shows that the thing has depth. It stops while the viewer is moving it.
            _orbitIdle += dt;
            float sway = _orbitIdle > 6f ? (framing.Placement == StagePlacement.Panel ? 3f : 9f) : 0f;
            _orbitSway = Mathf.MoveTowards(_orbitSway, sway, dt * 3f);
            _swayPhase += dt * 0.17f;

            Quaternion look = Quaternion.Euler(-_orbitPitch, _orbitYaw + Mathf.Sin(_swayPhase) * _orbitSway, 0f);
            float distance = StageLayout.FitDistance(_orbitRadius, cam.fieldOfView, cam.aspect) * 1.06f * _orbitZoom;
            // Aiming a little low leaves the bottom of the screen to the controls.
            Vector3 target = _stage.position + Vector3.down * (_orbitRadius * 0.1f);
            cam.transform.SetPositionAndRotation(target - look * Vector3.forward * distance, look);

            float floor = Mathf.Min(_stage.position.y - Mathf.Max(1.2f, _orbitRadius * 1.15f), cam.transform.position.y - 0.7f);
            _background.SetFloor(floor);
            _vrRoom.Place(new Vector3(_stage.position.x, floor, _stage.position.z));
        }

        /// <summary>Mouse and touch: drag to orbit, scroll or pinch to zoom, tap to show or hide the controls.</summary>
        void TickPointers(float dt)
        {
            if (_ui == null) return;
            TickMouse();
            TickTouch(dt);
        }

        void TickMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 position = mouse.position.ReadValue();
            Vector2 delta = mouse.delta.ReadValue();
            bool left = mouse.leftButton.isPressed;
            bool right = mouse.rightButton.isPressed;
            if (delta.sqrMagnitude > 2f || left || right) _ui.NoteActivity();

            if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
            {
                _pressOnScene = !_ui.IsPointerOverUi(position);
                // A click outside an open sheet only closes it.
                if (_pressOnScene && _ui.CloseSheets()) _pressOnScene = false;
            }

            if (_surface != DevicePresentation.Surface.Flat) return;

            // Creature visuals use the left button as a pinch, so only the right button turns those.
            bool creatures = _visual != null && VisualCategories.Of(_visual.Name) == VisualCategories.Creatures;
            if (_pressOnScene && (right || (left && !creatures))) Orbit(delta);

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f && !_ui.IsPointerOverUi(position))
            {
                float notches = Mathf.Abs(scroll) > 20f ? scroll / 120f : scroll;
                Zoom(Mathf.Pow(0.9f, Mathf.Clamp(notches, -3f, 3f)));
            }
        }

        void TickTouch(float dt)
        {
            Touchscreen screen = Touchscreen.current;
            if (screen == null) return;

            int fingers = 0;
            Vector2 first = default;
            Vector2 second = default;
            foreach (var touch in screen.touches)
            {
                if (!touch.press.isPressed) continue;
                if (fingers == 0) first = touch.position.ReadValue();
                else if (fingers == 1) second = touch.position.ReadValue();
                fingers++;
            }

            if (fingers >= 2)
            {
                // A gesture that starts with two fingers belongs to the scene only if it starts on the scene.
                if (!_touching) _pressOnScene = !_ui.IsPointerOverUi(first);
                float span = Vector2.Distance(first, second);
                if (_pressOnScene && _pinchSpan > 1f && span > 1f && _surface == DevicePresentation.Surface.Flat) Zoom(_pinchSpan / span);
                _pinchSpan = span;
                _touchTravel = float.MaxValue;   // two fingers are never a tap
                _touching = true;
                _lastTouch = first;
                return;
            }

            _pinchSpan = 0f;
            if (fingers == 1)
            {
                if (!_touching)
                {
                    _touching = true;
                    _touchTravel = 0f;
                    _touchTime = 0f;
                    _lastTouch = first;
                    _pressOnScene = !_ui.IsPointerOverUi(first);
                    if (_pressOnScene && _ui.CloseSheets()) _pressOnScene = false;
                    if (!_pressOnScene) _ui.NoteActivity();
                    return;
                }

                Vector2 delta = first - _lastTouch;
                _lastTouch = first;
                // Once a second finger has been down, the one left is not a drag: lifting the first finger
                // would otherwise turn the gap between the two into a one-frame orbit.
                if (_touchTravel == float.MaxValue) return;
                _touchTime += dt;
                _touchTravel += delta.magnitude;
                bool creatures = _visual != null && VisualCategories.Of(_visual.Name) == VisualCategories.Creatures;
                if (_pressOnScene && !creatures && _surface == DevicePresentation.Surface.Flat) Orbit(delta);
                return;
            }

            if (!_touching) return;
            _touching = false;
            float slop = Mathf.Max(10f, Screen.dpi * 0.08f);
            if (_pressOnScene && _touchTravel < slop && _touchTime < 0.4f) _ui.ToggleHidden();
        }

        void Orbit(Vector2 delta)
        {
            if (delta.sqrMagnitude < 0.01f) return;
            float degrees = 200f / Mathf.Max(1, Screen.height);
            _orbitYawGoal += delta.x * degrees;
            _orbitPitchGoal = Mathf.Clamp(_orbitPitchGoal + delta.y * degrees, -55f, 65f);
            _orbitYaw = _orbitYawGoal;
            _orbitPitch = _orbitPitchGoal;
            _orbitIdle = 0f;
            _orbitSway = 0f;
        }

        void Zoom(float factor)
        {
            _orbitZoomGoal = Mathf.Clamp(_orbitZoomGoal * factor, 0.45f, 2.2f);
            _orbitIdle = 0f;
        }

        /// <summary>The mouse or a held finger, as a point on the plane through the visual that faces the camera.</summary>
        VisualHandPoint FromScreenPointer()
        {
            Camera cam = Camera.main;
            if (cam == null || _stage == null || _visualHolder == null) return default;

            Vector2 position;
            bool pressed;
            Touchscreen touch = Touchscreen.current;
            Mouse mouse = Mouse.current;
            if (touch != null && touch.primaryTouch.press.isPressed)
            {
                position = touch.primaryTouch.position.ReadValue();
                pressed = true;
            }
            else if (mouse != null)
            {
                position = mouse.position.ReadValue();
                pressed = mouse.leftButton.isPressed;
            }
            else
            {
                return default;
            }

            // (0,0) is what a mouse that has never moved reports.
            if (position == Vector2.zero || position.x < 0f || position.y < 0f || position.x > Screen.width || position.y > Screen.height) return default;
            if (_ui != null && _ui.IsPointerOverUi(position)) return default;
            // A press that began on the controls stays theirs, even once the finger slides off them.
            if (_ui != null && !_pressOnScene) pressed = false;

            Ray ray = cam.ScreenPointToRay(position);
            var plane = new Plane(-cam.transform.forward, _stage.position);
            if (!plane.Raycast(ray, out float enter)) return default;

            return new VisualHandPoint
            {
                Active = true,
                LocalPosition = _visualHolder.transform.InverseTransformPoint(ray.GetPoint(enter)),
                Pinching = pressed,
                Strength = pressed ? 1f : 0.35f,
                Direct = false
            };
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // --- Capture only ---

        /// <summary>Poses the current visual as a headset shows it to an eye at <paramref name="eye"/>.</summary>
        public Vector3 PoseForHeadsetCapture(Vector3 eye)
        {
            DevicePresentation.Surface real = _surface;
            _surface = DevicePresentation.Surface.Immersive;
            _stage.position = eye + Vector3.up * chandelierHeight + Vector3.forward * chandelierForward;
            _stage.rotation = Quaternion.identity;
            ApplyFraming();
            _surface = real;
            return _stage.position;
        }

        public void EndHeadsetCapture()
        {
            _stage.SetPositionAndRotation(FlatPivot, Quaternion.identity);
            ApplyFraming();
        }
#endif
    }
}
