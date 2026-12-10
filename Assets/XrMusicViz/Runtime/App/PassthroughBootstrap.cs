using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;

namespace XrMusicViz.App
{
    /// <summary>
    /// Ensures Immersive (OpenXR / Meta) scenes can show passthrough and use floor-origin 6DoF.
    /// Meta's OpenXR Camera feature creates a Passthrough composition layer when ARCameraManager is enabled
    /// and the camera clears with alpha 0. In Meta XR Simulator the synthetic environment stands in for MR.
    /// </summary>
    public sealed class PassthroughBootstrap : MonoBehaviour
    {
        ARCameraManager _cameraManager;

        public bool PassthroughActive => _cameraManager != null && _cameraManager.enabled;

        public void ConfigureForImmersive()
        {
            EnsureArSession();
            EnsureCameraManager();
            TrySetFloorTrackingOrigin();
            SetPassthroughEnabled(true);
            Debug.Log("XR Music Viz: passthrough bootstrap ready (ARCameraManager + floor tracking origin).");
        }

        /// <summary>Phone AR: ARKit / ARCore camera feed behind the chandelier.</summary>
        public void ConfigureForAugmented()
        {
            EnsureArSession();
            EnsureArInput();
            EnsureCameraManager();
            EnsureCameraBackground();
            SetPassthroughEnabled(true);
            Debug.Log("XR Music Viz: AR camera background ready (ARKit / ARCore).");
        }

        public void SetPassthroughEnabled(bool enabled)
        {
            if (_cameraManager == null) EnsureCameraManager();
            if (_cameraManager != null) _cameraManager.enabled = enabled;

            Camera cam = Camera.main;
            if (cam == null) return;

            // Phone AR draws the camera image through ARCameraBackground. With only the manager off it would
            // keep showing the last frame behind a virtual backdrop. (Headsets have no such component.)
            ARCameraBackground background = cam.GetComponent<ARCameraBackground>();
            if (background != null) background.enabled = enabled;

            cam.clearFlags = CameraClearFlags.SolidColor;
            if (enabled)
            {
                Color c = cam.backgroundColor;
                c.a = 0f;
                cam.backgroundColor = c;
            }
        }

        static void EnsureArSession()
        {
            if (FindFirstObjectByType<ARSession>() != null) return;
            var go = new GameObject("AR Session");
            go.AddComponent<ARSession>();
        }

        /// <summary>Starts the input subsystem that reports the phone's pose; without it the AR camera never moves.</summary>
        static void EnsureArInput()
        {
            if (FindFirstObjectByType<ARInputManager>() != null) return;
            new GameObject("AR Input Manager").AddComponent<ARInputManager>();
        }

        void EnsureCameraManager()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            _cameraManager = cam.GetComponent<ARCameraManager>();
            if (_cameraManager == null)
            {
                _cameraManager = cam.gameObject.AddComponent<ARCameraManager>();
            }
        }

        static void EnsureCameraBackground()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            if (cam.GetComponent<ARCameraBackground>() == null)
            {
                cam.gameObject.AddComponent<ARCameraBackground>();
            }
        }

        static void TrySetFloorTrackingOrigin()
        {
            var subsystems = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            foreach (XRInputSubsystem subsystem in subsystems)
            {
                if (subsystem == null || !subsystem.running) continue;
                if (subsystem.GetTrackingOriginMode() == TrackingOriginModeFlags.Floor) continue;
                if (subsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor))
                {
                    Debug.Log("XR Music Viz: tracking origin set to Floor.");
                }
                else
                {
                    Debug.LogWarning("XR Music Viz: could not set Floor tracking origin on active XRInputSubsystem.");
                }
            }
        }
    }
}
