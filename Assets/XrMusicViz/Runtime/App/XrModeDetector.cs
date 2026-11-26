using UnityEngine.XR.Management;

namespace XrMusicViz.App
{
    public enum XrMode
    {
        /// <summary>No XR loader is active (editor, desktop, or XR not configured).</summary>
        Flat,

        /// <summary>OpenXR loader active (Quest and other OpenXR headsets): head-locked, immersive.</summary>
        Immersive,

        /// <summary>ARKit or ARCore loader active (iPhone, Android phones): camera passthrough AR.</summary>
        Augmented
    }

    public static class XrModeDetector
    {
        /// <summary>
        /// Chooses a mode from the active XR loader. Requires XR Plug-in Management to be configured
        /// (see README). Loader type names are compared as strings so this compiles without the AR packages.
        /// </summary>
        public static XrMode Detect()
        {
            var loader = XRGeneralSettings.Instance?.Manager?.activeLoader;
            if (loader == null) return XrMode.Flat;

            string name = loader.GetType().Name;
            if (name == "ARCoreLoader" || name == "ARKitLoader") return XrMode.Augmented;
            return XrMode.Immersive;
        }
    }
}
