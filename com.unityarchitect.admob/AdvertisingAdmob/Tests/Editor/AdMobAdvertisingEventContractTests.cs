using System;
using System.Linq;
using NUnit.Framework;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob.Tests
{
    public sealed class AdMobAdvertisingEventContractTests
    {
        [Test]
        public void CallbackNamesRemainDistinctAndSdkShaped()
        {
            string[] names = typeof(IAdMobAdvertisingEventSource)
                .GetEvents()
                .Select(value => value.Name)
                .OrderBy(value => value, StringComparer.Ordinal)
                .ToArray();

            Assert.That(
                names,
                Is.EqualTo(
                    new[]
                    {
                        "AdClicked",
                        "AdFullScreenContentClosed",
                        "AdFullScreenContentFailed",
                        "AdFullScreenContentOpened",
                        "AdImpressionRecorded",
                        "AdLoadFailed",
                        "AdLoaded",
                        "AdPaid",
                        "UserEarnedReward"
                    }));
        }

        [TestCase(typeof(AdMobAdEvent))]
        [TestCase(typeof(AdMobAdErrorEvent))]
        [TestCase(typeof(AdMobAdPaidEvent))]
        [TestCase(typeof(AdMobRewardEvent))]
        public void PublicDtosDoNotExposeGoogleSdkTypes(Type type)
        {
            Assert.That(
                type.GetProperties().Any(
                    property =>
                        property.PropertyType.FullName?.StartsWith(
                            "GoogleMobileAds",
                            StringComparison.Ordinal) == true),
                Is.False);
        }
    }
}
