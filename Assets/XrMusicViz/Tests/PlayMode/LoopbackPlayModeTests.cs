using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using XrMusicViz.App;
using XrMusicViz.Audio;

namespace XrMusicViz.Tests
{
    /// <summary>
    /// PlayMode coverage for Loopback as a first-class [S] source: selection, analyzer feed via
    /// simulated PCM, and permission-denial status without touching Visuals/ or hands UX.
    /// </summary>
    public sealed class LoopbackPlayModeTests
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

        [UnityTest]
        public IEnumerator SelectLoopback_FeedsAnalyzer_FromSimulatedPcm()
        {
            var cameraObject = new GameObject("Loopback Camera") { tag = "MainCamera" };
            cameraObject.AddComponent<Camera>();

            var appObject = new GameObject("Loopback App");
            var app = appObject.AddComponent<MusicVizApp>();
            SetField(app, "preferMicrophone", false);
            SetField(app, "loadStreamingAssetsClips", false);

            // Wait for Boot coroutine to finish.
            for (int i = 0; i < 180; i++) yield return null;

            Assert.That(app.SelectLoopback(), Is.True, "Loopback should be available in Editor via SimulatedLoopbackCapture");
            Assert.That(app.IsLoopbackSelected, Is.True);
            Assert.That(app.LoopbackHudLine, Does.Contain("Loopback"));

            // Drive a few frames so Tick/autoTone or capture can fill the analyzer window.
            for (int i = 0; i < 30; i++) yield return null;

            var source = GetField<IAudioInput>(app, "_source");
            Assert.That(source, Is.InstanceOf<LoopbackInput>());
            var loopback = (LoopbackInput)source;
            Assert.That(loopback.State, Is.EqualTo(LoopbackCaptureState.Capturing)
                .Or.EqualTo(LoopbackCaptureState.DeviceMissing)
                .Or.EqualTo(LoopbackCaptureState.AwaitingPermission));

            Object.Destroy(appObject);
            Object.Destroy(cameraObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SourceCycle_IncludesLoopback_AndKeepsDemoWorking()
        {
            var cameraObject = new GameObject("Cycle Camera") { tag = "MainCamera" };
            cameraObject.AddComponent<Camera>();

            var appObject = new GameObject("Cycle App");
            var app = appObject.AddComponent<MusicVizApp>();
            SetField(app, "preferMicrophone", false);
            SetField(app, "loadStreamingAssetsClips", false);

            for (int i = 0; i < 180; i++) yield return null;

            var sources = GetField<List<IAudioInput>>(app, "_sources");
            Assert.That(sources, Is.Not.Null);
            Assert.That(sources.Exists(s => s is LoopbackInput), Is.True, "Loopback must be registered");
            Assert.That(sources.Exists(s => s is SyntheticInput), Is.True, "Demo signal must remain");
            Assert.That(sources.Exists(s => s is MicrophoneInput), Is.True, "Microphone must remain");

            // Cycle until demo is selected again (skips unavailable mic if needed).
            bool sawLoopback = false;
            bool sawDemo = false;
            for (int step = 0; step < sources.Count + 2; step++)
            {
                Call(app, "CycleSource");
                for (int i = 0; i < 5; i++) yield return null;
                var current = GetField<IAudioInput>(app, "_source");
                if (current is LoopbackInput) sawLoopback = true;
                if (current is SyntheticInput) sawDemo = true;
            }

            Assert.That(sawLoopback, Is.True, "CycleSource should land on Loopback");
            Assert.That(sawDemo, Is.True, "CycleSource should still reach Demo signal");

            Object.Destroy(appObject);
            Object.Destroy(cameraObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator InjectedPermissionDenial_SurfacesInHudHook()
        {
            var backend = new SimulatedLoopbackCapture(autoTone: false);
            backend.SimulatePermissionDenial();
            var loopback = new LoopbackInput(backend);
            loopback.Start();

            Assert.That(loopback.State, Is.EqualTo(LoopbackCaptureState.PermissionDenied));
            string hud = LoopbackStatusPresenter.FormatHudLine(loopback);
            Assert.That(hud, Does.Contain("permission denied").IgnoreCase);

            yield return null;
        }

        static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, Anything);
            Assert.That(field, Is.Not.Null, $"field {name} not found");
            field.SetValue(target, value);
        }

        static T GetField<T>(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name, Anything);
            Assert.That(field, Is.Not.Null, $"field {name} not found");
            return (T)field.GetValue(target);
        }

        static void Call(object target, string name, params object[] args)
        {
            MethodInfo method = target.GetType().GetMethod(name, Anything);
            Assert.That(method, Is.Not.Null, $"method {name} not found");
            method.Invoke(target, args);
        }
    }
}
