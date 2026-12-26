using NUnit.Framework;
using UnityEngine;
using XrMusicViz.App.Hands;
using Target = XrMusicViz.App.Hands.PinchCapture.Target;
using Tip = XrMusicViz.App.Hands.HandsPointer.TipState;

namespace XrMusicViz.Tests
{
    public sealed class HandGestureTests
    {
        const float Dt = 0.02f;

        static Tip Hand(bool pinching = true) => new Tip { IsHand = true, Tracked = true, Pinching = pinching };

        [Test]
        public void PalmNeedsDeliberateHoldAndTurnAwayToSummonAgain()
        {
            var palm = new PalmSummon();
            var left = Hand(false);
            left.PalmNormal = Vector3.back;
            left.PalmUpToHead = true;
            int summons = 0;
            void Tick(int frames)
            {
                for (int i = 0; i < frames; i++)
                    if (palm.Tick(left, false, Dt)) summons++;
            }

            Tick(19);
            Assert.That(summons, Is.Zero);
            Assert.That(palm.Pending, Is.True);
            Tick(40);
            left.Tracked = false;
            Tick(12);
            left.Tracked = true;
            left.PalmUpToHead = false;
            left.PalmNormal = Vector3.zero;
            Tick(12);
            left.PalmNormal = Vector3.back;
            Tick(3);
            left.PalmUpToHead = true;
            Tick(25);
            Assert.That(summons, Is.EqualTo(1));

            left.PalmUpToHead = false;
            Tick(10);
            left.PalmUpToHead = true;
            Tick(30);
            Assert.That(summons, Is.EqualTo(2));

            left.IsHand = false;
            left.PalmUpToHead = false;
            Tick(10);
            left.PalmUpToHead = true;
            Tick(30);
            Assert.That(summons, Is.EqualTo(2));
        }

        [TestCase(true, true, Target.Panel)]
        [TestCase(false, true, Target.Pads)]
        [TestCase(false, false, Target.Stage)]
        public void PinchStaysWithFirstTargetThroughRelease(bool panel, bool pads, Target expected)
        {
            var capture = new PinchCapture();
            var tip = Hand();
            Assert.That(capture.Tick(tip, panel, pads, true), Is.EqualTo(expected));
            Assert.That(capture.BlockPanel, Is.EqualTo(expected != Target.Panel));
            Assert.That(capture.BlockPads, Is.EqualTo(expected != Target.Pads));
            Assert.That(capture.Tick(tip, false, false, false), Is.EqualTo(expected));
            tip.Pinching = false;
            Assert.That(capture.Tick(tip, false, false, false), Is.EqualTo(expected));
            Assert.That(capture.BlockPanel || capture.BlockPads, Is.False);
            tip.Pinching = true;
            Assert.That(capture.Tick(tip, false, false, false), Is.EqualTo(Target.Air));
            capture.Cancel();
            Assert.That(capture.Tick(tip, true, false, true), Is.EqualTo(Target.Canceled));
        }

        [TestCase(-0.14f, 0f, -1)]
        [TestCase(0.14f, 0f, 1)]
        [TestCase(0.06f, 0f, 0)]
        [TestCase(0.14f, 0.2f, 0)]
        public void SwipeUsesHeadRelativeTravelBeforeRelease(float lateral, float vertical, int expected)
        {
            var right = Hand();
            var air = new AirGesture();
            // Face left at pinch onset, then turn forward. Keep the original horizontal axis.
            air.Tick(right, Target.Air, Vector3.forward, true, Dt);
            for (int i = 1; i <= 9; i++)
            {
                right.Position = new Vector3(0f, vertical, lateral) * (i / 9f);
                Assert.That(air.Tick(right, Target.Air, Vector3.right, true, Dt), Is.Zero);
                Assert.That(air.HarpPlaying, Is.False);
            }
            right.Pinching = false;
            right.Position += Vector3.right * 0.12f;
            Assert.That(air.Tick(right, Target.Air, Vector3.right, true, Dt), Is.EqualTo(expected));
            Assert.That(air.Tick(right, Target.None, Vector3.right, true, Dt), Is.Zero);
        }

