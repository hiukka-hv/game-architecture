using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Advertising
{
    public sealed partial class AdvertisingGatewayRouter
    {
        private AdvertisingGatewaySnapshot CreateSnapshotLocked()
        {
            bool anyInitialized = false;
            bool anyCanRequest = false;
            bool degraded = false;
            AdvertisingConsentStatus consent =
                AdvertisingConsentStatus.NotRequired;
            var placements = new List<AdvertisingPlacementSnapshot>(_routeByPlacementId.Count);
            var errors = new List<string>();

            for (int routeIndex = 0;
                 routeIndex < _routes.Length;
                 routeIndex++)
            {
                RouteState state = _routes[routeIndex];
                AdvertisingGatewaySnapshot snapshot = state.Snapshot;
                anyInitialized |= snapshot.IsInitialized;
                anyCanRequest |= snapshot.CanRequestAds;
                degraded |= snapshot.IsDegraded || !snapshot.IsInitialized;
                consent = MergeConsent(consent, snapshot.ConsentStatus);

                if (!string.IsNullOrWhiteSpace(snapshot.LastError))
                {
                    errors.Add(snapshot.LastError);
                }

                for (int placementIndex = 0;
                     placementIndex < state.Route.Placements.Count;
                     placementIndex++)
                {
                    AdvertisingPlacementDefinition definition =
                        state.Route.Placements[placementIndex];
                    placements.Add(
                        FindPlacementSnapshot(snapshot, definition.Id) ??
                        new AdvertisingPlacementSnapshot(
                            definition.Id,
                            definition.Format,
                            AdvertisingAvailability.Unavailable,
                            false));
                }
            }

            return new AdvertisingGatewaySnapshot(
                anyInitialized,
                degraded,
                consent,
                anyCanRequest,
                placements,
                string.Join(" | ", errors));
        }

        private static AdvertisingPlacementSnapshot FindPlacementSnapshot(
            AdvertisingGatewaySnapshot snapshot,
            string placementId)
        {
            for (int index = 0; index < snapshot.Placements.Count; index++)
            {
                AdvertisingPlacementSnapshot candidate = snapshot.Placements[index];

                if (string.Equals(candidate.Id, placementId, StringComparison.Ordinal))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static AdvertisingConsentStatus MergeConsent(
            AdvertisingConsentStatus current,
            AdvertisingConsentStatus next)
        {
            return ConsentPriority(next) > ConsentPriority(current)
                ? next
                : current;
        }

        private static int ConsentPriority(AdvertisingConsentStatus status)
        {
            switch (status)
            {
                case AdvertisingConsentStatus.Required:
                    return 6;
                case AdvertisingConsentStatus.Unknown:
                    return 5;
                case AdvertisingConsentStatus.Unavailable:
                    return 4;
                case AdvertisingConsentStatus.Denied:
                    return 3;
                case AdvertisingConsentStatus.Obtained:
                    return 2;
                default:
                    return 1;
            }
        }
    }
}
