using UnityEngine;
using UnityEngine.XR;

namespace XrMusicViz.App
{
    /// <summary>
    /// Rising-edge detection for one XR controller button, read through the XR input API
    /// (InputDevices and CommonUsages). This avoids depending on vendor-specific Input System layouts.
    /// </summary>
    public sealed class XrButton
    {
        readonly XRNode _hand;
        readonly InputFeatureUsage<bool> _usage;
        bool _wasPressed;

        /// <param name="hand">Which controller to read.</param>
        /// <param name="secondary">False for the primary button (A or X), true for the secondary button (B or Y).</param>
        public XrButton(XRNode hand, bool secondary)
        {
            _hand = hand;
            _usage = secondary ? CommonUsages.secondaryButton : CommonUsages.primaryButton;
        }

        /// <summary>True only on the frame the button goes down. Call once per frame.</summary>
        public bool WasPressedThisFrame()
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(_hand);
            bool pressed = device.isValid && device.TryGetFeatureValue(_usage, out bool value) && value;
            bool risingEdge = pressed && !_wasPressed;
            _wasPressed = pressed;
            return risingEdge;
        }
    }
}
