using NUnit.Framework;
using UnityEngine;
using XrMusicViz.App.Hands;

namespace XrMusicViz.Tests
{
    public sealed class ChandelierManipulatorTests
    {
        [Test]
        public void Pin_BlocksFurtherManipulationUntilToggled()
        {
            var stage = new GameObject("Stage").transform;
            stage.position = Vector3.up * 2f;
            var manip = new ChandelierManipulator();
            manip.Bind(stage);

            Assert.That(manip.Pinned, Is.False);
            manip.TogglePin();
            Assert.That(manip.Pinned, Is.True);

            Vector3 before = stage.position;
            var tip = new HandsPointer.TipState
            {
                Tracked = true,
                Position = stage.position,
                Pinching = true,
                PinchStrength = 1f,
                IsHand = true
            };
            manip.Tick(tip, tip, 0.016f);
            Assert.That(stage.position, Is.EqualTo(before));

            manip.TogglePin();
            Assert.That(manip.Pinned, Is.False);
            Object.DestroyImmediate(stage.gameObject);
        }

        [Test]
        public void TwoHandPinch_ScalesStage()
        {
            var stage = new GameObject("Stage").transform;
            stage.position = Vector3.up * 1.8f;
            stage.localScale = Vector3.one;
            var manip = new ChandelierManipulator();
            manip.Bind(stage);

            var left = new HandsPointer.TipState
            {
                Tracked = true,
                Position = stage.position + Vector3.left * 0.2f,
                Pinching = true,
                PinchStrength = 1f,
                IsHand = true
            };
            var right = new HandsPointer.TipState
            {
                Tracked = true,
                Position = stage.position + Vector3.right * 0.2f,
                Pinching = true,
                PinchStrength = 1f,
                IsHand = true
            };

            manip.Tick(left, right, 0.016f);
            right.Position = stage.position + Vector3.right * 0.4f;
            manip.Tick(left, right, 0.016f);

            Assert.That(manip.Scale, Is.GreaterThan(1f));
            Assert.That(stage.localScale.x, Is.GreaterThan(1f));
            Object.DestroyImmediate(stage.gameObject);
        }
    }
}
