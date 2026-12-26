#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace XrMusicViz.App
{
    /// <summary>
    /// "-uiSelfTest" on a development desktop player: drives the on-screen controls with a virtual mouse and
    /// keyboard, logs UI-SELFTEST lines and quits with 0 when every check passed. It proves that input
    /// reaches the controls in a built app, which calling the handlers directly would not.
    /// </summary>
    public sealed partial class MusicVizApp
    {
        Mouse _testMouse;
        Keyboard _testKeyboard;
        readonly List<string> _testFailures = new List<string>();
        int _testChecks;

        partial void StartSelfTest()
        {
            if (HasArg("-uiSelfTest")) StartCoroutine(RunSelfTest());
        }

        IEnumerator RunSelfTest()
        {
            // The player remembers the size its last run closed at, and captures leave odd ones behind.
            CaptureSize(out int width, out int height);
            Screen.SetResolution(width, height, FullScreenMode.Windowed);
            yield return new WaitForSecondsRealtime(2f);
            if (_ui == null)
            {
                Debug.LogError("UI-SELFTEST FAIL: no on-screen controls on this surface");
                Application.Quit(1);
                yield break;
            }

            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _testMouse = InputSystem.AddDevice<Mouse>("SelfTestMouse");
            _testKeyboard = InputSystem.AddDevice<Keyboard>("SelfTestKeyboard");
            ChooseVisual(0);

            yield return Click("next");
            Check(_visualIndex == 1, "next button steps forward, now " + _visualIndex);
            yield return Click("previous");
            Check(_visualIndex == 0, "previous button steps back, now " + _visualIndex);

            yield return Click("auto");
            Check(_autoCycle, "auto turns on");
            yield return Click("auto");
            Check(!_autoCycle, "auto turns off");
            yield return Click("help");
            Check(_ui.SheetOpen, "help opens");
            yield return Click("help-close");
            Check(!_ui.SheetOpen, "the help close button returns to the dock");

            yield return Click("chip");
            Check(_ui.BrowserOpen, "scene chip opens the browser");
            yield return Click("tile-3");
            Check(_visualIndex == 3 && !_ui.BrowserOpen, "browser tile picks scene 3 and closes, now " + _visualIndex);

            yield return Click("look");
            Check(_ui.SheetOpen, "look button opens its sheet");
            yield return Click("palette-2");
            Check(_paletteIndex == 2, "palette swatch picks palette 2, now " + _paletteIndex);
            float yawBefore = _orbitYawGoal;
            Vector2 scenePoint = FindScenePoint();
            string under = _ui.PickedAt(scenePoint);
            yield return ClickAt(scenePoint);
            Check(!_ui.SheetOpen && Mathf.Abs(_orbitYawGoal - yawBefore) < 0.5f,
                $"a click on the scene closes the sheet (under the click: '{under}', sheet open: {_ui.SheetOpen}, view turned {_orbitYawGoal - yawBefore:0.0})");

            Check(_source == _arcaneSynth && _arcaneSynth.BeatEnabled, "the synth starts without a recording");
            yield return Click("play");
            Check(!_arcaneSynth.BeatEnabled, "pause stops the generated beat");
            yield return Click("play");
            Check(_arcaneSynth.BeatEnabled, "play resumes the generated beat");
            if (!HasArg("-uiHandheld") && Screen.width >= 1180)
            {
                float audibleVolume = _state.Volume;
                yield return Click("mute");
                Check(_volume == 0f, "mute silences the audio output");
                yield return Click("mute");
                Check(Mathf.Approximately(_volume, audibleVolume), "unmute restores the listener's volume");
            }
            yield return Click("source");
            yield return Click("source-close");
            Check(!_ui.SheetOpen, "the audio close button returns to the dock");
            yield return Click("source");
            yield return Click("input-Silent");
            Check(BuiltInSourceKey() == "silent" && !_arcaneSynth.IsRunning, "Silent stops the speaker output");
            yield return Click("source");
            yield return Click("input-Synth");
            Check(BuiltInSourceKey() == "synth" && _arcaneSynth.IsRunning, "the synth resumes from the source list");

            yield return Click("source");
            Check(_ui.SheetOpen, "source button opens its sheet");
            yield return Press(Key.Escape);
            Check(!_ui.SheetOpen, "Esc closes the sheet");

            yield return Press(Key.Tab);
            Check(_ui.BrowserOpen, "Tab opens the browser");
            yield return Press(Key.Tab);
            Check(!_ui.BrowserOpen, "Tab closes the browser");

            int before = _visualIndex;
            yield return Press(Key.RightArrow);
            Check(_visualIndex == before + 1, "right arrow steps forward, now " + _visualIndex);

            yawBefore = _orbitYawGoal;
            yield return Drag(new Vector2(Screen.width * 0.4f, Screen.height * 0.7f), new Vector2(Screen.width * 0.6f, Screen.height * 0.7f));
            Check(Mathf.Abs(_orbitYawGoal - yawBefore) > 5f, "dragging the scene orbits it");

            yield return Click("hide");
            yield return new WaitForSecondsRealtime(0.8f);
            Check(!_ui.DockVisible, "hide button puts the controls away");
            yield return Press(Key.H);
            yield return new WaitForSecondsRealtime(0.4f);
            Check(_ui.DockVisible, "H brings them back");

            InputSystem.RemoveDevice(_testMouse);
            InputSystem.RemoveDevice(_testKeyboard);
            if (_testFailures.Count == 0) Debug.Log($"UI-SELFTEST PASS {_testChecks}/{_testChecks}");
            else Debug.LogError($"UI-SELFTEST FAIL {_testChecks - _testFailures.Count}/{_testChecks}: {string.Join("; ", _testFailures)}");
            yield return null;
            Application.Quit(_testFailures.Count == 0 ? 0 : 1);
        }

        /// <summary>A screen point over the scene rather than a control, searched from high up and left of centre outwards.</summary>
        Vector2 FindScenePoint()
        {
            for (float y = 0.9f; y > 0.1f; y -= 0.05f)
            {
                for (float x = 0.5f; x > 0.05f; x -= 0.1f)
                {
                    var point = new Vector2(Screen.width * x, Screen.height * y);
                    if (!_ui.IsPointerOverUi(point)) return point;
                }
            }

            return new Vector2(Screen.width * 0.5f, Screen.height * 0.85f);
        }

        void Check(bool ok, string what)
        {
            _testChecks++;
            Debug.Log("UI-SELFTEST " + (ok ? "ok: " : "failed: ") + what);
            if (!ok) _testFailures.Add(what);
        }

        IEnumerator Click(string control)
        {
            _ui.NoteActivity();
            yield return new WaitForSecondsRealtime(0.4f);   // fade in and lay out
            if (!_ui.TryScreenPoint(control, out Vector2 point))
            {
                Check(false, "control '" + control + "' is on screen");
                yield break;
            }

            yield return ClickAt(point);
        }

        IEnumerator ClickAt(Vector2 point)
        {
            yield return Send(new MouseState { position = point });
            yield return Send(new MouseState { position = point }.WithButton(MouseButton.Left));
            yield return Send(new MouseState { position = point });
        }

        IEnumerator Drag(Vector2 from, Vector2 to)
        {
            yield return Send(new MouseState { position = from });
            Vector2 last = from;
            for (int i = 0; i <= 8; i++)
            {
                Vector2 point = Vector2.Lerp(from, to, i / 8f);
                yield return Send(new MouseState { position = point, delta = point - last }.WithButton(MouseButton.Left));
                last = point;
            }

            yield return Send(new MouseState { position = to });
        }

        IEnumerator Send(MouseState state)
        {
            _testMouse.MakeCurrent();
            InputSystem.QueueStateEvent(_testMouse, state);
            yield return null;
            yield return null;
        }

        IEnumerator Press(Key key)
        {
            _testKeyboard.MakeCurrent();
            InputSystem.QueueStateEvent(_testKeyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_testKeyboard, new KeyboardState());
            yield return null;
            yield return null;
        }
    }
}
#endif
