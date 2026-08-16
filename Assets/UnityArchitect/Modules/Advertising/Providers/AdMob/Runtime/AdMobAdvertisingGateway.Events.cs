using System;
using GoogleMobileAds.Api;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    internal sealed partial class AdMobAdvertisingGateway
    {
        private void RegisterBannerEvents(
            AdMobAdvertisingPlacement placement,
            BannerView ad)
        {
            ad.OnAdPaid += value => _mainThread.Post(
                () => HandlePaid(placement, ad.GetResponseInfo(), value));
            ad.OnAdImpressionRecorded += () =>
                _mainThread.Post(
                    () => HandleImpression(placement, ad.GetResponseInfo()));
            ad.OnAdClicked += () => _mainThread.Post(
                () => HandleClick(placement, ad.GetResponseInfo()));
            ad.OnAdFullScreenContentOpened += () =>
                _mainThread.Post(
                    () => HandleFullScreenOpened(
                        placement,
                        ad.GetResponseInfo()));
            ad.OnAdFullScreenContentClosed += () =>
                _mainThread.Post(
                    () => HandleDisplayOverlayClosed(
                        placement,
                        ad.GetResponseInfo()));
        }

        private void RegisterNativeEvents(
            AdMobAdvertisingPlacement placement,
            NativeOverlayAd ad)
        {
            ad.OnAdPaid += value => _mainThread.Post(
                () => HandlePaid(placement, ad.GetResponseInfo(), value));
            ad.OnAdImpressionRecorded += () =>
                _mainThread.Post(
                    () => HandleImpression(placement, ad.GetResponseInfo()));
            ad.OnAdClicked += () => _mainThread.Post(
                () => HandleClick(placement, ad.GetResponseInfo()));
            ad.OnAdFullScreenContentOpened += () =>
                _mainThread.Post(
                    () => HandleFullScreenOpened(
                        placement,
                        ad.GetResponseInfo()));
            ad.OnAdFullScreenContentClosed += () =>
                _mainThread.Post(
                    () => HandleDisplayOverlayClosed(
                        placement,
                        ad.GetResponseInfo()));
        }

        private void RegisterInterstitialEvents(
            AdMobAdvertisingPlacement placement,
            InterstitialAd ad)
        {
            ad.OnAdPaid += value => _mainThread.Post(
                () => HandlePaid(placement, ad.GetResponseInfo(), value));
            ad.OnAdImpressionRecorded += () =>
                _mainThread.Post(
                    () => HandleImpression(placement, ad.GetResponseInfo()));
            ad.OnAdClicked += () => _mainThread.Post(
                () => HandleClick(placement, ad.GetResponseInfo()));
            ad.OnAdFullScreenContentOpened += () =>
                _mainThread.Post(
                    () => HandleFullScreenOpened(
                        placement,
                        ad.GetResponseInfo()));
            ad.OnAdFullScreenContentClosed += () =>
                _mainThread.Post(
                    () => HandleFullScreenClosed(
                        placement,
                        ad.GetResponseInfo()));
            ad.OnAdFullScreenContentFailed += error =>
                _mainThread.Post(
                    () => HandleFullScreenFailed(
                        placement,
                        ad.GetResponseInfo(),
                        error));
        }

        private void RegisterRewardedEvents(
            AdMobAdvertisingPlacement placement,
            RewardedAd ad)
        {
            ad.OnAdPaid += value => _mainThread.Post(
                () => HandlePaid(placement, ad.GetResponseInfo(), value));
            ad.OnAdImpressionRecorded += () =>
                _mainThread.Post(
                    () => HandleImpression(placement, ad.GetResponseInfo()));
            ad.OnAdClicked += () => _mainThread.Post(
                () => HandleClick(placement, ad.GetResponseInfo()));
            ad.OnAdFullScreenContentOpened += () =>
                _mainThread.Post(
                    () => HandleFullScreenOpened(
                        placement,
                        ad.GetResponseInfo()));
            ad.OnAdFullScreenContentClosed += () =>
                _mainThread.Post(
                    () => HandleFullScreenClosed(
                        placement,
                        ad.GetResponseInfo()));
            ad.OnAdFullScreenContentFailed += error =>
                _mainThread.Post(
                    () => HandleFullScreenFailed(
                        placement,
                        ad.GetResponseInfo(),
                        error));
        }

        private void RegisterRewardedInterstitialEvents(
            AdMobAdvertisingPlacement placement,
            RewardedInterstitialAd ad)
        {
            ad.OnAdPaid += value => _mainThread.Post(
                () => HandlePaid(placement, ad.GetResponseInfo(), value));
            ad.OnAdImpressionRecorded += () =>
                _mainThread.Post(
                    () => HandleImpression(placement, ad.GetResponseInfo()));
            ad.OnAdClicked += () => _mainThread.Post(
                () => HandleClick(placement, ad.GetResponseInfo()));
            ad.OnAdFullScreenContentOpened += () =>
                _mainThread.Post(
                    () => HandleFullScreenOpened(
                        placement,
                        ad.GetResponseInfo()));
            ad.OnAdFullScreenContentClosed += () =>
                _mainThread.Post(
                    () => HandleFullScreenClosed(
                        placement,
                        ad.GetResponseInfo()));
            ad.OnAdFullScreenContentFailed += error =>
                _mainThread.Post(
                    () => HandleFullScreenFailed(
                        placement,
                        ad.GetResponseInfo(),
                        error));
        }

        private void RegisterAppOpenEvents(
            AdMobAdvertisingPlacement placement,
            AppOpenAd ad)
        {
            ad.OnAdPaid += value => _mainThread.Post(
                () => HandlePaid(placement, ad.GetResponseInfo(), value));
            ad.OnAdImpressionRecorded += () =>
                _mainThread.Post(
                    () => HandleImpression(placement, ad.GetResponseInfo()));
            ad.OnAdClicked += () => _mainThread.Post(
                () => HandleClick(placement, ad.GetResponseInfo()));
            ad.OnAdFullScreenContentOpened += () =>
                _mainThread.Post(
                    () => HandleFullScreenOpened(
                        placement,
                        ad.GetResponseInfo()));
            ad.OnAdFullScreenContentClosed += () =>
                _mainThread.Post(
                    () => HandleFullScreenClosed(
                        placement,
                        ad.GetResponseInfo()));
            ad.OnAdFullScreenContentFailed += error =>
                _mainThread.Post(
                    () => HandleFullScreenFailed(
                        placement,
                        ad.GetResponseInfo(),
                        error));
        }

        private void HandleImpression(
            AdMobAdvertisingPlacement placement,
            ResponseInfo response)
        {
            AdMobAdEvent value = CreateAdEvent(placement, response);
            InvokeSafely(AdImpressionRecorded, value);
            InvokeSafely(
                ImpressionRecorded,
                new AdvertisingImpression(
                    placement.Definition.Id,
                    placement.Definition.FormatKey,
                    placement.Definition.Behavior,
                    ProviderId,
                    value.MediationAdapterClassName));
        }

        private void HandleClick(
            AdMobAdvertisingPlacement placement,
            ResponseInfo response)
        {
            AdMobAdEvent value = CreateAdEvent(placement, response);
            InvokeSafely(AdClicked, value);
            InvokeSafely(
                ClickRecorded,
                new AdvertisingClick(
                    placement.Definition.Id,
                    placement.Definition.FormatKey,
                    placement.Definition.Behavior,
                    ProviderId,
                    value.MediationAdapterClassName));
        }

        private void HandlePaid(
            AdMobAdvertisingPlacement placement,
            ResponseInfo response,
            AdValue paid)
        {
            if (paid == null)
            {
                return;
            }

            AdMobAdEvent source = CreateAdEvent(placement, response);
            InvokeSafely(
                AdPaid,
                new AdMobAdPaidEvent(
                    source,
                    paid.Value,
                    paid.CurrencyCode,
                    paid.Precision.ToString()));

            try
            {
                InvokeSafely(
                    RevenuePaid,
                    new AdvertisingRevenue(
                        placement.Definition.Id,
                        placement.Definition.FormatKey,
                        placement.Definition.Behavior,
                        ProviderId,
                        source.MediationAdapterClassName,
                        paid.Value / 1000000m,
                        paid.CurrencyCode,
                        ResolvePrecision(paid.Precision)));
            }
            catch (ArgumentException)
            {
                // Invalid vendor currency metadata must not break callbacks.
            }
        }

        private void HandleFullScreenOpened(
            AdMobAdvertisingPlacement placement,
            ResponseInfo response)
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                if (!placement.Definition.IsDisplay)
                {
                    placement.Availability = AdvertisingAvailability.Showing;
                }
            }

            InvokeSafely(
                AdFullScreenContentOpened,
                CreateAdEvent(placement, response));
            NotifyChanged();
        }

        private void HandleDisplayOverlayClosed(
            AdMobAdvertisingPlacement placement,
            ResponseInfo response) =>
            InvokeSafely(
                AdFullScreenContentClosed,
                CreateAdEvent(placement, response));

        private void HandleFullScreenClosed(
            AdMobAdvertisingPlacement placement,
            ResponseInfo response)
        {
            AdMobPendingShow pending;
            lock (_sync)
            {
                if (_disposed ||
                    _pendingShow == null ||
                    !ReferenceEquals(_pendingShow.Placement, placement))
                {
                    return;
                }

                pending = _pendingShow;
                _pendingShow = null;
                placement.Availability = AdvertisingAvailability.Unavailable;
            }

            InvokeSafely(
                AdFullScreenContentClosed,
                CreateAdEvent(placement, response));
            pending.Completion.TrySetResult(
                new AdvertisingShowResult(
                    pending.Request.RequestId,
                    placement.Definition.Id,
                    pending.RewardEarned
                        ? AdvertisingShowStatus.RewardEarned
                        : AdvertisingShowStatus.Completed));
            DestroyFullScreenAd(placement);
            NotifyChanged();
            StartReload(placement);
        }

        private void HandleFullScreenFailed(
            AdMobAdvertisingPlacement placement,
            ResponseInfo response,
            AdError error)
        {
            AdMobPendingShow pending;
            string message = error?.GetMessage() ??
                             "Google Mobile Ads failed to open full-screen content.";
            lock (_sync)
            {
                if (_disposed ||
                    _pendingShow == null ||
                    !ReferenceEquals(_pendingShow.Placement, placement))
                {
                    return;
                }

                pending = _pendingShow;
                _pendingShow = null;
                placement.Availability = AdvertisingAvailability.Unavailable;
                _lastError = message;
            }

            AdMobAdErrorEvent value = CreateErrorEvent(
                placement,
                response,
                error,
                message);
            InvokeSafely(AdFullScreenContentFailed, value);
            ReportFailure(
                new AdvertisingFailure(
                    placement.Definition.Id,
                    ProviderId,
                    AdvertisingFailureStage.Show,
                    value.ErrorCode.ToString(),
                    message,
                    true));
            pending.Completion.TrySetResult(
                new AdvertisingShowResult(
                    pending.Request.RequestId,
                    placement.Definition.Id,
                    AdvertisingShowStatus.Failed,
                    message));
            DestroyFullScreenAd(placement);
            NotifyChanged();
            StartReload(placement);
        }

        private void HandleReward(
            AdMobAdvertisingPlacement placement,
            ResponseInfo response,
            Reward reward)
        {
            lock (_sync)
            {
                if (_pendingShow != null &&
                    ReferenceEquals(_pendingShow.Placement, placement))
                {
                    _pendingShow.RewardEarned = true;
                }
            }

            AdMobAdEvent source = CreateAdEvent(placement, response);
            InvokeSafely(
                UserEarnedReward,
                new AdMobRewardEvent(
                    source,
                    reward?.Type,
                    reward?.Amount ?? 0d));
        }

        private static AdMobAdEvent CreateAdEvent(
            AdMobAdvertisingPlacement placement,
            ResponseInfo response) =>
            new(
                placement.Definition.Id,
                placement.Definition.FormatKey,
                placement.AdUnitId,
                response?.GetResponseId(),
                response?.GetMediationAdapterClassName());

        private static AdMobAdErrorEvent CreateErrorEvent(
            AdMobAdvertisingPlacement placement,
            LoadAdError error,
            string message) =>
            CreateErrorEvent(
                placement,
                error?.GetResponseInfo(),
                error,
                message);

        private static AdMobAdErrorEvent CreateErrorEvent(
            AdMobAdvertisingPlacement placement,
            ResponseInfo response,
            AdError error,
            string message) =>
            new(
                CreateAdEvent(placement, response),
                error?.GetCode() ?? -1,
                error?.GetDomain(),
                message);

        private static AdvertisingRevenuePrecision ResolvePrecision(
            AdValue.PrecisionType value)
        {
            switch (value)
            {
                case AdValue.PrecisionType.Estimated:
                    return AdvertisingRevenuePrecision.Estimated;
                case AdValue.PrecisionType.PublisherProvided:
                    return AdvertisingRevenuePrecision.PublisherDefined;
                case AdValue.PrecisionType.Precise:
                    return AdvertisingRevenuePrecision.Exact;
                default:
                    return AdvertisingRevenuePrecision.Unknown;
            }
        }
    }
}
