using System;
using NUnit.Framework;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiSafeAreaUtilityTests
    {
        [Test]
        public void CalculateNormalizedAnchors_WhenFullScreen_ReturnsUnitRect()
        {
            Rect anchors = UGuiSafeAreaUtility.CalculateNormalizedAnchors(
                new Rect(0f, 0f, 1000f, 500f),
                new Vector2(1000f, 500f));

            Assert.That(anchors, Is.EqualTo(new Rect(0f, 0f, 1f, 1f)));
        }

        [Test]
        public void CalculateNormalizedAnchors_WhenInset_NormalizesEdges()
        {
            Rect anchors = UGuiSafeAreaUtility.CalculateNormalizedAnchors(
                new Rect(100f, 50f, 800f, 400f),
                new Vector2(1000f, 500f));

            Assert.That(anchors.xMin, Is.EqualTo(0.1f).Within(0.0001f));
            Assert.That(anchors.yMin, Is.EqualTo(0.1f).Within(0.0001f));
            Assert.That(anchors.xMax, Is.EqualTo(0.9f).Within(0.0001f));
            Assert.That(anchors.yMax, Is.EqualTo(0.9f).Within(0.0001f));
        }

        [Test]
        public void CalculateNormalizedAnchors_WhenOutsideScreen_ClampsEdges()
        {
            Rect anchors = UGuiSafeAreaUtility.CalculateNormalizedAnchors(
                new Rect(-100f, -50f, 1200f, 600f),
                new Vector2(1000f, 500f));

            Assert.That(anchors, Is.EqualTo(new Rect(0f, 0f, 1f, 1f)));
        }

        [Test]
        public void CalculateNormalizedAnchors_WhenBoundsReversed_NormalizesOrder()
        {
            Rect anchors = UGuiSafeAreaUtility.CalculateNormalizedAnchors(
                new Rect(900f, 400f, -800f, -300f),
                new Vector2(1000f, 500f));

            Assert.That(anchors.xMin, Is.EqualTo(0.1f).Within(0.0001f));
            Assert.That(anchors.yMin, Is.EqualTo(0.2f).Within(0.0001f));
            Assert.That(anchors.xMax, Is.EqualTo(0.9f).Within(0.0001f));
            Assert.That(anchors.yMax, Is.EqualTo(0.8f).Within(0.0001f));
        }

        [Test]
        public void CalculateNormalizedAnchors_WhenScreenInvalid_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => UGuiSafeAreaUtility.CalculateNormalizedAnchors(
                    new Rect(0f, 0f, 100f, 100f),
                    new Vector2(0f, 100f)));
        }

        [Test]
        public void CalculateNormalizedAnchors_WhenSafeAreaNonFinite_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => UGuiSafeAreaUtility.CalculateNormalizedAnchors(
                    new Rect(float.NaN, 0f, 100f, 100f),
                    new Vector2(100f, 100f)));
        }
    }
}
