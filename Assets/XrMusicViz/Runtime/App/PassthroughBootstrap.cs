using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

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
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        bool _loggedCameraFrame;
        int _cameraFrames;
#endif

        public bool PassthroughActive => _cameraManager != null && _cameraManager.enabled;

        public void ConfigureForImmersive()
        {
            EnsureArSession();
            EnsureCameraManager();
            TrySetFloorTrackingOrigin();
            EnsurePlaneManager();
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
            EnsurePlaneManager();
            PrepareAugmentedCamera();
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
            // ARCameraBackground owns the color buffer. A SolidColor clear on top of it
            // replaces the camera picture with black while tracking still runs.
            ARCameraBackground background = cam.GetComponent<ARCameraBackground>();
            if (background != null)
            {
                background.enabled = enabled;
                cam.allowMSAA = false;
                cam.allowHDR = false;
                cam.clearFlags = CameraClearFlags.Depth;
                return;
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            if (enabled)
            {
                Color c = cam.backgroundColor;
                c.a = 0f;
                cam.backgroundColor = c;
            }
        }

        void PrepareAugmentedCamera()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            cam.allowMSAA = false;
            cam.allowHDR = false;
            cam.clearFlags = CameraClearFlags.Depth;
            QualitySettings.antiAliasing = 0;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_cameraManager != null)
            {
                _cameraManager.frameReceived -= OnCameraFrame;
                _cameraManager.frameReceived += OnCameraFrame;
            }
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        void OnCameraFrame(ARCameraFrameEventArgs args)
        {
            if (_loggedCameraFrame) return;
            int width = 0;
            int height = 0;
            if (args.textures != null)
            {
                for (int i = 0; i < args.textures.Count; i++)
                {
                    Texture texture = args.textures[i];
                    if (texture == null || texture.width <= 0) continue;
                    width = texture.width;
                    height = texture.height;
                    break;
                }
            }

            if (width <= 0) return;
            _cameraFrames++;

            ARCameraBackground background = Camera.main != null
                ? Camera.main.GetComponent<ARCameraBackground>()
                : null;
            string shader = "none";
            if (background != null && background.material != null && background.material.shader != null)
            {
                shader = background.material.shader.name;
            }

            bool rendering = background != null && background.backgroundRenderingEnabled;
            if (!rendering && shader == "none" && _cameraFrames < 30) return;

            _loggedCameraFrame = true;
            Debug.Log(
                "XR Music Viz: AR camera frame " + width + "x" + height
                + " shader=" + shader
                + " rendering=" + rendering);
            if (rendering && shader != "none")
            {
                Debug.Log("XR Music Viz: AR camera background visible");
            }
            else
            {
                Debug.LogWarning("XR Music Viz: AR camera frame arrived but the background is not rendering.");
            }

            if (_cameraManager != null) _cameraManager.frameReceived -= OnCameraFrame;
        }
#endif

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

        static void EnsurePlaneManager()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            ARPlaneManager planes = cam.GetComponent<ARPlaneManager>();
            if (planes == null) planes = cam.gameObject.AddComponent<ARPlaneManager>();
            planes.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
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
