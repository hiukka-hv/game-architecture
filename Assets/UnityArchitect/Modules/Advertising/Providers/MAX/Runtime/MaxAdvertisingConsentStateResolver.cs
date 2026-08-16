using System;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal enum MaxAdvertisingConsentGeography
    {
        Unknown = 0,
        Gdpr = 1,
        Other = 2
    }

    internal static class MaxAdvertisingConsentStateResolver
    {
        internal static AdvertisingConsentStatus Resolve(
            bool hasConfiguration,
            MaxAdvertisingConsentGeography geography,
            bool isUserConsentSet,
            bool hasSupportedCmp,
            bool hasUserConsent)
        {
            if (!hasConfiguration)
            {
                return AdvertisingConsentStatus.Unavailable;
            }

            if (geography == MaxAdvertisingConsentGeography.Other)
            {
                return AdvertisingConsentStatus.NotRequired;
            }

            if (!isUserConsentSet)
            {
                return geography == MaxAdvertisingConsentGeography.Gdpr &&
                       hasSupportedCmp
                    ? AdvertisingConsentStatus.Required
                    : AdvertisingConsentStatus.Unknown;
            }

            return hasUserConsent
                ? AdvertisingConsentStatus.Obtained
                : AdvertisingConsentStatus.Denied;
        }

        internal static bool IsResolved(AdvertisingConsentStatus status)
        {
            if (!Enum.IsDefined(typeof(AdvertisingConsentStatus), status))
            {
                throw new ArgumentOutOfRangeException(nameof(status));
            }

            return status == AdvertisingConsentStatus.NotRequired ||
                   status == AdvertisingConsentStatus.Obtained ||
                   status == AdvertisingConsentStatus.Denied;
        }
    }
}
