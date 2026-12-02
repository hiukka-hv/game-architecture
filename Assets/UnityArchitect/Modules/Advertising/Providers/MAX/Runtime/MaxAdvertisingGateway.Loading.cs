using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using static UnityArchitect.Core.Async.TaskCancellation;
using Cysharp.Threading.Tasks;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed partial class MaxAdvertisingGateway
    {
        private void BeginLoadMainThread(MaxAdvertisingPlacement placement, bool resetRetry)
        {
            lock (_sync)
            {
                if (!CanLoadLocked(placement))
                {
                    return;
                }

                if (resetRetry)
                {
                    placement.RetryAttempt = 0;
                    placement.RetryGeneration++;
                }

                placement.Availability = AdvertisingAvailability.Loading;
                _lastError = string.Empty;
            }

            int generation = placement.RetryGeneration;
            NotifyChanged();
            lock (_sync)
            {
                if (!CanLoadLocked(placement) || placement.RetryGeneration != generation ||
                    placement.Availability != AdvertisingAvailability.Loading)
                {
                    if (!_disposed && placement.RetryGeneration == generation && placement.Availability == AdvertisingAvailability.Loading)
                    {
                        placement.Availability = AdvertisingAvailability.Unavailable;
                    }
                    return;
                }
            }

            switch (placement.Definition.Format)
            {
                case AdvertisingFormat.Interstitial:
                    MaxSdk.LoadInterstitial(placement.AdUnitId);
                    break;
                case AdvertisingFormat.Rewarded:
                    MaxSdk.LoadRewardedAd(placement.AdUnitId);
                    break;
                case AdvertisingFormat.AppOpen:
                    MaxSdk.LoadAppOpenAd(placement.AdUnitId);
                    break;
                case AdvertisingFormat.Banner:
                    RecreateBannerMainThread(placement);
                    break;
                case AdvertisingFormat.MediumRectangle:
                    RecreateMRecMainThread(placement);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        private bool CanLoadLocked(MaxAdvertisingPlacement placement)
        {
            return !_disposed &&
                _isInitialized &&
                _canRequestAds &&
                placement.Definition.Enabled &&
                IsRegisteredLocked(placement);
        }

        // True while this exact placement instance is still the one registered under its id.
        private bool IsRegisteredLocked(MaxAdvertisingPlacement placement)
        {
            return _placementById.TryGetValue(placement.Definition.Id, out MaxAdvertisingPlacement current) &&
                ReferenceEquals(current, placement);
        }

        private void TryBeginLoadMainThread(MaxAdvertisingPlacement placement, bool resetRetry)
        {
            lock (_sync)
            {
                if (!CanLoadLocked(placement) ||
                    placement.Availability == AdvertisingAvailability.Loading ||
                    placement.Availability == AdvertisingAvailability.Showing)
                {
                    return;
                }
            }

            try
            {
                BeginLoadMainThread(placement, resetRetry);
            }
            catch (Exception exception)
            {
                HandleLoadStartFailure(placement, exception);
            }
        }

        private void HandleLoadStartFailure(MaxAdvertisingPlacement placement, Exception exception)
        {
            lock (_sync)
            {
                if (_disposed || !IsRegisteredLocked(placement))
                {
                    return;
                }

                placement.Availability = AdvertisingAvailability.Unavailable;
                _lastError = exception?.Message ??
                    "MAX failed to start loading an ad.";
            }

            NotifyChanged();
            MaxAdvertisingRetryDecision retry = ScheduleRetry(placement);
            ReportFailure(
                new AdvertisingFailure(
                    placement.Definition.Id,
                    ProviderKey,
                    AdvertisingFailureStage.Load,
                    exception?.GetType().Name,
                    _lastError,
                    retry.Scheduled,
                    retry.Attempt,
                    retry.DelaySeconds));
        }
    }
}
