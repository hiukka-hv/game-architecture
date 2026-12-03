using NUnit.Framework;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Diagnostics.Tests
{
    [TestFixture]
    public sealed class UnityRuntimeDebugHostLayoutTests
    {
        [Test]
        public void FpsRect_WhenCornerChanges_RemainsInsideSafeAreaWithFixedSize()
        {
            Rect safe = new Rect(20f, 40f, 1000f, 1800f);
            Rect top = UnityRuntimeDebugHost.GetFpsRect(
                safe, RuntimeDebugCorner.TopLeft, new Vector2(120f, 28f), new Vector2(16f, 16f));
            Rect bottom = UnityRuntimeDebugHost.GetFpsRect(
                safe, RuntimeDebugCorner.BottomRight, new Vector2(120f, 28f), new Vector2(16f, 16f));
            Assert.That(top.size, Is.EqualTo(bottom.size));
            Assert.That(top.x, Is.EqualTo(36f));
            Assert.That(top.y, Is.EqualTo(56f));
            Assert.That(bottom.xMax, Is.EqualTo(safe.xMax - 16f));
            Assert.That(bottom.yMax, Is.EqualTo(safe.yMax - 16f));
            Assert.That(bottom.width, Is.EqualTo(120f));
            Assert.That(bottom.height, Is.EqualTo(28f));
            Rect topRight = UnityRuntimeDebugHost.GetFpsRect(
                safe, RuntimeDebugCorner.TopRight, new Vector2(96f, 24f), new Vector2(16f, 16f));
            Assert.That(topRight.xMax, Is.EqualTo(bottom.xMax));
            Assert.That(topRight.y, Is.EqualTo(top.y));
            Assert.That(topRight.width, Is.EqualTo(96f));
        }

        [Test]
        public void HostLayout_WhenCompact_PreservesContentSpaceAndTouchTargets()
        {
            float compactHeight =
                UnityRuntimeDebugHost.GetToolsHeight(639f);
            float wideHeight =
                UnityRuntimeDebugHost.GetToolsHeight(640f);

            Assert.That(
                UnityRuntimeDebugHost.MinimumTouchTarget,
                Is.GreaterThanOrEqualTo(56f));
            Assert.That(compactHeight, Is.EqualTo(wideHeight));
            Assert.That(
                UnityRuntimeDebugHost.GetGroupColumnCount(248f),
                Is.EqualTo(4));
            Assert.That(
                UnityRuntimeDebugHost.GetGroupColumnCount(247f),
                Is.EqualTo(2));
            Assert.That(
                UnityRuntimeDebugHost.GetNavigationHeight(247f),
                Is.GreaterThan(
                    UnityRuntimeDebugHost.GetNavigationHeight(248f)));
            Assert.That(
                UnityRuntimeDebugHost.GetPageListContentHeight(12),
                Is.GreaterThan(
                    UnityRuntimeDebugHost.GetPageListContentHeight(3)));
            Assert.That(
                UnityRuntimeDebugHost.GetPageListContentHeight(0),
                Is.Zero);
        }
    }
}
