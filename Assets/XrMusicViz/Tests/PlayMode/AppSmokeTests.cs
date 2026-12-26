using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.Management;
using XrMusicViz.App;
using XrMusicViz.Core;
using XrMusicViz.Audio;
using XrMusicViz.Visuals;

namespace XrMusicViz.Tests
{
    /// <summary>
    /// Runs the real MusicVizApp for a few seconds on the synth and exercises every visual,
    /// palette and background. Unity fails the test on any unexpected error or exception log.
    /// </summary>
    public sealed class AppSmokeTests
    {
        const BindingFlags Anything = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // The app saves what the listener chose; a test must neither read nor overwrite that.
        bool _savedDisabled;

        [SetUp]
        public void KeepSavedChoicesOut()
        {
            _savedDisabled = UserSettings.Disabled;
            UserSettings.Disabled = true;
        }

        [TearDown]
        public void PutSavedChoicesBack() => UserSettings.Disabled = _savedDisabled;

        [UnityTest, Order(1)]
        public IEnumerator App_RunsOnSynth_AndCyclesVisualsPalettesAndBackgrounds()
        {
            var cameraObject = new GameObject("Smoke Camera") { tag = "MainCamera" };
            cameraObject.AddComponent<Camera>();

            var appObject = new GameObject("Smoke App");
            var app = appObject.AddComponent<MusicVizApp>();

            yield return null;   // Start runs before the first Update
            for (int i = 0; i < 120; i++) yield return null;

            Assert.That(GameObject.Find("Stage"), Is.Not.Null, "stage was not built");
            Assert.That(GameObject.Find("Phosphor Chandelier"), Is.Not.Null, "first visual was not built");

            var synth = (ArcaneSynthInput)GetField(app, "_source");
            Assert.That(synth.IsRunning && synth.BeatEnabled, Is.True);
            Assert.That(Call(app, "BuiltInSourceKey"), Is.EqualTo("synth"));
            Call(app, "PlayPause");
            Assert.That(synth.BeatEnabled, Is.False);
            Call(app, "PlayPause");
            Assert.That(synth.BeatEnabled, Is.True);
            object silent = Call(app, "StartupIndex", "silent");
            Assert.That(Call(app, "StartupIndex", "test"), Is.EqualTo(silent), "legacy silent choice");
            Call(app, "ChooseSource", silent);
            Assert.That(synth.IsRunning, Is.False);
            Assert.That(GetField(app, "_source"), Is.TypeOf<SyntheticInput>());
            Assert.That(Call(app, "BuiltInSourceKey"), Is.EqualTo("silent"));
            Assert.That(Call(app, "StartupIndex", Call(app, "BuiltInSourceKey")), Is.EqualTo(GetField(app, "_sourceIndex")));
            object audible = Call(app, "StartupIndex", "synth");
            Assert.That(Call(app, "StartupIndex", "track:missing"), Is.EqualTo(audible));
            Call(app, "ChooseSource", audible);
            Assert.That(GetField(app, "_source"), Is.SameAs(synth));
            Assert.That(synth.IsRunning, Is.True);

            // The test host may or may not start an XR loader, so judge against the surface the app chose.
            var surface = (DevicePresentation.Surface)GetField(app, "_surface");
            bool immersive = surface == DevicePresentation.Surface.Immersive;
            Transform worldHud = appObject.transform.Find("WorldSpaceHud");
            Assert.That(worldHud, Is.Not.Null, "world HUD was not built");
            Assert.That(worldHud.gameObject.activeSelf, Is.EqualTo(immersive),
                "the headset panel shows on a headset only; screens use the on-screen controls");
            Assert.That(GameObject.Find("Screen UI") != null, Is.EqualTo(DevicePresentation.OnScreenHudIsPrimary(surface)),
                "the on-screen controls are built on screens and left out on a headset");
            Transform room = appObject.transform.Find("VR Room Cue");   // Find on a transform also sees inactive objects
            Assert.That(room, Is.Not.Null, "VR room cue was not built");
            Assert.That(room.gameObject.activeSelf, Is.EqualTo(BackgroundMode(app) != "Passthrough"),
                "the floor shows whenever the backdrop is virtual and hides over passthrough");

            Call(app, "ActivateVisual", 1);
            for (int i = 0; i < 60; i++) yield return null;
            Assert.That(GameObject.Find("Multi-Ring Spectrum"), Is.Not.Null, "second visual was not built");

            Call(app, "CyclePalette");
            // Where the backdrop starts depends on the surface, so toggle until it reaches Synthwave.
            for (int i = 0; i < 8 && BackgroundMode(app) != "Synthwave"; i++) Call(app, "ToggleBackground");
            for (int i = 0; i < 60; i++) yield return null;
            Assert.That(BackgroundMode(app), Is.EqualTo("Synthwave"), "the backdrop toggle never reached Synthwave");
            Assert.That(GameObject.Find("Synthwave Backdrop"), Is.Not.Null, "the synthwave scenery was not built");

            // Exercise a richer FX visual mid-catalog, then return to a legacy visual.
            Call(app, "ActivateVisual", 15); // Bloom Nova
            for (int i = 0; i < 60; i++) yield return null;
            Assert.That(GameObject.Find("Bloom Nova"), Is.Not.Null, "bloom nova visual was not built");

            VisualBase[] catalog = VisualCatalog.CreateAll();
            for (int i = 0; i < catalog.Length; i++)
            {
                Call(app, "ActivateVisual", i);
                yield return null;
            }

            int chroma = System.Array.FindIndex(catalog, v => v.Name == "Chroma Flower");
            Call(app, "ActivateVisual", chroma);
            yield return null;
            Assert.That(GameObject.Find("Chroma Flower"), Is.Not.Null, "expansion visual was not built");

            Call(app, "ActivateVisual", 0);
            for (int i = 0; i < 30; i++) yield return null;
            Assert.That(GameObject.Find("Crown Bars"), Is.Not.Null, "visual switch back failed");

            Object.Destroy(appObject);
            Object.Destroy(cameraObject);
            yield return null;
        }

