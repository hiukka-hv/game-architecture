using System;
using GoogleMobileAds.Ump.Api;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    internal static class GoogleUmpAdvertisingConsentStateResolver
    {
        internal static AdvertisingConsentStatus Resolve(
            ConsentStatus consentStatus,
            bool canRequestAds)
        {
            if (consentStatus == ConsentStatus.NotRequired)
            {
                return AdvertisingConsentStatus.NotRequired;
            }

            if (canRequestAds)
            {
                return AdvertisingConsentStatus.Obtained;
            }

            return consentStatus == ConsentStatus.Required
                ? AdvertisingConsentStatus.Required
                : AdvertisingConsentStatus.Unknown;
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
