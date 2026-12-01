using System;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed partial class MaxAdvertisingGateway
    {
        private void SubscribeCallbacks()
        {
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
            MaxSdkCallbacks.Interstitial.OnAdClickedEvent +=
                HandleInterstitialClicked;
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
            MaxSdkCallbacks.Rewarded.OnAdClickedEvent += HandleRewardedClicked;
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
            MaxSdkCallbacks.AppOpen.OnAdClickedEvent += HandleAppOpenClicked;
            MaxSdkCallbacks.AppOpen.OnAdRevenuePaidEvent +=
                HandleAppOpenRevenuePaid;

            MaxSdkCallbacks.Banner.OnAdLoadedEvent += HandleBannerLoaded;
            MaxSdkCallbacks.Banner.OnAdLoadFailedEvent +=
                HandleBannerLoadFailed;
            MaxSdkCallbacks.Banner.OnAdClickedEvent += HandleBannerClicked;
            MaxSdkCallbacks.Banner.OnAdRevenuePaidEvent +=
                HandleBannerRevenuePaid;
            MaxSdkCallbacks.Banner.OnAdExpandedEvent += HandleBannerExpanded;
            MaxSdkCallbacks.Banner.OnAdCollapsedEvent += HandleBannerCollapsed;

            MaxSdkCallbacks.MRec.OnAdLoadedEvent += HandleMRecLoaded;
            MaxSdkCallbacks.MRec.OnAdLoadFailedEvent += HandleMRecLoadFailed;
            MaxSdkCallbacks.MRec.OnAdClickedEvent += HandleMRecClicked;
            MaxSdkCallbacks.MRec.OnAdRevenuePaidEvent +=
                HandleMRecRevenuePaid;
            MaxSdkCallbacks.MRec.OnAdExpandedEvent += HandleMRecExpanded;
            MaxSdkCallbacks.MRec.OnAdCollapsedEvent += HandleMRecCollapsed;
        }

        private void UnsubscribeCallbacks()
        {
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
            MaxSdkCallbacks.Interstitial.OnAdClickedEvent -=
                HandleInterstitialClicked;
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
            MaxSdkCallbacks.Rewarded.OnAdClickedEvent -= HandleRewardedClicked;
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
            MaxSdkCallbacks.AppOpen.OnAdClickedEvent -= HandleAppOpenClicked;
            MaxSdkCallbacks.AppOpen.OnAdRevenuePaidEvent -=
                HandleAppOpenRevenuePaid;

            MaxSdkCallbacks.Banner.OnAdLoadedEvent -= HandleBannerLoaded;
            MaxSdkCallbacks.Banner.OnAdLoadFailedEvent -=
                HandleBannerLoadFailed;
            MaxSdkCallbacks.Banner.OnAdClickedEvent -= HandleBannerClicked;
            MaxSdkCallbacks.Banner.OnAdRevenuePaidEvent -=
                HandleBannerRevenuePaid;
            MaxSdkCallbacks.Banner.OnAdExpandedEvent -= HandleBannerExpanded;
            MaxSdkCallbacks.Banner.OnAdCollapsedEvent -= HandleBannerCollapsed;

            MaxSdkCallbacks.MRec.OnAdLoadedEvent -= HandleMRecLoaded;
            MaxSdkCallbacks.MRec.OnAdLoadFailedEvent -= HandleMRecLoadFailed;
            MaxSdkCallbacks.MRec.OnAdClickedEvent -= HandleMRecClicked;
            MaxSdkCallbacks.MRec.OnAdRevenuePaidEvent -=
                HandleMRecRevenuePaid;
            MaxSdkCallbacks.MRec.OnAdExpandedEvent -= HandleMRecExpanded;
            MaxSdkCallbacks.MRec.OnAdCollapsedEvent -= HandleMRecCollapsed;
        }

        private void HandleInterstitialLoaded(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(
                AdLoaded,
                adUnitId,
                AdvertisingFormat.Interstitial,
                adInfo);
            DispatchLoaded(adUnitId, AdvertisingFormat.Interstitial);
        }

        private void HandleRewardedLoaded(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(
                AdLoaded,
                adUnitId,
                AdvertisingFormat.Rewarded,
                adInfo);
            DispatchLoaded(adUnitId, AdvertisingFormat.Rewarded);
        }

        private void HandleAppOpenLoaded(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(
                AdLoaded,
                adUnitId,
                AdvertisingFormat.AppOpen,
                adInfo);
            DispatchLoaded(adUnitId, AdvertisingFormat.AppOpen);
        }

        private void HandleBannerLoaded(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(
                AdLoaded,
                adUnitId,
                AdvertisingFormat.Banner,
                adInfo);
            DispatchLoaded(adUnitId, AdvertisingFormat.Banner);
        }

        private void HandleMRecLoaded(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(
                AdLoaded,
                adUnitId,
                AdvertisingFormat.MediumRectangle,
                adInfo);
            DispatchLoaded(adUnitId, AdvertisingFormat.MediumRectangle);
        }

        private void HandleInterstitialLoadFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error)
        {
            PublishErrorEvent(
                AdLoadFailed,
                adUnitId,
                AdvertisingFormat.Interstitial,
                error);
            DispatchLoadFailed(
                adUnitId,
                AdvertisingFormat.Interstitial,
                error);
        }

        private void HandleRewardedLoadFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error)
        {
            PublishErrorEvent(
                AdLoadFailed,
                adUnitId,
                AdvertisingFormat.Rewarded,
                error);
            DispatchLoadFailed(
                adUnitId,
                AdvertisingFormat.Rewarded,
                error);
        }

        private void HandleAppOpenLoadFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error)
        {
            PublishErrorEvent(
                AdLoadFailed,
                adUnitId,
                AdvertisingFormat.AppOpen,
                error);
            DispatchLoadFailed(
                adUnitId,
                AdvertisingFormat.AppOpen,
                error);
        }

        private void HandleBannerLoadFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error)
        {
            PublishErrorEvent(
                AdLoadFailed,
                adUnitId,
                AdvertisingFormat.Banner,
                error);
            DispatchLoadFailed(adUnitId, AdvertisingFormat.Banner, error);
        }

        private void HandleMRecLoadFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error)
        {
            PublishErrorEvent(
                AdLoadFailed,
                adUnitId,
                AdvertisingFormat.MediumRectangle,
                error);
            DispatchLoadFailed(
                adUnitId,
                AdvertisingFormat.MediumRectangle,
                error);
        }

        private void HandleInterstitialDisplayed(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(
                AdDisplayed,
                adUnitId,
                AdvertisingFormat.Interstitial,
                adInfo);
            DispatchDisplayed(
                adUnitId,
                AdvertisingFormat.Interstitial,
                adInfo);
        }

        private void HandleRewardedDisplayed(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(
                AdDisplayed,
                adUnitId,
                AdvertisingFormat.Rewarded,
                adInfo);
            DispatchDisplayed(
                adUnitId,
                AdvertisingFormat.Rewarded,
                adInfo);
        }

        private void HandleAppOpenDisplayed(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(
                AdDisplayed,
                adUnitId,
                AdvertisingFormat.AppOpen,
                adInfo);
            DispatchDisplayed(
                adUnitId,
                AdvertisingFormat.AppOpen,
                adInfo);
        }

        private void HandleInterstitialHidden(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(
                AdHidden,
                adUnitId,
                AdvertisingFormat.Interstitial,
                adInfo);
            DispatchHidden(adUnitId, AdvertisingFormat.Interstitial);
        }

        private void HandleRewardedHidden(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(
                AdHidden,
                adUnitId,
                AdvertisingFormat.Rewarded,
                adInfo);
            DispatchHidden(adUnitId, AdvertisingFormat.Rewarded);
        }

        private void HandleAppOpenHidden(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(
                AdHidden,
                adUnitId,
                AdvertisingFormat.AppOpen,
                adInfo);
            DispatchHidden(adUnitId, AdvertisingFormat.AppOpen);
        }

        private void HandleInterstitialDisplayFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishErrorEvent(
                AdDisplayFailed,
                adUnitId,
                AdvertisingFormat.Interstitial,
                error,
                adInfo);
            DispatchDisplayFailed(
                adUnitId,
                AdvertisingFormat.Interstitial,
                error);
        }

        private void HandleRewardedDisplayFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishErrorEvent(
                AdDisplayFailed,
                adUnitId,
                AdvertisingFormat.Rewarded,
                error,
                adInfo);
            DispatchDisplayFailed(
                adUnitId,
                AdvertisingFormat.Rewarded,
                error);
        }

        private void HandleAppOpenDisplayFailed(
            string adUnitId,
            MaxSdkBase.ErrorInfo error,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishErrorEvent(
                AdDisplayFailed,
                adUnitId,
                AdvertisingFormat.AppOpen,
                error,
                adInfo);
            DispatchDisplayFailed(
                adUnitId,
                AdvertisingFormat.AppOpen,
                error);
        }

        private void HandleRewardedReceivedReward(
            string adUnitId,
            MaxSdkBase.Reward reward,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishRewardEvent(adUnitId, reward, adInfo);
            MaxAdvertisingPendingShow owner = CaptureShowOwner(adUnitId, AdvertisingFormat.Rewarded);
            DispatchToMainThread(() => MarkRewardEarnedMainThread(adUnitId, owner));
        }

        private void HandleInterstitialClicked(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(
                AdClicked,
                adUnitId,
                AdvertisingFormat.Interstitial,
                adInfo);
            DispatchClick(
                adUnitId,
                AdvertisingFormat.Interstitial,
                adInfo);
        }

        private void HandleRewardedClicked(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(AdClicked, adUnitId, AdvertisingFormat.Rewarded, adInfo);
            DispatchClick(adUnitId, AdvertisingFormat.Rewarded, adInfo);
        }

        private void HandleAppOpenClicked(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(AdClicked, adUnitId, AdvertisingFormat.AppOpen, adInfo);
            DispatchClick(adUnitId, AdvertisingFormat.AppOpen, adInfo);
        }

        private void HandleBannerClicked(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(AdClicked, adUnitId, AdvertisingFormat.Banner, adInfo);
            DispatchClick(adUnitId, AdvertisingFormat.Banner, adInfo);
        }

        private void HandleMRecClicked(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishAdEvent(
                AdClicked,
                adUnitId,
                AdvertisingFormat.MediumRectangle,
                adInfo);
            DispatchClick(
                adUnitId,
                AdvertisingFormat.MediumRectangle,
                adInfo);
        }

        private void HandleInterstitialRevenuePaid(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishRevenueEvent(adUnitId, AdvertisingFormat.Interstitial, adInfo);
            DispatchRevenue(adUnitId, AdvertisingFormat.Interstitial, adInfo);
        }

        private void HandleRewardedRevenuePaid(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishRevenueEvent(adUnitId, AdvertisingFormat.Rewarded, adInfo);
            DispatchRevenue(adUnitId, AdvertisingFormat.Rewarded, adInfo);
        }

        private void HandleAppOpenRevenuePaid(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishRevenueEvent(adUnitId, AdvertisingFormat.AppOpen, adInfo);
            DispatchRevenue(adUnitId, AdvertisingFormat.AppOpen, adInfo);
        }

        private void HandleBannerRevenuePaid(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishRevenueEvent(adUnitId, AdvertisingFormat.Banner, adInfo);
            DispatchRevenue(adUnitId, AdvertisingFormat.Banner, adInfo);
        }

        private void HandleMRecRevenuePaid(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo)
        {
            PublishRevenueEvent(
                adUnitId,
                AdvertisingFormat.MediumRectangle,
                adInfo);
            DispatchRevenue(
                adUnitId,
                AdvertisingFormat.MediumRectangle,
                adInfo);
        }

        private void HandleBannerExpanded(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            PublishAdEvent(
                AdExpanded,
                adUnitId,
                AdvertisingFormat.Banner,
                adInfo);

        private void HandleBannerCollapsed(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            PublishAdEvent(
                AdCollapsed,
                adUnitId,
                AdvertisingFormat.Banner,
                adInfo);

        private void HandleMRecExpanded(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            PublishAdEvent(
                AdExpanded,
                adUnitId,
                AdvertisingFormat.MediumRectangle,
                adInfo);

        private void HandleMRecCollapsed(
            string adUnitId,
            MaxSdkBase.AdInfo adInfo) =>
            PublishAdEvent(
                AdCollapsed,
                adUnitId,
                AdvertisingFormat.MediumRectangle,
                adInfo);

        private void DispatchLoaded(
            string adUnitId,
            AdvertisingFormat format)
        {
            if (TryCaptureLoadOwner(adUnitId, format, out MaxAdvertisingPlacement owner, out int generation))
            {
                DispatchToMainThread(() => HandleLoadedMainThread(adUnitId, format, owner, generation));
            }
        }

        private void DispatchLoadFailed(
            string adUnitId,
            AdvertisingFormat format,
            MaxSdkBase.ErrorInfo error)
        {
            string message = error?.Message;
            string errorCode = error?.Code.ToString();
            if (TryCaptureLoadOwner(adUnitId, format, out MaxAdvertisingPlacement owner, out int generation))
            {
                DispatchToMainThread(() => HandleLoadFailedMainThread(adUnitId, format, errorCode, message, owner, generation));
            }
        }

        private void DispatchDisplayed(
            string adUnitId,
            AdvertisingFormat format,
            MaxSdkBase.AdInfo adInfo)
        {
            string network = adInfo?.NetworkName;
            MaxAdvertisingPendingShow owner = CaptureShowOwner(adUnitId, format);
            DispatchToMainThread(() => HandleDisplayedMainThread(adUnitId, format, network, owner));
        }

        private void DispatchHidden(
            string adUnitId,
            AdvertisingFormat format)
        {
            MaxAdvertisingPendingShow owner = CaptureShowOwner(adUnitId, format);
            DispatchToMainThread(() => HandleHiddenMainThread(adUnitId, format, owner));
        }

        private void DispatchDisplayFailed(
            string adUnitId,
            AdvertisingFormat format,
            MaxSdkBase.ErrorInfo error)
        {
            string message = error?.Message;
            string errorCode = error?.Code.ToString();
            MaxAdvertisingPendingShow owner = CaptureShowOwner(adUnitId, format);
            DispatchToMainThread(() => HandleDisplayFailedMainThread(adUnitId, format, errorCode, message, owner));
        }

        private void DispatchClick(
            string adUnitId,
            AdvertisingFormat format,
            MaxSdkBase.AdInfo adInfo)
        {
            string network = adInfo?.NetworkName;
            DispatchToMainThread(
                () => HandleClickMainThread(adUnitId, format, network));
        }

        private void DispatchRevenue(
            string adUnitId,
            AdvertisingFormat format,
            MaxSdkBase.AdInfo adInfo)
        {
            string network = adInfo?.NetworkName;
            double revenue = adInfo?.Revenue ?? -1d;
            string precision = adInfo?.RevenuePrecision;
            DispatchToMainThread(
                () => HandleRevenueMainThread(
                    adUnitId,
                    format,
                    network,
                    revenue,
                    precision));
        }

        private void HandleLoadedMainThread(string adUnitId, AdvertisingFormat format, MaxAdvertisingPlacement owner, int generation)
        {
            MaxAdvertisingPlacement placement;

            lock (_sync)
            {
                if (!TryGetPlacementLocked(adUnitId, format, out placement) || !ReferenceEquals(placement, owner) || !placement.AcceptsLoadCallback(generation))
                {
                    return;
                }

                placement.Availability = AdvertisingAvailability.Ready;
                placement.RetryAttempt = 0;
                placement.RetryGeneration++;
                _lastError = string.Empty;
            }

            if (placement.Definition.IsDisplay && !placement.IsVisible)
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

                    ReportFailure(
                        new AdvertisingFailure(
                            placement.Definition.Id,
                            ProviderKey,
                            AdvertisingFailureStage.Visibility,
                            exception.GetType().Name,
                            exception.Message));
                }
            }

            NotifyChanged();
        }

        private void HandleLoadFailedMainThread(string adUnitId, AdvertisingFormat format, string errorCode, string message, MaxAdvertisingPlacement owner, int generation)
        {
            MaxAdvertisingPlacement placement;
            bool shouldRetry;

            lock (_sync)
            {
                if (!TryGetPlacementLocked(adUnitId, format, out placement) || !ReferenceEquals(placement, owner) || !placement.AcceptsLoadCallback(generation))
                {
                    return;
                }

                _lastError = string.IsNullOrEmpty(message)
                    ? $"MAX failed to load '{placement.Definition.Id}'."
                    : message;
                shouldRetry = !placement.Definition.IsDisplay ||
                              !placement.IsVisible;
                placement.Availability = shouldRetry
                    ? AdvertisingAvailability.Unavailable
                    : AdvertisingAvailability.Ready;
            }

            NotifyChanged();

            MaxAdvertisingRetryDecision retry = shouldRetry
                ? ScheduleRetry(placement)
                : MaxAdvertisingRetryDecision.None;
            ReportFailure(
                new AdvertisingFailure(
                    placement.Definition.Id,
                    ProviderKey,
                    placement.Definition.IsDisplay && placement.IsVisible
                        ? AdvertisingFailureStage.Refresh
                        : AdvertisingFailureStage.Load,
                    errorCode,
                    _lastError,
                    retry.Scheduled,
                    retry.Attempt,
                    retry.DelaySeconds));
        }

        private void HandleDisplayedMainThread(
            string adUnitId,
            AdvertisingFormat format,
            string network, MaxAdvertisingPendingShow owner)
        {
            AdvertisingImpression impression;

            lock (_sync)
            {
                if (!TryGetActiveShowLocked(
                        adUnitId,
                        format, owner,
                        out MaxAdvertisingPendingShow pendingShow))
                {
                    return;
                }

                impression = new AdvertisingImpression(
                    pendingShow.Placement.Definition.Id,
                    pendingShow.Placement.Definition.FormatKey,
                    pendingShow.Placement.Definition.Behavior,
                    ProviderKey,
                    network);
            }

            InvokeSafely(ImpressionRecorded, impression);
        }

        private void MarkRewardEarnedMainThread(string adUnitId, MaxAdvertisingPendingShow owner)
        {
            lock (_sync)
            {
                if (TryGetActiveShowLocked(
                        adUnitId,
                        AdvertisingFormat.Rewarded, owner,
                        out MaxAdvertisingPendingShow pendingShow))
                {
                    pendingShow.RewardEarned = true;
                }
            }
        }

        private void HandleHiddenMainThread(string adUnitId, AdvertisingFormat format, MaxAdvertisingPendingShow owner)
        {
            MaxAdvertisingPendingShow pendingShow;

            lock (_sync)
            {
                if (!TryGetActiveShowLocked(
                        adUnitId,
                        format, owner,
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

        private void HandleDisplayFailedMainThread(string adUnitId, AdvertisingFormat format, string errorCode, string message, MaxAdvertisingPendingShow owner)
        {
            MaxAdvertisingPendingShow pendingShow;

            lock (_sync)
            {
                if (!TryGetActiveShowLocked(
                        adUnitId,
                        format, owner,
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
                    pendingShow.RewardEarned ? AdvertisingShowStatus.RewardEarned : AdvertisingShowStatus.Failed,
                    _lastError));
            ReportFailure(
                new AdvertisingFailure(
                    pendingShow.Placement.Definition.Id,
                    ProviderKey,
                    AdvertisingFailureStage.Show,
                    errorCode,
                    _lastError,
                    true));
            NotifyChanged();
            TryBeginLoadMainThread(pendingShow.Placement, true);
        }

        private void HandleClickMainThread(
            string adUnitId,
            AdvertisingFormat format,
            string network)
        {
            MaxAdvertisingPlacement placement;

            lock (_sync)
            {
                if (!TryGetPlacementLocked(adUnitId, format, out placement))
                {
                    return;
                }
            }

            InvokeSafely(
                ClickRecorded,
                new AdvertisingClick(
                    placement.Definition.Id,
                    placement.Definition.FormatKey,
                    placement.Definition.Behavior,
                    ProviderKey,
                    network));
        }

        private void HandleRevenueMainThread(
            string adUnitId,
            AdvertisingFormat format,
            string network,
            double revenue,
            string precision)
        {
            MaxAdvertisingPlacement placement;

            lock (_sync)
            {
                if (!TryGetPlacementLocked(adUnitId, format, out placement))
                {
                    return;
                }
            }

            if (placement.Definition.IsDisplay)
            {
                InvokeSafely(
                    ImpressionRecorded,
                    new AdvertisingImpression(
                        placement.Definition.Id,
                        placement.Definition.FormatKey,
                        placement.Definition.Behavior,
                        ProviderKey,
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
                        placement.Definition.FormatKey,
                        placement.Definition.Behavior,
                        ProviderKey,
                        network,
                        checked((decimal)revenue),
                        "USD",
                        ResolveRevenuePrecision(precision)));
            }
            catch (OverflowException)
            {
                // Ignore invalid vendor revenue instead of breaking callbacks.
            }
        }

        private static AdvertisingRevenuePrecision ResolveRevenuePrecision(
            string value)
        {
            switch (value?.Trim().ToLowerInvariant())
            {
                case "estimated":
                    return AdvertisingRevenuePrecision.Estimated;
                case "publisher_defined":
                    return AdvertisingRevenuePrecision.PublisherDefined;
                case "exact":
                    return AdvertisingRevenuePrecision.Exact;
                default:
                    return AdvertisingRevenuePrecision.Unknown;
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

        private bool TryCaptureLoadOwner(string adUnitId, AdvertisingFormat format, out MaxAdvertisingPlacement placement, out int generation)
        {
            lock (_sync)
            {
                generation = 0;
                if (!TryGetPlacementLocked(adUnitId, format, out placement))
                {
                    return false;
                }

                generation = placement.RetryGeneration;
                return placement.AcceptsLoadCallback(generation);
            }
        }

        private MaxAdvertisingPendingShow CaptureShowOwner(string adUnitId, AdvertisingFormat format)
        {
            lock (_sync)
            {
                return !_disposed && _pendingShow != null && _pendingShow.AcceptsCallback(_pendingShow, adUnitId, format)
                    ? _pendingShow : null;
            }
        }

        private bool TryGetActiveShowLocked(string adUnitId, AdvertisingFormat format, MaxAdvertisingPendingShow owner,
            out MaxAdvertisingPendingShow pendingShow)
        {
            pendingShow = _pendingShow;
            return !_disposed && pendingShow != null && pendingShow.AcceptsCallback(owner, adUnitId, format);
        }
    }
}
