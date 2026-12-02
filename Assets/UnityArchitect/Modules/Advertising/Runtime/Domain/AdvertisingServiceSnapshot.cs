using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingServiceSnapshot
    {
        public AdvertisingServiceState State { get; }
        public AdvertisingConsentStatus ConsentStatus { get; }
        public bool CanRequestAds { get; }
        public bool IsFullScreenShowing { get; }
        public IReadOnlyList<AdvertisingPlacementSnapshot> Placements { get; }
        public string LastError { get; }

        public AdvertisingServiceSnapshot(
            AdvertisingServiceState state,
            AdvertisingConsentStatus consentStatus,
            bool canRequestAds,
            bool isFullScreenShowing,
            IReadOnlyList<AdvertisingPlacementSnapshot> placements,
            string lastError = null)
        {
            if (!Enum.IsDefined(typeof(AdvertisingServiceState), state))
            {
                throw new ArgumentOutOfRangeException(nameof(state));
            }

            if (!Enum.IsDefined(typeof(AdvertisingConsentStatus), consentStatus))
            {
                throw new ArgumentOutOfRangeException(nameof(consentStatus));
            }

            State = state;
            ConsentStatus = consentStatus;
            CanRequestAds = canRequestAds;
            IsFullScreenShowing = isFullScreenShowing;
            Placements = AdvertisingSnapshotCopy.Placements(placements);
            LastError = lastError ?? string.Empty;
        }

        public bool TryGetPlacement(string placementId, out AdvertisingPlacementSnapshot placement)
        {
            placement = null;

            if (string.IsNullOrWhiteSpace(placementId))
            {
                return false;
            }

            string normalized = placementId.Trim();

            for (int index = 0; index < Placements.Count; index++)
            {
                AdvertisingPlacementSnapshot candidate = Placements[index];

                if (string.Equals(candidate.Id, normalized, StringComparison.Ordinal))
                {
                    placement = candidate;
                    return true;
                }
            }

            return false;
        }
    }
}
