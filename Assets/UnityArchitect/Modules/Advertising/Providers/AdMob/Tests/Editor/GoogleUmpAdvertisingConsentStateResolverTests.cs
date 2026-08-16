using GoogleMobileAds.Ump.Api;
using NUnit.Framework;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob.Tests
{
    public sealed class GoogleUmpAdvertisingConsentStateResolverTests
    {
        [Test]
        public void NotRequiredRemainsNotRequired()
        {
            Assert.That(
                Resolve(ConsentStatus.NotRequired, false),
                Is.EqualTo(AdvertisingConsentStatus.NotRequired));
        }

        [TestCase(ConsentStatus.Unknown)]
        [TestCase(ConsentStatus.Required)]
        [TestCase(ConsentStatus.Obtained)]
        public void CanRequestAdsProducesResolvedEligibility(
            ConsentStatus sdkStatus)
        {
            Assert.That(
                Resolve(sdkStatus, true),
                Is.EqualTo(AdvertisingConsentStatus.Obtained));
        }

        [Test]
        public void RequiredWithoutEligibilityRemainsRequired()
        {
            Assert.That(
                Resolve(ConsentStatus.Required, false),
                Is.EqualTo(AdvertisingConsentStatus.Required));
        }

        [TestCase(ConsentStatus.Unknown)]
        [TestCase(ConsentStatus.Obtained)]
        public void InconsistentUnrequestableStateFailsClosed(
            ConsentStatus sdkStatus)
        {
            Assert.That(
                Resolve(sdkStatus, false),
                Is.EqualTo(AdvertisingConsentStatus.Unknown));
        }

        [TestCase(AdvertisingConsentStatus.NotRequired, true)]
        [TestCase(AdvertisingConsentStatus.Obtained, true)]
        [TestCase(AdvertisingConsentStatus.Denied, true)]
        [TestCase(AdvertisingConsentStatus.Required, false)]
        [TestCase(AdvertisingConsentStatus.Unknown, false)]
        [TestCase(AdvertisingConsentStatus.Unavailable, false)]
        public void ResolutionMatchesAdvertisingGate(
            AdvertisingConsentStatus status,
            bool expected)
        {
            Assert.That(
                GoogleUmpAdvertisingConsentStateResolver.IsResolved(status),
                Is.EqualTo(expected));
        }

        private static AdvertisingConsentStatus Resolve(
            ConsentStatus status,
            bool canRequestAds)
        {
            return GoogleUmpAdvertisingConsentStateResolver.Resolve(
                status,
                canRequestAds);
        }
    }
}
