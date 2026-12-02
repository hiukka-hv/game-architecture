using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    internal sealed partial class AdvertisingService
    {
        private void HandleAccessPolicyChanged()
        {
            RequestDisplayReconciliation();
        }

        private void RequestDisplayReconciliation()
        {
            bool shouldStart;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _displayRefreshRequested = true;
                shouldStart = !_displayRefreshRunning;

                if (shouldStart)
                {
                    _displayRefreshRunning = true;
                    BeginWorkerLocked();
                }
            }

            if (shouldStart)
            {
                _ = ObserveFailureAsync(RefreshBlockedDisplaysAsync());
            }
        }

        private async Task RefreshBlockedDisplaysAsync()
        {
            try
            {
                await RefreshBlockedDisplaysCoreAsync().ConfigureAwait(false);
            }
            finally
            {
                EndWorker();
            }
        }

        private async Task RefreshBlockedDisplaysCoreAsync()
        {
            while (true)
            {
                AdvertisingPlacementDefinition[] visibleDisplays;

                lock (_sync)
                {
                    if (_disposed)
                    {
                        _displayRefreshRunning = false;
                        return;
                    }

                    _displayRefreshRequested = false;
                    visibleDisplays = GetVisibleDisplaysLocked();
                }

                for (int index = 0; index < visibleDisplays.Length; index++)
                {
                    if (!await HideDisplayIfBlockedAsync(visibleDisplays[index]).ConfigureAwait(false))
                    {
                        return;
                    }
                }

                AdvertisingServiceSnapshot snapshot;

                lock (_sync)
                {
                    snapshot = _disposed ? null : CreateSnapshotLocked();
                }

                if (snapshot != null)
                {
                    NotifyChanged(snapshot);
                }

                lock (_sync)
                {
                    if (_disposed || !_displayRefreshRequested)
                    {
                        _displayRefreshRunning = false;
                        return;
                    }
                }
            }
        }

        // Hides the display when access is now denied; false means the worker must stop (disposed or cancelled).
        private async Task<bool> HideDisplayIfBlockedAsync(AdvertisingPlacementDefinition placement)
        {
            AdvertisingAccessDecision policyDecision =
                EvaluateAccessPolicy(placement, AdvertisingAccessOperation.Present);
            AdvertisingAccessDecision decision;

            lock (_sync)
            {
                if (_disposed)
                {
                    _displayRefreshRunning = false;
                    return false;
                }

                decision = EvaluateBaseAccessLocked(placement, policyDecision);
            }

            if (decision.Allowed)
            {
                return true;
            }

            try
            {
                await SetDisplayVisibleAsync(placement.Id, false, _lifetimeToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_lifetimeToken.IsCancellationRequested)
            {
                lock (_sync)
                {
                    _displayRefreshRunning = false;
                }

                return false;
            }
            catch
            {
                // A later policy change or explicit hide can retry.
            }

            return true;
        }

        private AdvertisingPlacementDefinition[] GetVisibleDisplaysLocked()
        {
            var visible = new List<AdvertisingPlacementDefinition>();

            for (int index = 0;
                 index < _gatewaySnapshot.Placements.Count;
                 index++)
            {
                AdvertisingPlacementSnapshot snapshot =
                    _gatewaySnapshot.Placements[index];

                if (!snapshot.IsVisible ||
                    !_placementById.TryGetValue(
                        snapshot.Id,
                        out AdvertisingPlacementDefinition placement) ||
                    !placement.IsDisplay)
                {
                    continue;
                }

                visible.Add(placement);
            }

            return visible.ToArray();
        }
    }
}
