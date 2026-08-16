using System;
using System.Linq;
using NUnit.Framework;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX.Tests
{
    public sealed class MaxAdvertisingEventContractTests
    {
        [Test]
        public void CallbackNamesRemainDistinctAndSdkShaped()
        {
            string[] names = typeof(IMaxAdvertisingEventSource)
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
                        "AdCollapsed",
                        "AdDisplayFailed",
                        "AdDisplayed",
                        "AdExpanded",
                        "AdHidden",
                        "AdLoadFailed",
                        "AdLoaded",
                        "AdReceivedReward",
                        "AdRevenuePaid"
                    }));
        }

        [TestCase(typeof(MaxAdEvent))]
        [TestCase(typeof(MaxAdErrorEvent))]
        [TestCase(typeof(MaxAdRevenueEvent))]
        [TestCase(typeof(MaxAdRewardEvent))]
        public void PublicDtosDoNotExposeVendorSdkTypes(Type type)
        {
            Assert.That(
                type.GetProperties().Any(
                    property =>
                        property.PropertyType.FullName?.StartsWith(
                            "MaxSdk",
                            StringComparison.Ordinal) == true),
                Is.False);
        }
    }
}
