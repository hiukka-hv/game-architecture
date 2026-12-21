using System;
using System.Linq;
using NUnit.Framework;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX.Tests
{
    public sealed class MaxAdvertisingEventContractTests
    {
        [TestCase(false, true, "unit", AdvertisingFormat.Rewarded, false)]
        [TestCase(true, false, "unit", AdvertisingFormat.Rewarded, false)]
        [TestCase(true, true, "other-unit", AdvertisingFormat.Rewarded, false)]
        [TestCase(true, true, "unit", AdvertisingFormat.Interstitial, false)]
        [TestCase(true, true, "unit", AdvertisingFormat.Rewarded, true)]
        public void PendingShow_AcceptsOnlyDispatchedMatchingOwner(bool dispatched, bool sameOwner,
            string adUnitId, AdvertisingFormat format, bool expected)
        {
            MaxAdvertisingPlacement placement = CreatePlacement("rewarded", AdvertisingBehavior.Rewarded);
            var active = new MaxAdvertisingPendingShow(new AdvertisingShowRequest("active", placement.Definition.Id), placement)
            {
                DispatchStarted = dispatched
            };
            var stale = new MaxAdvertisingPendingShow(new AdvertisingShowRequest("stale", placement.Definition.Id), placement)
            {
                DispatchStarted = true
            };

            Assert.That(active.AcceptsCallback(sameOwner ? active : stale, adUnitId, format), Is.EqualTo(expected));
        }

        [TestCase(AdvertisingAvailability.Loading, 3, true)]
        [TestCase(AdvertisingAvailability.Ready, 3, false)]
        [TestCase(AdvertisingAvailability.Showing, 3, false)]
        [TestCase(AdvertisingAvailability.Loading, 2, false)]
        public void FullscreenLoadCallback_RequiresActiveGeneration(AdvertisingAvailability availability, int generation, bool expected)
        {
            MaxAdvertisingPlacement placement = CreatePlacement("rewarded", AdvertisingBehavior.Rewarded);
            placement.Availability = availability;
            placement.RetryGeneration = 3;

            Assert.That(placement.AcceptsLoadCallback(generation), Is.EqualTo(expected));
        }

        [TestCase(false, AdvertisingAvailability.Loading, false)]
        [TestCase(true, AdvertisingAvailability.Unknown, false)]
        [TestCase(true, AdvertisingAvailability.Ready, true)]
        [TestCase(true, AdvertisingAvailability.Loading, true)]
        public void DisplayLoadCallback_RequiresCreatedView(bool created, AdvertisingAvailability availability, bool expected)
        {
            MaxAdvertisingPlacement placement = CreatePlacement("banner", AdvertisingBehavior.Display);
            placement.IsCreated = created;
            placement.Availability = availability;

            Assert.That(placement.AcceptsLoadCallback(0), Is.EqualTo(expected));
        }

        [TestCase(1, 1d)]
        [TestCase(6, 32d)]
        [TestCase(7, 64d)]
        [TestCase(5000, 64d)]
        public void RetryDelay_GrowsThenStaysAtTheMaximum(int attempt, double expected)
        {
            Assert.That(MaxAdvertisingGateway.RetryDelaySeconds(attempt, MaxAdvertisingPlacementOptions.Default()),
                Is.EqualTo(expected));
        }

        private static MaxAdvertisingPlacement CreatePlacement(string formatKey, AdvertisingBehavior behavior)
        {
            var definition = new AdvertisingPlacementDefinition("placement", formatKey, behavior, true, TimeSpan.Zero, 0);
            return new MaxAdvertisingPlacement(definition, "unit", MaxAdvertisingPlacementOptions.Default());
        }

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