        [Test]
        public void HarpHoldOwnsSubsequentLateralMotion()
        {
            var right = Hand();
            var air = new AirGesture();
            for (int i = 0; i < 17; i++) air.Tick(right, Target.Air, Vector3.right, true, Dt);
            Assert.That(air.HarpPlaying, Is.True);
            right.Position = Vector3.right * 0.16f;
            air.Tick(right, Target.Air, Vector3.right, true, Dt);
            right.Pinching = false;
            Assert.That(air.Tick(right, Target.Air, Vector3.right, true, Dt), Is.Zero);
            Assert.That(air.HarpPlaying, Is.False);
        }

        [Test]
        public void LosingTrackingOrThumbCancelsSwipeAndReturningHeldPinch()
        {
            foreach (bool lostHand in new[] { false, true })
            {
                var capture = new PinchCapture();
                var air = new AirGesture();
                var right = Hand();
                int Tick() => air.Tick(right, capture.Tick(right, false, false, false), Vector3.right, true, Dt);
                Tick();
                for (int i = 0; i < 6; i++)
                {
                    right.Position += Vector3.right * 0.02f;
                    Tick();
                }
                Assert.That(air.Hint, Does.Contain("next"));
                right.Pinching = false;
                right.PinchCanceled = !lostHand;
                right.Tracked = !lostHand;
                Assert.That(Tick(), Is.Zero);
                right = Hand();
                right.Reacquired = true;
                Tick();
                right.Reacquired = false;
                for (int i = 0; i < 22; i++) Tick();
                Assert.That(air.HarpPlaying, Is.False);
                Assert.That(air.Hint, Is.Empty);
            }
        }

        [Test]
        public void PadContactRequiresWithdrawalAfterHitOrReacquisition()
        {
            var gate = new PadPress();
            var tip = Hand(false);
            Assert.That(gate.Tick(tip, -0.03f), Is.False);
            Assert.That(gate.Tick(tip, 0f), Is.True);
            Assert.That(gate.Tick(tip, -0.01f), Is.False);
            Assert.That(gate.Tick(tip, 0f), Is.False);
            gate.Tick(tip, -0.03f);
            tip.Reacquired = true;
            Assert.That(gate.Tick(tip, 0f), Is.False);
            tip.Reacquired = false;
            Assert.That(gate.Tick(tip, 0f), Is.False);
            gate.Tick(tip, -0.03f);
            tip.Pinching = true;
            Assert.That(gate.Tick(tip, float.NegativeInfinity), Is.True);
            Assert.That(gate.Tick(tip, 0f), Is.False);
        }

        [Test]
        public void ScaleAndHandHandoffPreserveOffset()
        {
            var stage = new GameObject("Gesture test stage").transform;
            try
            {
                var manip = new ChandelierManipulator();
                manip.Bind(stage);
                var left = Hand();
                var right = Hand();
                left.Position = new Vector3(-0.15f, -0.3f, 0f);
                right.Position = new Vector3(0.15f, -0.3f, 0f);
                manip.Tick(left, right, Dt, false, false);
                Assert.That(manip.IsManipulating, Is.False);
                manip.Tick(left, right, Dt);
                left.Position.x -= 0.05f;
                right.Position.x += 0.05f;
                manip.Tick(left, right, Dt);
                Assert.That(stage.position, Is.EqualTo(Vector3.zero));
                Assert.That(manip.Scale, Is.GreaterThan(1f));
                left.Tracked = false;
                manip.Tick(left, right, Dt);
                Assert.That(stage.position, Is.EqualTo(Vector3.zero));
                right.Position.y += 0.1f;
                manip.Tick(left, right, Dt);
                Assert.That(stage.position.y, Is.EqualTo(0.1f).Within(0.0001f));
                right.Reacquired = true;
                manip.Tick(left, right, Dt);
                Assert.That(manip.IsManipulating, Is.False);
            }
            finally { Object.DestroyImmediate(stage.gameObject); }
        }

        [Test]
        public void ControllerMustReturnToNeutralBeforeAnotherStep()
        {
            var stick = new StickStep();
            var controller = new Tip { Tracked = true };
            Assert.That(stick.Tick(controller, 1f), Is.EqualTo(1));
            for (int i = 0; i < 100; i++) Assert.That(stick.Tick(controller, 0.8f), Is.Zero);
            stick.Tick(controller, 0f);
            Assert.That(stick.Tick(controller, -0.9f), Is.EqualTo(-1));
            controller.Reacquired = true;
            stick.Tick(controller, 0f);
            controller.Reacquired = false;
            Assert.That(stick.Tick(controller, 1f), Is.Zero);
        }
    }
}
