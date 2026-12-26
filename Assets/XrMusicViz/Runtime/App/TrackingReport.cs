#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.ARFoundation;

namespace XrMusicViz.App
{
    /// <summary>
    /// Logs when device tracking, plane tracking, or a 6DoF head pose actually starts.
    /// Stops after a short window so a stuck session does not spam logcat.
    /// </summary>
    public sealed class TrackingReport : MonoBehaviour
    {
        const float WatchSeconds = 25f;

        ARSessionState _lastState = (ARSessionState)(-1);
        bool _deviceTracking;
        bool _planeTracking;
        bool _sixDof;
        bool _rotationOnly;
        float _elapsed;

        void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            ReportSession();
            ReportPlanes();
            ReportHead();
            if (_elapsed >= WatchSeconds) enabled = false;
        }

        void ReportSession()
        {
            ARSessionState state = ARSession.state;
            if (state == _lastState) return;
            _lastState = state;
            Debug.Log("XR Music Viz: AR session state " + state);
            if (state != ARSessionState.SessionTracking || _deviceTracking) return;
            _deviceTracking = true;
            Debug.Log("XR Music Viz: device tracking started");
        }

        void ReportPlanes()
        {
            if (_planeTracking) return;
            ARPlaneManager planes = FindFirstObjectByType<ARPlaneManager>();
            if (planes == null || planes.trackables.count == 0) return;
            _planeTracking = true;
            Debug.Log("XR Music Viz: plane tracking started (" + planes.trackables.count + ")");
        }

        void ReportHead()
        {
            if (_sixDof) return;
            InputDevice head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!head.isValid) return;
            if (!head.TryGetFeatureValue(CommonUsages.trackingState, out InputTrackingState tracking)) return;

            bool position = (tracking & InputTrackingState.Position) != 0;
            bool rotation = (tracking & InputTrackingState.Rotation) != 0;
            if (position)
            {
                _sixDof = true;
                Vector3 at = Vector3.zero;
                head.TryGetFeatureValue(CommonUsages.devicePosition, out at);
                Debug.Log("XR Music Viz: 6DoF head tracking started at " + at.ToString("F3"));
                return;
            }

            if (rotation && !_rotationOnly)
            {
                _rotationOnly = true;
                Debug.Log("XR Music Viz: rotation-only head tracking");
            }
        }
    }
}
#endif
