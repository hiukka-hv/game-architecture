using System;

namespace UnityArchitect.Systems.Advertising
{
    internal sealed partial class AdvertisingService
    {
        private AdvertisingServiceSnapshot CreateSnapshotLocked()
        {
            var placements =
                new AdvertisingPlacementSnapshot[_placements.Count];

            for (int index = 0; index < _placements.Count; index++)
            {
                AdvertisingPlacementDefinition definition =
                    _placements[index];
                AdvertisingPlacementSnapshot gatewayPlacement = null;

                for (int snapshotIndex = 0;
                     snapshotIndex < _gatewaySnapshot.Placements.Count;
                     snapshotIndex++)
                {
                    AdvertisingPlacementSnapshot candidate =
                        _gatewaySnapshot.Placements[snapshotIndex];

                    if (string.Equals(candidate.Id, definition.Id, StringComparison.Ordinal))
                    {
                        gatewayPlacement = candidate;
                        break;
                    }
                }

                bool removed = _removedPlacementIds.Contains(definition.Id);
                AdvertisingAvailability availability = gatewayPlacement == null
                    ? AdvertisingAvailability.Unavailable
                    : gatewayPlacement.Availability;
                bool visible = gatewayPlacement != null &&
                               gatewayPlacement.IsVisible &&
                               !removed;
                AdvertisingUnavailableReason reason = removed
                    ? AdvertisingUnavailableReason.Removed
                    : ResolveUnavailableReasonLocked(availability);

                placements[index] = new AdvertisingPlacementSnapshot(
                    definition.Id,
                    definition.FormatKey,
                    definition.Behavior,
                    availability,
                    visible,
                    removed,
                    reason);
            }

            return new AdvertisingServiceSnapshot(
                _state,
                EffectiveConsentStatusLocked(),
                CanRequestAdsLocked(),
                !string.IsNullOrEmpty(_activeFullScreenRequestId),
                placements,
                _lastError);
        }

        private AdvertisingUnavailableReason ResolveUnavailableReasonLocked(AdvertisingAvailability availability)
        {
            if (!IsOperationalLocked())
            {
                return AdvertisingUnavailableReason.NotInitialized;
            }

            if (!CanRequestAdsLocked())
            {
                return AdvertisingUnavailableReason.ConsentBlocked;
            }

            return availability == AdvertisingAvailability.Unavailable
                ? AdvertisingUnavailableReason.ProviderUnavailable
                : availability == AdvertisingAvailability.Unknown ||
                  availability == AdvertisingAvailability.Loading
                    ? AdvertisingUnavailableReason.NotLoaded
                    : AdvertisingUnavailableReason.None;
        }

        private void UpdateOperationalStateLocked()
        {
            bool consentAllowsAdvertising = ConsentAllowsAdvertisingLocked();
            bool ready = _gatewaySnapshot.IsInitialized &&
                         !_gatewaySnapshot.IsDegraded &&
                         _gatewaySnapshot.CanRequestAds &&
                         consentAllowsAdvertising;

            _state = ready
                ? AdvertisingServiceState.Ready
                : AdvertisingServiceState.Degraded;
            _lastError = consentAllowsAdvertising
                ? _gatewaySnapshot.LastError
                : ResolveConsentErrorLocked();
        }

        private bool CanRequestAdsLocked()
        {
            return !_disposed && ConsentAllowsAdvertisingLocked() &&
                   _gatewaySnapshot.CanRequestAds;
        }

        private bool ConsentAllowsAdvertisingLocked()
        {
            return _consent == null ||
                   (_consentSnapshot != null &&
                    _consentSnapshot.CanInitializeAdvertising);
        }

        private AdvertisingConsentStatus EffectiveConsentStatusLocked()
        {
            return _consent == null
                ? _gatewaySnapshot.ConsentStatus
                : _consentSnapshot?.Status ??
                  AdvertisingConsentStatus.Unknown;
        }

        private string ResolveConsentErrorLocked()
        {
            if (!string.IsNullOrWhiteSpace(_consentSnapshot?.LastError))
            {
                return _consentSnapshot.LastError;
            }

            return "Advertising consent does not allow ad requests.";
        }
    }
}
