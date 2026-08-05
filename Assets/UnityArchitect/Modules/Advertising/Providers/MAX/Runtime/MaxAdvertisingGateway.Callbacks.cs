using System;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed partial class MaxAdvertisingGateway
    {
        private void SubscribeCallbacks()
        {
            MaxSdkCallbacks.OnSdkInitializedEvent += HandleSdkInitialized;

            MaxSdkCallbacks.Interstitial.OnAdLoadedEvent +=
                HandleInterstitialLoaded;
            MaxSdkCallbacks.Interstitial.OnAdLoadFailedEvent +=
                HandleInterstitialLoadFailed;
            MaxSdkCallbacks.Interstitial.OnAdDisplayedEvent +=
                HandleInterstitialDisplayed;
            MaxSdkCallbacks.Interstitial.OnAdDisplayFailedEvent +=
                HandleInterstitialDisplayFailed;
            MaxSdkCallbacks.Interstitial.OnAdHiddenEvent +=
                HandleInterstitialHidden;
            MaxSdkCallbacks.Interstitial.OnAdRevenuePaidEvent +=
                HandleInterstitialRevenuePaid;

            MaxSdkCallbacks.Rewarded.OnAdLoadedEvent += HandleRewardedLoaded;
            MaxSdkCallbacks.Rewarded.OnAdLoadFailedEvent +=
                HandleRewardedLoadFailed;
            MaxSdkCallbacks.Rewarded.OnAdDisplayedEvent +=
                HandleRewardedDisplayed;
            MaxSdkCallbacks.Rewarded.OnAdDisplayFailedEvent +=
                HandleRewardedDisplayFailed;
            MaxSdkCallbacks.Rewarded.OnAdReceivedRewardEvent +=
                HandleRewardedReceivedReward;
            MaxSdkCallbacks.Rewarded.OnAdHiddenEvent += HandleRewardedHidden;
            MaxSdkCallbacks.Rewarded.OnAdRevenuePaidEvent +=
                HandleRewardedRevenuePaid;

            MaxSdkCallbacks.AppOpen.OnAdLoadedEvent += HandleAppOpenLoaded;
            MaxSdkCallbacks.AppOpen.OnAdLoadFailedEvent +=
                HandleAppOpenLoadFailed;
            MaxSdkCallbacks.AppOpen.OnAdDisplayedEvent +=
                HandleAppOpenDisplayed;
            MaxSdkCallbacks.AppOpen.OnAdDisplayFailedEvent +=
                HandleAppOpenDisplayFailed;
            MaxSdkCallbacks.AppOpen.OnAdHiddenEvent += HandleAppOpenHidden;
            MaxSdkCallbacks.AppOpen.OnAdRevenuePaidEvent +=
                HandleAppOpenRevenuePaid;

            MaxSdkCallbacks.Banner.OnAdLoadedEvent += HandleBannerLoaded;
            MaxSdkCallbacks.Banner.OnAdLoadFailedEvent +=
                HandleBannerLoadFailed;
            MaxSdkCallbacks.Banner.OnAdRevenuePaidEvent +=
                HandleBannerRevenuePaid;

            MaxSdkCallbacks.MRec.OnAdLoadedEvent += HandleMRecLoaded;
            MaxSdkCallbacks.MRec.OnAdLoadFailedEvent += HandleMRecLoadFailed;
            MaxSdkCallbacks.MRec.OnAdRevenuePaidEvent +=
                HandleMRecRevenuePaid;
        }

        private void UnsubscribeCallbacks()
        {
            MaxSdkCallbacks.OnSdkInitializedEvent -= HandleSdkInitialized;

            MaxSdkCallbacks.Interstitial.OnAdLoadedEvent -=
                HandleInterstitialLoaded;
            MaxSdkCallbacks.Interstitial.OnAdLoadFailedEvent -=
                HandleInterstitialLoadFailed;
            MaxSdkCallbacks.Interstitial.OnAdDisplayedEvent -=
                HandleInterstitialDisplayed;
            MaxSdkCallbacks.Interstitial.OnAdDisplayFailedEvent -=
                HandleInterstitialDisplayFailed;
            MaxSdkCallbacks.Interstitial.OnAdHiddenEvent -=
                HandleInterstitialHidden;
            MaxSdkCallbacks.Interstitial.OnAdRevenuePaidEvent -=
                HandleInterstitialRevenuePaid;

            MaxSdkCallbacks.Rewarded.OnAdLoadedEvent -= HandleRewardedLoaded;
            MaxSdkCallbacks.Rewarded.OnAdLoadFailedEvent -=
                HandleRewardedLoadFailed;
            MaxSdkCallbacks.Rewarded.OnAdDisplayedEvent -=
                HandleRewardedDisplayed;
            MaxSdkCallbacks.Rewarded.OnAdDisplayFailedEvent -=
                HandleRewardedDisplayFailed;
            MaxSdkCallbacks.Rewarded.OnAdReceivedRewardEvent -=
                HandleRewardedReceivedReward;
            MaxSdkCallbacks.Rewarded.OnAdHiddenEvent -= HandleRewardedHidden;
            MaxSdkCallbacks.Rewarded.OnAdRevenuePaidEvent -=
                HandleRewardedRevenuePaid;

            MaxSdkCallbacks.AppOpen.OnAdLoadedEvent -= HandleAppOpenLoaded;
            MaxSdkCallbacks.AppOpen.OnAdLoadFailedEvent -=
                HandleAppOpenLoadFailed;
            MaxSdkCallbacks.AppOpen.OnAdDisplayedEvent -=
                HandleAppOpenDisplayed;
            MaxSdkCallbacks.AppOpen.OnAdDisplayFailedEvent -=
                HandleAppOpenDisplayFailed;
            MaxSdkCallbacks.AppOpen.OnAdHiddenEvent -= HandleAppOpenHidden;
            MaxSdkCallbacks.AppOpen.OnAdRevenuePaidEvent -=
                HandleAppOpenRevenuePaid;

            MaxSdkCallbacks.Banner.OnAdLoadedEvent -= HandleBannerLoaded;
            MaxSdkCallbacks.Banner.OnAdLoadFailedEvent -=
                HandleBannerLoadFailed;
            MaxSdkCallbacks.Banner.OnAdRevenuePaidEvent -=
                HandleBannerRevenuePaid;

            MaxSdkCallbacks.MRec.OnAdLoadedEvent -= HandleMRecLoaded;
            MaxSdkCallbacks.MRec.OnAdLoadFailedEvent -= HandleMRecLoadFailed;
            MaxSdkCallbacks.MRec.OnAdRevenuePaidEvent -=
                HandleMRecRevenuePaid;
        }

        private void HandleInterstitialLoaded(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchLoaded(adUnitId, AdvertisingFormat.Interstitial);

        private void HandleRewardedLoaded(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchLoaded(adUnitId, AdvertisingFormat.Rewarded);

        private void HandleAppOpenLoaded(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchLoaded(adUnitId, AdvertisingFormat.AppOpen);

        private void HandleBannerLoaded(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchLoaded(adUnitId, AdvertisingFormat.Banner);

        private void HandleMRecLoaded(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchLoaded(adUnitId, AdvertisingFormat.MediumRectangle);

        private void HandleInterstitialLoadFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error) =>
            DispatchLoadFailed(
                adUnitId,
                AdvertisingFormat.Interstitial,
                error);

        private void HandleRewardedLoadFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error) =>
            DispatchLoadFailed(
                adUnitId,
                AdvertisingFormat.Rewarded,
                error);

        private void HandleAppOpenLoadFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error) =>
            DispatchLoadFailed(
                adUnitId,
                AdvertisingFormat.AppOpen,
                error);

        private void HandleBannerLoadFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error) =>
            DispatchLoadFailed(adUnitId, AdvertisingFormat.Banner, error);

        private void HandleMRecLoadFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error) =>
            DispatchLoadFailed(
                adUnitId,
                AdvertisingFormat.MediumRectangle,
                error);

        private void HandleInterstitialDisplayed(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchDisplayed(
                adUnitId,
                AdvertisingFormat.Interstitial,
                adInfo);

        private void HandleRewardedDisplayed(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchDisplayed(
                adUnitId,
                AdvertisingFormat.Rewarded,
                adInfo);

        private void HandleAppOpenDisplayed(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchDisplayed(
                adUnitId,
                AdvertisingFormat.AppOpen,
                adInfo);

        private void HandleInterstitialHidden(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchHidden(adUnitId, AdvertisingFormat.Interstitial);

        private void HandleRewardedHidden(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchHidden(adUnitId, AdvertisingFormat.Rewarded);

        private void HandleAppOpenHidden(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchHidden(adUnitId, AdvertisingFormat.AppOpen);

        private void HandleInterstitialDisplayFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchDisplayFailed(
                adUnitId,
                AdvertisingFormat.Interstitial,
                error);

        private void HandleRewardedDisplayFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchDisplayFailed(
                adUnitId,
                AdvertisingFormat.Rewarded,
                error);

        private void HandleAppOpenDisplayFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchDisplayFailed(
                adUnitId,
                AdvertisingFormat.AppOpen,
                error);

        private void HandleRewardedReceivedReward(
            string adUnitId,
            MaxSdkBase.Reward reward,
            MaxSdkBase.AdInfo adInfo)
        {
            DispatchToMainThread(
                () => MarkRewardEarnedMainThread(adUnitId));
        }

        private void HandleInterstitialRevenuePaid(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchRevenue(adUnitId, AdvertisingFormat.Interstitial, adInfo);

        private void HandleRewardedRevenuePaid(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchRevenue(adUnitId, AdvertisingFormat.Rewarded, adInfo);

        private void HandleAppOpenRevenuePaid(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchRevenue(adUnitId, AdvertisingFormat.AppOpen, adInfo);

        private void HandleBannerRevenuePaid(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchRevenue(adUnitId, AdvertisingFormat.Banner, adInfo);

        private void HandleMRecRevenuePaid(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            DispatchRevenue(
                adUnitId,
                AdvertisingFormat.MediumRectangle,
                adInfo);

        private void DispatchLoaded(
            string adUnitId,
            AdvertisingFormat format)
        {
            DispatchToMainThread(
                () => HandleLoadedMainThread(adUnitId, format));
        }

        private void DispatchLoadFailed(
            string adUnitId,
            AdvertisingFormat format,
            MaxSdkBase.ErrorInfo error)
        {
            string message = error?.Message;
            DispatchToMainThread(
                () => HandleLoadFailedMainThread(
                    adUnitId,
                    format,
                    message));
        }

        private void DispatchDisplayed(
            string adUnitId,
            AdvertisingFormat format,
            MaxSdkBase.AdInfo adInfo)
        {
            string network = adInfo?.NetworkName;
            DispatchToMainThread(
                () => HandleDisplayedMainThread(
                    adUnitId,
                    format,
                    network));
        }

        private void DispatchHidden(
            string adUnitId,
            AdvertisingFormat format)
        {
            DispatchToMainThread(
                () => HandleHiddenMainThread(adUnitId, format));
        }

        private void DispatchDisplayFailed(
            string adUnitId,
            AdvertisingFormat format,
            MaxSdkBase.ErrorInfo error)
        {
            string message = error?.Message;
            DispatchToMainThread(
                () => HandleDisplayFailedMainThread(
                    adUnitId,
                    format,
                    message));
        }

        private void DispatchRevenue(
            string adUnitId,
            AdvertisingFormat format,
            MaxSdkBase.AdInfo adInfo)
        {
            string network = adInfo?.NetworkName;
            double revenue = adInfo?.Revenue ?? -1d;
            DispatchToMainThread(
                () => HandleRevenueMainThread(
                    adUnitId,
                    format,
                    network,
                    revenue));
        }

        private void HandleLoadedMainThread(
            string adUnitId,
            AdvertisingFormat format)
        {
            MaxAdvertisingPlacement placement;

            lock (_sync)
            {
                if (!TryGetPlacementLocked(adUnitId, format, out placement))
                {
                    return;
                }

                placement.Availability = AdvertisingAvailability.Ready;
                placement.RetryAttempt = 0;
                placement.RetryGeneration++;
                _lastError = string.Empty;
            }

            if (placement.Definition.IsBanner && !placement.IsVisible)
            {
                try
                {
                    HideAdViewMainThread(placement);
                }
                catch (Exception exception)
                {
                    lock (_sync)
                    {
                        _lastError = exception.Message;
                    }
                }
            }

            NotifyChanged();
        }

        private void HandleLoadFailedMainThread(
            string adUnitId,
            AdvertisingFormat format,
            string message)
        {
            MaxAdvertisingPlacement placement;
            bool shouldRetry;

            lock (_sync)
            {
                if (!TryGetPlacementLocked(adUnitId, format, out placement))
                {
                    return;
                }

                _lastError = string.IsNullOrEmpty(message)
                    ? $"MAX failed to load '{placement.Definition.Id}'."
                    : message;
                shouldRetry = !placement.Definition.IsBanner ||
                              !placement.IsVisible;
                placement.Availability = shouldRetry
                    ? AdvertisingAvailability.Unavailable
                    : AdvertisingAvailability.Ready;
            }

            NotifyChanged();

            if (shouldRetry)
            {
                ScheduleRetry(placement);
            }
        }

        private void HandleDisplayedMainThread(
            string adUnitId,
            AdvertisingFormat format,
            string network)
        {
            AdvertisingImpression impression;

            lock (_sync)
            {
                if (!TryGetActiveShowLocked(
                        adUnitId,
                        format,
                        out MaxAdvertisingPendingShow pendingShow))
                {
                    return;
                }

                impression = new AdvertisingImpression(
                    pendingShow.Placement.Definition.Id,
                    format,
                    network);
            }

            InvokeSafely(ImpressionRecorded, impression);
        }

        private void MarkRewardEarnedMainThread(string adUnitId)
        {
            lock (_sync)
            {
                if (TryGetActiveShowLocked(
                        adUnitId,
                        AdvertisingFormat.Rewarded,
                        out MaxAdvertisingPendingShow pendingShow))
                {
                    pendingShow.RewardEarned = true;
                }
            }
        }

        private void HandleHiddenMainThread(
            string adUnitId,
            AdvertisingFormat format)
        {
            MaxAdvertisingPendingShow pendingShow;

            lock (_sync)
            {
                if (!TryGetActiveShowLocked(
                        adUnitId,
                        format,
                        out pendingShow))
                {
                    return;
                }

                _pendingShow = null;
                pendingShow.Placement.Availability =
                    AdvertisingAvailability.Unavailable;
            }

            pendingShow.Completion.TrySetResult(
                CreateShowResult(
                    pendingShow,
                    pendingShow.RewardEarned
                        ? AdvertisingShowStatus.RewardEarned
                        : AdvertisingShowStatus.Completed));
            NotifyChanged();
            TryBeginLoadMainThread(pendingShow.Placement, true);
        }

        private void HandleDisplayFailedMainThread(
            string adUnitId,
            AdvertisingFormat format,
            string message)
        {
            MaxAdvertisingPendingShow pendingShow;

            lock (_sync)
            {
                if (!TryGetActiveShowLocked(
                        adUnitId,
                        format,
                        out pendingShow))
                {
                    return;
                }

                _pendingShow = null;
                pendingShow.Placement.Availability =
                    AdvertisingAvailability.Unavailable;
                _lastError = string.IsNullOrEmpty(message)
                    ? $"MAX failed to display " +
                      $"'{pendingShow.Placement.Definition.Id}'."
                    : message;
            }

            pendingShow.Completion.TrySetResult(
                CreateShowResult(
                    pendingShow,
                    AdvertisingShowStatus.Failed,
                    _lastError));
            NotifyChanged();
            TryBeginLoadMainThread(pendingShow.Placement, true);
        }

        private void HandleRevenueMainThread(
            string adUnitId,
            AdvertisingFormat format,
            string network,
            double revenue)
        {
            MaxAdvertisingPlacement placement;

            lock (_sync)
            {
                if (!TryGetPlacementLocked(adUnitId, format, out placement))
                {
                    return;
                }
            }

            if (placement.Definition.IsBanner)
            {
                InvokeSafely(
                    ImpressionRecorded,
                    new AdvertisingImpression(
                        placement.Definition.Id,
                        format,
                        network));
            }

            if (double.IsNaN(revenue) ||
                double.IsInfinity(revenue) ||
                revenue < 0d)
            {
                return;
            }

            try
            {
                InvokeSafely(
                    RevenuePaid,
                    new AdvertisingRevenue(
                        placement.Definition.Id,
                        format,
                        network,
                        checked((decimal)revenue),
                        "USD"));
            }
            catch (OverflowException)
            {
                // Ignore invalid vendor revenue instead of breaking callbacks.
            }
        }

        private bool TryGetPlacementLocked(
            string adUnitId,
            AdvertisingFormat format,
            out MaxAdvertisingPlacement placement)
        {
            placement = null;

            return !_disposed &&
                   !string.IsNullOrEmpty(adUnitId) &&
                   _placementByAdUnitId.TryGetValue(adUnitId, out placement) &&
                   placement.Definition.Format == format;
        }

        private bool TryGetActiveShowLocked(
            string adUnitId,
            AdvertisingFormat format,
            out MaxAdvertisingPendingShow pendingShow)
        {
            pendingShow = _pendingShow;

            return pendingShow != null &&
                   pendingShow.Placement.AdUnitId == adUnitId &&
                   pendingShow.Placement.Definition.Format == format;
        }
    }
}
