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

            if (!Enum.IsDefined(
                    typeof(AdvertisingConsentStatus),
                    consentStatus))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(consentStatus));
            }

            State = state;
            ConsentStatus = consentStatus;
            CanRequestAds = canRequestAds;
            IsFullScreenShowing = isFullScreenShowing;
            Placements = AdvertisingSnapshotCopy.Placements(placements);
            LastError = lastError ?? string.Empty;
        }

        public bool TryGetPlacement(
            string placementId,
            out AdvertisingPlacementSnapshot placement)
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

                if (string.Equals(
                        candidate.Id,
                        normalized,
                        StringComparison.Ordinal))
                {
                    placement = candidate;
                    return true;
                }
            }

            return false;
        }
    }

    internal static class AdvertisingSnapshotCopy
    {
        public static IReadOnlyList<AdvertisingPlacementSnapshot> Placements(
            IReadOnlyList<AdvertisingPlacementSnapshot> placements)
        {
            if (placements == null || placements.Count == 0)
            {
                return Array.Empty<AdvertisingPlacementSnapshot>();
            }

            AdvertisingPlacementSnapshot[] copy =
                new AdvertisingPlacementSnapshot[placements.Count];

            for (int index = 0; index < placements.Count; index++)
            {
                copy[index] = placements[index]
                    ?? throw new ArgumentException(
                        $"Advertising placement snapshot at index {index} is null.",
                        nameof(placements));
            }

            return Array.AsReadOnly(copy);
        }
    }
}
