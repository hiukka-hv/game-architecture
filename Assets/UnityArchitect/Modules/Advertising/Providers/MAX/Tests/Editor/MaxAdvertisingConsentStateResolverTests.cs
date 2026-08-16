using NUnit.Framework;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX.Tests
{
    public sealed class MaxAdvertisingConsentStateResolverTests
    {
        [Test]
        public void MissingSdkConfigurationIsUnavailable()
        {
            Assert.That(
                Resolve(
                    false,
                    MaxAdvertisingConsentGeography.Unknown,
                    false,
                    false,
                    false),
                Is.EqualTo(AdvertisingConsentStatus.Unavailable));
        }

        [Test]
        public void OtherGeographyDoesNotRequireConsent()
        {
            Assert.That(
                Resolve(
                    true,
                    MaxAdvertisingConsentGeography.Other,
                    false,
                    false,
                    false),
                Is.EqualTo(AdvertisingConsentStatus.NotRequired));
        }

        [Test]
        public void GdprWithSupportedCmpAndNoDecisionIsRequired()
        {
            Assert.That(
                Resolve(
                    true,
                    MaxAdvertisingConsentGeography.Gdpr,
                    false,
                    true,
                    false),
                Is.EqualTo(AdvertisingConsentStatus.Required));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MissingDecisionWithoutApplicableCmpIsUnknown(
            bool hasSupportedCmp)
        {
            Assert.That(
                Resolve(
                    true,
                    MaxAdvertisingConsentGeography.Unknown,
                    false,
                    hasSupportedCmp,
                    false),
                Is.EqualTo(AdvertisingConsentStatus.Unknown));
        }

        [Test]
        public void GdprWithoutSupportedCmpIsUnknown()
        {
            Assert.That(
                Resolve(
                    true,
                    MaxAdvertisingConsentGeography.Gdpr,
                    false,
                    false,
                    false),
                Is.EqualTo(AdvertisingConsentStatus.Unknown));
        }

        [TestCase(true, AdvertisingConsentStatus.Obtained)]
        [TestCase(false, AdvertisingConsentStatus.Denied)]
        public void ExplicitDecisionIsResolved(
            bool hasUserConsent,
            AdvertisingConsentStatus expected)
        {
            AdvertisingConsentStatus status = Resolve(
                true,
                MaxAdvertisingConsentGeography.Gdpr,
                true,
                true,
                hasUserConsent);

            Assert.That(status, Is.EqualTo(expected));
            Assert.That(
                MaxAdvertisingConsentStateResolver.IsResolved(status),
                Is.True);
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
                MaxAdvertisingConsentStateResolver.IsResolved(status),
                Is.EqualTo(expected));
        }

        private static AdvertisingConsentStatus Resolve(
            bool hasConfiguration,
            MaxAdvertisingConsentGeography geography,
            bool isUserConsentSet,
            bool hasSupportedCmp,
            bool hasUserConsent)
        {
            return MaxAdvertisingConsentStateResolver.Resolve(
                hasConfiguration,
                geography,
                isUserConsentSet,
                hasSupportedCmp,
                hasUserConsent);
        }
    }
}
