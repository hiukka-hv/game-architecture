using System;

namespace UnityArchitect.Systems.Advertising
{
    internal sealed partial class AdvertisingService
    {
        private void HandleGatewayChanged(AdvertisingGatewaySnapshot snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            AdvertisingServiceSnapshot serviceSnapshot;
            bool recovered;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                bool wasDegraded = _state == AdvertisingServiceState.Degraded;
                _gatewaySnapshot = snapshot;

                if (_state == AdvertisingServiceState.Ready ||
                    _state == AdvertisingServiceState.Degraded)
                {
                    UpdateOperationalStateLocked();
                }
                recovered = wasDegraded && _state == AdvertisingServiceState.Ready;
                serviceSnapshot = CreateSnapshotLocked();
            }

            NotifyChanged(serviceSnapshot);

            if (recovered)
            {
                // The preload after initialization was refused while degraded; loaded placements skip this one.
                _ = ObserveFailureAsync(RunAutoPreloadAsync());
            }
        }

        private void HandleImpressionRecorded(AdvertisingImpression value)
        {
            if (IsKnownTelemetry(value?.PlacementId, value?.FormatKey, value?.Behavior))
            {
                InvokeIfAlive(ImpressionRecorded, value);
            }
        }

        private void HandleRevenuePaid(AdvertisingRevenue value)
        {
            if (IsKnownTelemetry(value?.PlacementId, value?.FormatKey, value?.Behavior))
            {
                InvokeIfAlive(RevenuePaid, value);
            }
        }

        private void HandleClickRecorded(AdvertisingClick value)
        {
            if (IsKnownTelemetry(value?.PlacementId, value?.FormatKey, value?.Behavior))
            {
                InvokeIfAlive(ClickRecorded, value);
            }
        }

        private void HandleFailureReported(AdvertisingFailure value)
        {
            if (value == null ||
                (value.PlacementId.Length > 0 &&
                 !_placementById.ContainsKey(value.PlacementId)))
            {
                return;
            }

            InvokeIfAlive(FailureReported, value);
        }

        private bool IsKnownTelemetry(string placementId, string formatKey, AdvertisingBehavior? behavior)
        {
            return placementId != null &&
                   formatKey != null &&
                   behavior.HasValue &&
                   _placementById.TryGetValue(
                       placementId,
                       out AdvertisingPlacementDefinition placement) &&
                   string.Equals(
                       placement.FormatKey,
                       formatKey,
                       StringComparison.Ordinal) &&
                   placement.Behavior == behavior.Value;
        }

        private void HandleConsentChanged(AdvertisingConsentSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            AdvertisingServiceSnapshot serviceSnapshot;
            bool shouldRefreshDisplays;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _consentSnapshot = snapshot;

                if (_state == AdvertisingServiceState.Ready ||
                    _state == AdvertisingServiceState.Degraded)
                {
                    UpdateOperationalStateLocked();
                }

                shouldRefreshDisplays = !CanRequestAdsLocked();
                serviceSnapshot = CreateSnapshotLocked();
            }

            NotifyChanged(serviceSnapshot);

            if (shouldRefreshDisplays)
            {
                RequestDisplayReconciliation();
            }
        }
    }
}
