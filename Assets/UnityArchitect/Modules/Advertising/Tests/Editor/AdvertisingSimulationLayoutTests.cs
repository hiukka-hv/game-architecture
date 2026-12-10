using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising.Editor;

namespace UnityArchitect.Systems.Advertising.Tests
{
    [TestFixture]
    public sealed class AdvertisingSimulationLayoutTests
    {
        [Test]
        public void FullScreenPadding_IsTheSafeAreaInsetOnEachSide()
        {
            Vector4 padding = AdvertisingSimulationView.GetFullScreenPadding(
                new Rect(10f, 44f, 370f, 722f), 390f, 844f);

            Assert.That(padding, Is.EqualTo(new Vector4(10f, 44f, 10f, 78f)));
        }

        [Test]
        public void FullScreenPadding_IsZeroWithoutASafeAreaInset()
        {
            Assert.That(AdvertisingSimulationView.GetFullScreenPadding(new Rect(0f, 0f, 390f, 844f), 390f, 844f),
                Is.EqualTo(Vector4.zero));
        }
    }
}
