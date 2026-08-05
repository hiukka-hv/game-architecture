using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingGatewaySnapshot
    {
        public bool IsInitialized { get; }
        public bool IsDegraded { get; }
        public AdvertisingConsentStatus ConsentStatus { get; }
        public bool CanRequestAds { get; }
        public IReadOnlyList<AdvertisingPlacementSnapshot> Placements { get; }
        public string LastError { get; }

        public AdvertisingGatewaySnapshot(
            bool isInitialized,
            bool isDegraded,
            AdvertisingConsentStatus consentStatus,
            bool canRequestAds,
            IReadOnlyList<AdvertisingPlacementSnapshot> placements,
            string lastError = null)
        {
            if (!Enum.IsDefined(
                    typeof(AdvertisingConsentStatus),
                    consentStatus))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(consentStatus));
            }

            IsInitialized = isInitialized;
            IsDegraded = isDegraded;
            ConsentStatus = consentStatus;
            CanRequestAds = canRequestAds;
            Placements = AdvertisingSnapshotCopy.Placements(placements);
            LastError = lastError ?? string.Empty;
        }

        public static AdvertisingGatewaySnapshot Uninitialized()
        {
            return new AdvertisingGatewaySnapshot(
                false,
                false,
                AdvertisingConsentStatus.Unknown,
                false,
                Array.Empty<AdvertisingPlacementSnapshot>());
        }
    }
}