        /// <summary>
        /// The test host starts the project's XR loader, so the app boots as a headset app and the test above never
        /// reaches the path a desktop or phone player takes. This one stops the loader first. It runs second and does
        /// not start the loader again, so it cannot disturb the headset run.
        /// </summary>
        [UnityTest, Order(2)]
        public IEnumerator App_OnAFlatScreen_BuildsTheOnScreenControlsAndLeavesOutTheHeadsetPanel()
        {
            XRManagerSettings xr = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
            if (xr != null && xr.activeLoader != null)
            {
                xr.StopSubsystems();
                xr.DeinitializeLoader();
                yield return null;
            }

            var cameraObject = new GameObject("Flat Camera") { tag = "MainCamera" };
            cameraObject.AddComponent<Camera>();
            var appObject = new GameObject("Flat App");
            var app = appObject.AddComponent<MusicVizApp>();

            yield return null;
            for (int i = 0; i < 120; i++) yield return null;

            Assert.That((DevicePresentation.Surface)GetField(app, "_surface"), Is.EqualTo(DevicePresentation.Surface.Flat),
                "no XR loader should be running");
            Transform worldHud = appObject.transform.Find("WorldSpaceHud");
            Assert.That(worldHud == null || !worldHud.gameObject.activeSelf, "a flat screen has no headset panel");
            Assert.That(GameObject.Find("Screen UI"), Is.Not.Null, "on-screen controls were not built");
            Assert.That(BackgroundMode(app), Is.EqualTo("Gradient"), "a flat screen starts on the gradient sky");
            Assert.That(cameraObject.transform.position.magnitude, Is.GreaterThan(0.5f), "the camera should be pulled back to frame the scene");

            Call(app, "ActivateVisual", 1);
            for (int i = 0; i < 30; i++) yield return null;
            Assert.That(GameObject.Find("Multi-Ring Spectrum"), Is.Not.Null, "second visual was not built");

            Object.Destroy(appObject);
            Object.Destroy(cameraObject);
            yield return null;
        }

        static object GetField(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name, Anything);
            Assert.That(field, Is.Not.Null, $"field {name} not found");
            return field.GetValue(target);
        }

        static string BackgroundMode(object app)
        {
            object background = GetField(app, "_background");
            PropertyInfo mode = background.GetType().GetProperty("Mode", Anything);
            Assert.That(mode, Is.Not.Null, "BackgroundController.Mode not found");
            return mode.GetValue(background).ToString();
        }

        static object Call(object target, string name, params object[] args)
        {
            MethodInfo method = target.GetType().GetMethod(name, Anything);
            Assert.That(method, Is.Not.Null, $"method {name} not found");
            return method.Invoke(target, args);
        }
    }
}
