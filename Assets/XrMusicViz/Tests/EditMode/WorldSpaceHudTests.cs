using NUnit.Framework;
using UnityEngine;
using XrMusicViz.App.Hands;
using Action = XrMusicViz.App.Hands.WorldSpaceHud.Action;
using Tip = XrMusicViz.App.Hands.HandsPointer.TipState;

namespace XrMusicViz.Tests
{
    public sealed class WorldSpaceHudTests
    {
        GameObject _host;
        WorldSpaceHud _panel;
        const float Dt = 1f / 72f;

        [SetUp]
        public void Attach()
        {
            _host = new GameObject("HUD fixture");
            _panel = new WorldSpaceHud();
            _panel.Attach(_host.transform, null);
            _panel.Root.SetPositionAndRotation(new Vector3(1, 1.3f, 0.5f), Quaternion.Euler(22, 15, 0));
        }

        [TearDown]
        public void Release()
        {
            _panel.Release();
            Object.DestroyImmediate(_host);
        }

        Tip Point(Action action, float depth = 0f) => new Tip
        {
            Position = _panel.GetButtonWorldPosition(action) + _panel.Root.forward * depth,
            IsHand = true,
            Tracked = true
        };

        Tip Aim(Action action)
        {
            var tip = Point(action, -0.3f);
            tip.AimOrigin = tip.Position;
            tip.AimDirection = _panel.Root.forward;
            tip.AimValid = true;
            return tip;
        }

        [Test]
        public void AllButtonsHaveNonEmptyIconsAndReachableCenters()
        {
            int tested = 0;
            foreach (Action action in System.Enum.GetValues(typeof(Action)))
            {
                if (action == Action.None) continue;
                Assert.That(_panel.TickPoke(default, Point(action, -0.03f), Dt), Is.EqualTo(Action.None));
                Assert.That(_panel.TickPoke(default, Point(action), Dt), Is.EqualTo(action));
                tested++;
            }

            int icons = 0;
            foreach (var mesh in _panel.Root.GetComponentsInChildren<MeshFilter>())
            {
                if (mesh.name != "Icon") continue;
                Assert.That(mesh.sharedMesh.vertexCount, Is.GreaterThan(0));
                icons++;
            }
            Assert.That(icons, Is.EqualTo(tested));
        }

        [Test]
        public void NoSecondPressOnSlideOrTrackingReturn()
        {
            var next = Point(Action.CycleVisual);
            var back = Point(Action.PreviousVisual);
            _panel.TickPoke(Point(Action.CycleVisual, -0.02f), default, Dt);
            Assert.That(_panel.TickPoke(next, default, Dt), Is.EqualTo(Action.CycleVisual));
            Assert.That(_panel.TickPoke(back, default, Dt), Is.EqualTo(Action.None));
            _panel.TickPoke(default, default, Dt);
            back.Reacquired = true;
            Assert.That(_panel.TickPoke(back, default, Dt), Is.EqualTo(Action.None));
            back.Reacquired = false;
            Assert.That(_panel.TickPoke(back, default, Dt), Is.EqualTo(Action.None));
            _panel.TickPoke(Point(Action.PreviousVisual, -0.02f), default, Dt);
            Assert.That(_panel.TickPoke(back, default, Dt), Is.EqualTo(Action.PreviousVisual));
        }

        [Test]
        public void BetweenButtonsAndThroughTheBackCannotPress()
        {
            var gap = Point(Action.ToggleBeat);
            gap.Position = Vector3.Lerp(gap.Position, Point(Action.TogglePads).Position, 0.5f);
            _panel.TickPoke(default, Point(Action.ToggleBeat, -0.02f), Dt);
            Assert.That(_panel.TickPoke(default, gap, Dt), Is.EqualTo(Action.None));
            Assert.That(_panel.TickPoke(default, Point(Action.ToggleBeat, 0.08f), Dt), Is.EqualTo(Action.None));
            Assert.That(_panel.TickPoke(default, Point(Action.ToggleBeat), Dt), Is.EqualTo(Action.None));
        }

        [Test]
        public void PinchFiresOnceAndCannotJumpToAnotherButton()
        {
            var tip = Aim(Action.CyclePalette);
            _panel.TickPoke(tip, default, Dt);
            tip.Pinching = true;
            Assert.That(_panel.TickPoke(tip, default, Dt), Is.EqualTo(Action.CyclePalette));
            Assert.That(_panel.LeftRayOnPanel && _panel.LeftOverPanel);
            tip = Aim(Action.CycleBackground);
            tip.Pinching = true;
            Assert.That(_panel.TickPoke(tip, default, Dt), Is.EqualTo(Action.None));
            tip.Pinching = false;
            _panel.TickPoke(tip, default, Dt);
            tip.Pinching = true;
            Assert.That(_panel.TickPoke(tip, default, Dt), Is.EqualTo(Action.CycleBackground));
            _panel.SetUserHidden(true);
            Assert.That(_panel.LeftRayOnPanel || _panel.LeftOverPanel, Is.False);
        }

        [Test]
        public void DirectTouchBeatsAnUnrelatedRayAndGrabBlocksInput()
        {
            var tip = Aim(Action.OpenPrivacyPolicy);
            tip.Position = Point(Action.CycleSource, -0.025f).Position;
            _panel.TickPoke(default, tip, Dt);
            tip.Position = Point(Action.CycleSource).Position;
            Assert.That(_panel.TickPoke(default, tip, Dt), Is.EqualTo(Action.CycleSource));
            Assert.That(_panel.RightOverPanel && !_panel.RightRayOnPanel);
            tip = Aim(Action.OpenPrivacyPolicy);
            tip.Pinching = true;
            Assert.That(_panel.TickPoke(default, tip, Dt, blockRight: true), Is.EqualTo(Action.None));
            Assert.That(_panel.RightOverPanel, Is.False);
        }
    }
}
