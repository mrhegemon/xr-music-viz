using NUnit.Framework;
using UnityEngine;
using XrMusicViz.App.Hands;

namespace XrMusicViz.Tests
{
    public sealed class PointerFilterTests
    {
        const float Frame = 1f / 72f;

        static PointerSample Hand(float gap = 0.045f, float x = 0f)
        {
            var sample = new PointerSample
            {
                Tip = new HandsPointer.TipState
                {
                    Tracked = true,
                    IsHand = true,
                    Position = new Vector3(x, 0f, 0.4f),
                    PalmPosition = new Vector3(x, 0f, 0.36f),
                    PalmNormal = Vector3.back,
                    AimValid = true,
                    AimOrigin = new Vector3(x, 0f, 0.32f),
                    AimDirection = Vector3.forward
                }
            };
            sample.SetFingerDistance(gap);
            return sample;
        }

        [Test]
        public void FingerAndMetaHysteresisOnlyPressOnceAcrossThresholdJitter()
        {
            var side = new PointerFilter();
            Assert.False(side.Step(Hand(), Frame, null).Pinching);
            Assert.False(side.Step(Hand(0.030f), Frame, null).Pinching);
            Assert.True(side.Step(Hand(0.024f), Frame, null).Pinching);
            Assert.True(side.Step(Hand(0.031f), Frame, null).Pinching);
            Assert.False(side.Step(Hand(0.036f), Frame, null).Pinching);
            foreach (float strength in new[] { 0.91f, 0.84f, 0.71f, 0.69f })
            {
                PointerSample sample = Hand();
                sample.AddMetaPinch(strength, false);
                Assert.AreEqual(strength >= 0.7f, side.Step(sample, Frame, null).Pinching);
            }
        }

        [Test]
        public void LostHandOrThumbCancelsHeldPressAndRequiresReleaseToRearm()
        {
            foreach (bool loseHand in new[] { false, true })
            {
                var side = new PointerFilter();
                side.Step(Hand(), Frame, null);
                Assert.True(side.Step(Hand(0.018f), Frame, null).Pinching);
                PointerSample lost = loseHand ? default : Hand(0.018f, 0.08f);
                lost.HasPinch = false;
                var canceled = side.Step(lost, Frame, null);
                Assert.AreEqual(!loseHand, canceled.Tracked);
                Assert.True(canceled.PinchCanceled);
                Assert.False(canceled.Pinching);
                Assert.AreEqual(Vector3.zero, canceled.Velocity);
                var returned = side.Step(Hand(0.018f), Frame, null);
                Assert.AreEqual(loseHand, returned.Reacquired);
                Assert.False(returned.Pinching);
                Assert.False(side.Step(Hand(0.029f), Frame, null).Pinching);
                Assert.False(side.Step(Hand(), Frame, null).Pinching);
                Assert.True(side.Step(Hand(0.02f), Frame, null).Pinching);
            }
        }

        [Test]
        public void ControllerTakeoverRequiresNeutralOnThatSideOnly()
        {
            var left = new PointerFilter();
            var right = new PointerFilter();
            left.Step(Hand(), Frame, null);
            right.Step(Hand(), Frame, null);
            var pad = Hand();
            pad.Tip.IsHand = false;
            pad.Tip.Thumbstick = Vector2.right;
            pad.SetControllerPress(0.9f, false);
            var changed = left.Step(pad, Frame, Vector3.zero);
            Assert.True(changed.Reacquired);
            Assert.False(changed.Pinching);
            Assert.False(changed.PalmUpToHead);
            Assert.AreEqual(Vector2.zero, changed.Thumbstick);
            Assert.True(right.Step(Hand(0.015f), Frame, null).Pinching);

            pad.Tip.Thumbstick = Vector2.zero;
            pad.SetControllerPress(0f, false);
            left.Step(pad, Frame, null);
            pad.Tip.Thumbstick = Vector2.right;
            pad.SetControllerPress(0f, true);
            var pressed = left.Step(pad, Frame, null);
            Assert.True(pressed.Pinching);
            Assert.AreEqual(Vector2.right, pressed.Thumbstick);
            pad.SetControllerPress(0.45f, false);
            Assert.True(left.Step(pad, Frame, null).Pinching);
            pad.SetControllerPress(0.4f, false);
            Assert.False(left.Step(pad, Frame, null).Pinching);
        }

        [Test]
        public void SmallJitterIsDampedButLargeMotionIsResponsiveAndJumpsReset()
        {
            var side = new PointerFilter();
            side.Step(Hand(), Frame, null);
            var small = Hand(x: 0.002f);
            small.Tip.AimDirection = new Vector3(0.015f, 0f, 1f).normalized;
            var still = side.Step(small, Frame, null);
            Assert.That(still.Position.x, Is.InRange(0.0001f, 0.001f));
            Assert.That(still.AimDirection.x, Is.InRange(0.001f, 0.0075f));
            Assert.That(still.AimDirection.magnitude, Is.EqualTo(1f).Within(0.001f));
            var moving = side.Step(Hand(0.02f, 0.05f), Frame, null);
            Assert.Greater(moving.Position.x, 0.04f);
            Assert.Greater(moving.Velocity.x, 0.5f);
            var jump = side.Step(Hand(0.02f, 0.4f), Frame, null);
            Assert.True(jump.Reacquired);
            Assert.True(jump.PinchCanceled);
            Assert.AreEqual(0.4f, jump.Position.x);
            Assert.AreEqual(Vector3.zero, jump.Velocity);
            Assert.True(side.Step(Hand(x: 0.42f), 0.1f, null).Reacquired);
        }

        [Test]
        public void PalmSummonRequiresARealPalmAndKeepsHysteresisAtTheEdge()
        {
            var side = new PointerFilter();
            var sample = Hand();
            sample.Tip.PalmNormal = new Vector3(0.8f, 0f, -0.6f);
            Assert.False(side.Step(sample, Frame, Vector3.zero).PalmUpToHead);
            Assert.True(side.Step(Hand(), Frame, Vector3.zero).PalmUpToHead);
            Assert.True(side.Step(sample, Frame, Vector3.zero).PalmUpToHead);
            sample.Tip.PalmNormal = Vector3.zero;
            Assert.False(side.Step(sample, Frame, Vector3.zero).PalmUpToHead);
            Assert.False(side.Step(Hand(0.02f), Frame, Vector3.zero).PalmUpToHead);
        }

        [Test]
        public void ScriptedPosesRemainExactIncludingAnImmediatePinch()
        {
            var pointer = new HandsPointer();
            var pose = Hand().Tip;
            pose.Pinching = true;
            pointer.SetVirtualOverride(true, default, pose);
            pointer.Tick(Frame);
            Assert.True(pointer.Right.Pinching);
            pose.Position += Vector3.right * 0.002f;
            pointer.SetVirtualOverride(true, default, pose);
            pointer.Tick(Frame);
            Assert.AreEqual(pose.Position, pointer.Right.Position);
            Assert.False(pointer.Right.Reacquired);
        }
    }
}
