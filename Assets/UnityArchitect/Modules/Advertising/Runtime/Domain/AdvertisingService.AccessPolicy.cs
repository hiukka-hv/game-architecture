using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    internal sealed partial class AdvertisingService
    {
        private void HandleAccessPolicyChanged()
        {
            bool shouldStart;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _accessPolicyRefreshRequested = true;
                shouldStart = !_accessPolicyRefreshRunning;

                if (shouldStart)
                {
                    _accessPolicyRefreshRunning = true;
                }
            }

            if (shouldStart)
            {
                _ = ObserveFailureAsync(RefreshBlockedBannersAsync());
            }
        }

        private async Task RefreshBlockedBannersAsync()
        {
            while (true)
            {
                AdvertisingPlacementDefinition[] visibleBanners;

                lock (_sync)
                {
                    if (_disposed)
                    {
                        _accessPolicyRefreshRunning = false;
                        return;
                    }

                    _accessPolicyRefreshRequested = false;
                    visibleBanners = GetVisibleBannersLocked();
                }

                for (int index = 0; index < visibleBanners.Length; index++)
                {
                    AdvertisingPlacementDefinition placement =
                        visibleBanners[index];
                    AdvertisingAccessDecision decision =
                        _accessPolicy.Evaluate(placement);

                    if (decision.Allowed)
                    {
                        continue;
                    }

                    try
                    {
                        await SetBannerVisibleAsync(
                                placement.Id,
                                false,
                                _lifetime.Token)
                            .ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                        when (_lifetime.IsCancellationRequested)
                    {
                        return;
                    }
                    catch
                    {
                        // A later policy change or explicit hide can retry.
                    }
                }

                lock (_sync)
                {
                    if (_disposed || !_accessPolicyRefreshRequested)
                    {
                        _accessPolicyRefreshRunning = false;
                        return;
                    }
                }
            }
        }

        private AdvertisingPlacementDefinition[] GetVisibleBannersLocked()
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
                    !placement.IsBanner)
                {
                    continue;
                }

                visible.Add(placement);
            }

            return visible.ToArray();
        }
    }
}
