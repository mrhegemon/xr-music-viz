using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using XrMusicViz.App;

namespace XrMusicViz.Tests
{
    /// <summary>
    /// Runs the real MusicVizApp for a few seconds on the demo signal and exercises every visual,
    /// palette and background. Unity fails the test on any unexpected error or exception log.
    /// </summary>
    public sealed class AppSmokeTests
    {
        const BindingFlags Anything = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        [UnityTest]
        public IEnumerator App_RunsOnDemoSignal_AndCyclesVisualsPalettesAndBackgrounds()
        {
            var cameraObject = new GameObject("Smoke Camera") { tag = "MainCamera" };
            cameraObject.AddComponent<Camera>();

            var appObject = new GameObject("Smoke App");
            var app = appObject.AddComponent<MusicVizApp>();
            SetField(app, "preferMicrophone", false);                              // no mic prompt in CI
            SetField(app, "backgroundMaterial", new Material(Shader.Find("Unlit/Texture")));

            yield return null;   // Start runs before the first Update
            for (int i = 0; i < 120; i++) yield return null;

            Assert.That(GameObject.Find("Stage"), Is.Not.Null, "stage was not built");
            Assert.That(GameObject.Find("Crown Bars"), Is.Not.Null, "first visual was not built");

            Call(app, "ActivateVisual", 1);
            for (int i = 0; i < 60; i++) yield return null;
            Assert.That(GameObject.Find("Multi-Ring Spectrum"), Is.Not.Null, "second visual was not built");

            Call(app, "CyclePalette");
            Call(app, "ToggleBackground");
            for (int i = 0; i < 60; i++) yield return null;
            Assert.That(GameObject.Find("Background Dome"), Is.Not.Null, "gradient dome was not built");

            // Exercise a richer FX visual mid-catalog, then return to the default chandelier.
            Call(app, "ActivateVisual", 15); // Bloom Nova
            for (int i = 0; i < 60; i++) yield return null;
            Assert.That(GameObject.Find("Bloom Nova"), Is.Not.Null, "bloom nova visual was not built");

            Call(app, "ActivateVisual", 0);
            for (int i = 0; i < 60; i++) yield return null;
            Assert.That(GameObject.Find("Crown Bars"), Is.Not.Null, "visual switch back failed");

            Object.Destroy(appObject);
            Object.Destroy(cameraObject);
            yield return null;
        }

        static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, Anything);
            Assert.That(field, Is.Not.Null, $"field {name} not found");
            field.SetValue(target, value);
        }

        static void Call(object target, string name, params object[] args)
        {
            MethodInfo method = target.GetType().GetMethod(name, Anything);
            Assert.That(method, Is.Not.Null, $"method {name} not found");
            method.Invoke(target, args);
        }
    }
}
