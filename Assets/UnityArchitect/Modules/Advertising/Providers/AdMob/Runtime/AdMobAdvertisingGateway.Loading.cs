using System;
using System.Threading;
using System.Threading.Tasks;
using GoogleMobileAds.Api;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    internal sealed partial class AdMobAdvertisingGateway
    {
        public Task<AdvertisingOperationResult> PreloadAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            AdMobAdvertisingPlacement placement = RequirePlacement(placementId);
            Task<AdvertisingOperationResult> task;

            lock (_sync)
            {
                if (!_isInitialized || !_canRequestAds)
                {
                    return Task.FromResult(
                        FailedOperation(
                            placement,
                            "AdMob is not initialized or cannot request ads."));
                }

                if (placement.Availability == AdvertisingAvailability.Ready)
                {
                    return Task.FromResult(
                        CompletedOperation(placement, "AdMob ad is ready."));
                }

                if (placement.LoadCompletion == null ||
                    placement.LoadCompletion.Task.IsCompleted)
                {
                    placement.LoadCompletion =
                        new TaskCompletionSource<AdvertisingOperationResult>(
                            TaskCreationOptions.RunContinuationsAsynchronously);
                    placement.RetryAttempt = 0;
                    BeginLoadLocked(placement);
                }

                task = placement.LoadCompletion.Task;
            }

            NotifyChanged();
            return WaitForCallerAsync(task, cancellationToken);
        }

        private void BeginLoadLocked(AdMobAdvertisingPlacement placement)
        {
            placement.LoadGeneration++;
            placement.Availability = AdvertisingAvailability.Loading;
            int generation = placement.LoadGeneration;
            _mainThread.Post(
                () => BeginLoadMainThread(placement, generation));
        }

        private void BeginLoadMainThread(
            AdMobAdvertisingPlacement placement,
            int generation)
        {
            var request = new AdRequest();

            try
            {
                switch (placement.Definition.FormatKey)
                {
                    case "banner":
                        CreateBanner(placement, generation, request, false);
                        break;
                    case "mrec":
                        CreateBanner(placement, generation, request, true);
                        break;
                    case "interstitial":
                        InterstitialAd.Load(
                            placement.AdUnitId,
                            request,
                            (ad, error) => _mainThread.Post(
                                () => HandleInterstitialLoaded(
                                    placement,
                                    generation,
                                    ad,
                                    error)));
                        break;
                    case "rewarded":
                        RewardedAd.Load(
                            placement.AdUnitId,
                            request,
                            (ad, error) => _mainThread.Post(
                                () => HandleRewardedLoaded(
                                    placement,
                                    generation,
                                    ad,
                                    error)));
                        break;
                    case "rewarded_interstitial":
                        RewardedInterstitialAd.Load(
                            placement.AdUnitId,
                            request,
                            (ad, error) => _mainThread.Post(
                                () => HandleRewardedInterstitialLoaded(
                                    placement,
                                    generation,
                                    ad,
                                    error)));
                        break;
                    case "app_open":
                        AppOpenAd.Load(
                            placement.AdUnitId,
                            request,
                            (ad, error) => _mainThread.Post(
                                () => HandleAppOpenLoaded(
                                    placement,
                                    generation,
                                    ad,
                                    error)));
                        break;
                    case "native":
#if UNITY_IOS
                        HandleLoadFailed(
                            placement,
                            generation,
                            null,
                            "AdMob Native Overlay is supported only by the Android Next-Gen SDK.");
#else
                        NativeOverlayAd.Load(
                            placement.AdUnitId,
                            request,
                            new NativeAdOptions(),
                            (ad, error) => _mainThread.Post(
                                () => HandleNativeLoaded(
                                    placement,
                                    generation,
                                    ad,
                                    error)));
#endif
                        break;
                    default:
                        HandleLoadFailed(
                            placement,
                            generation,
                            null,
                            $"AdMob does not support format '{placement.Definition.FormatKey}'.");
                        break;
                }
            }
            catch (Exception exception)
            {
                HandleLoadFailed(
                    placement,
                    generation,
                    null,
                    exception.Message);
            }
        }

        private void CreateBanner(
            AdMobAdvertisingPlacement placement,
            int generation,
            AdRequest request,
            bool mediumRectangle)
        {
            placement.Banner?.Destroy();
            AdSize size = mediumRectangle
                ? AdSize.MediumRectangle
                : placement.Options.AdaptiveBanner
                    ? AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(
                        AdSize.FullWidth)
                    : AdSize.Banner;
            var banner = new BannerView(
                placement.AdUnitId,
                size,
                ResolvePosition(placement.Options.Position));
            placement.Banner = banner;
            banner.OnBannerAdLoaded += () =>
                _mainThread.Post(
                    () => CompleteLoad(
                        placement,
                        generation,
                        banner.GetResponseInfo()));
            banner.OnBannerAdLoadFailed += error =>
                _mainThread.Post(
                    () => HandleLoadFailed(
                        placement,
                        generation,
                        error));
            RegisterBannerEvents(placement, banner);
            banner.Hide();
            banner.LoadAd(request);
        }

        private void HandleInterstitialLoaded(
            AdMobAdvertisingPlacement placement,
            int generation,
            InterstitialAd ad,
            LoadAdError error)
        {
            if (ad == null || error != null)
            {
                ad?.Destroy();
                HandleLoadFailed(placement, generation, error);
                return;
            }

            if (!AcceptLoaded(placement, generation))
            {
                ad.Destroy();
                return;
            }

            placement.Interstitial?.Destroy();
            placement.Interstitial = ad;
            RegisterInterstitialEvents(placement, ad);
            CompleteLoad(placement, generation, ad.GetResponseInfo());
        }

        private void HandleRewardedLoaded(
            AdMobAdvertisingPlacement placement,
            int generation,
            RewardedAd ad,
            LoadAdError error)
        {
            if (ad == null || error != null)
            {
                ad?.Destroy();
                HandleLoadFailed(placement, generation, error);
                return;
            }

            if (!AcceptLoaded(placement, generation))
            {
                ad.Destroy();
                return;
            }

            placement.Rewarded?.Destroy();
            placement.Rewarded = ad;
            RegisterRewardedEvents(placement, ad);
            CompleteLoad(placement, generation, ad.GetResponseInfo());
        }

        private void HandleRewardedInterstitialLoaded(
            AdMobAdvertisingPlacement placement,
            int generation,
            RewardedInterstitialAd ad,
            LoadAdError error)
        {
            if (ad == null || error != null)
            {
                ad?.Destroy();
                HandleLoadFailed(placement, generation, error);
                return;
            }

            if (!AcceptLoaded(placement, generation))
            {
                ad.Destroy();
                return;
            }

            placement.RewardedInterstitial?.Destroy();
            placement.RewardedInterstitial = ad;
            RegisterRewardedInterstitialEvents(placement, ad);
            CompleteLoad(placement, generation, ad.GetResponseInfo());
        }

        private void HandleAppOpenLoaded(
            AdMobAdvertisingPlacement placement,
            int generation,
            AppOpenAd ad,
            LoadAdError error)
        {
            if (ad == null || error != null)
            {
                ad?.Destroy();
                HandleLoadFailed(placement, generation, error);
                return;
            }

            if (!AcceptLoaded(placement, generation))
            {
                ad.Destroy();
                return;
            }

            placement.AppOpen?.Destroy();
            placement.AppOpen = ad;
            RegisterAppOpenEvents(placement, ad);
            CompleteLoad(placement, generation, ad.GetResponseInfo());
        }

        private void HandleNativeLoaded(
            AdMobAdvertisingPlacement placement,
            int generation,
            NativeOverlayAd ad,
            LoadAdError error)
        {
            if (ad == null || error != null)
            {
                ad?.Destroy();
                HandleLoadFailed(placement, generation, error);
                return;
            }

            if (!AcceptLoaded(placement, generation))
            {
                ad.Destroy();
                return;
            }

            placement.Native?.Destroy();
            placement.Native = ad;
            RegisterNativeEvents(placement, ad);
            ad.Hide();
            CompleteLoad(placement, generation, ad.GetResponseInfo());
        }

        private bool AcceptLoaded(
            AdMobAdvertisingPlacement placement,
            int generation)
        {
            lock (_sync)
            {
                return !_disposed &&
                       placement.LoadGeneration == generation &&
                       _placementById.TryGetValue(
                           placement.Definition.Id,
                           out AdMobAdvertisingPlacement current) &&
                       ReferenceEquals(current, placement);
            }
        }

        private void CompleteLoad(
            AdMobAdvertisingPlacement placement,
            int generation,
            ResponseInfo response)
        {
            TaskCompletionSource<AdvertisingOperationResult> completion;
            lock (_sync)
            {
                if (_disposed || placement.LoadGeneration != generation)
                {
                    return;
                }

                placement.Availability = AdvertisingAvailability.Ready;
                placement.RetryAttempt = 0;
                _lastError = string.Empty;
                completion = placement.LoadCompletion;
            }

            AdMobAdEvent value = CreateAdEvent(placement, response);
            InvokeSafely(AdLoaded, value);
            completion?.TrySetResult(
                CompletedOperation(placement, "AdMob ad loaded."));
            NotifyChanged();
        }

        private void HandleLoadFailed(
            AdMobAdvertisingPlacement placement,
            int generation,
            LoadAdError error,
            string overrideMessage = null)
        {
            string message = overrideMessage ?? error?.GetMessage() ??
                             "Google Mobile Ads failed to load an ad.";
            bool retry;
            int attempt;
            double delay;
            TaskCompletionSource<AdvertisingOperationResult> completion;

            lock (_sync)
            {
                if (_disposed || placement.LoadGeneration != generation)
                {
                    return;
                }

                _lastError = message;
                placement.Availability = AdvertisingAvailability.Unavailable;
                placement.RetryAttempt++;
                attempt = placement.RetryAttempt;
                retry = attempt <= placement.Options.MaximumRetryAttempts;
                delay = Math.Min(
                    Math.Pow(2d, Math.Max(0, attempt - 1)),
                    placement.Options.MaximumRetryDelaySeconds);
                completion = placement.LoadCompletion;
            }

            AdMobAdErrorEvent providerError = CreateErrorEvent(
                placement,
                error,
                message);
            InvokeSafely(AdLoadFailed, providerError);
            ReportFailure(
                new AdvertisingFailure(
                    placement.Definition.Id,
                    ProviderId,
                    AdvertisingFailureStage.Load,
                    providerError.ErrorCode.ToString(),
                    message,
                    retry,
                    attempt,
                    retry ? delay : 0d));
            NotifyChanged();

            if (retry)
            {
                _ = RetryLoadAsync(placement, generation, delay);
            }
            else
            {
                completion?.TrySetResult(FailedOperation(placement, message));
            }
        }

        private async Task RetryLoadAsync(
            AdMobAdvertisingPlacement placement,
            int failedGeneration,
            double delaySeconds)
        {
            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(delaySeconds),
                    _lifetime.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            lock (_sync)
            {
                if (_disposed ||
                    placement.LoadGeneration != failedGeneration ||
                    placement.LoadCompletion == null ||
                    placement.LoadCompletion.Task.IsCompleted)
                {
                    return;
                }

                BeginLoadLocked(placement);
            }

            NotifyChanged();
        }

        private static AdPosition ResolvePosition(
            AdMobAdvertisingAdViewPosition value)
        {
            switch (value)
            {
                case AdMobAdvertisingAdViewPosition.TopLeft:
                    return AdPosition.TopLeft;
                case AdMobAdvertisingAdViewPosition.TopRight:
                    return AdPosition.TopRight;
                case AdMobAdvertisingAdViewPosition.Center:
                    return AdPosition.Center;
                case AdMobAdvertisingAdViewPosition.BottomLeft:
                    return AdPosition.BottomLeft;
                case AdMobAdvertisingAdViewPosition.BottomRight:
                    return AdPosition.BottomRight;
                case AdMobAdvertisingAdViewPosition.Top:
                    return AdPosition.Top;
                default:
                    return AdPosition.Bottom;
            }
        }

        private static AdvertisingOperationResult CompletedOperation(
            AdMobAdvertisingPlacement placement,
            string message) =>
            new(
                placement.Definition.Id,
                AdvertisingOperationStatus.Completed,
                message);

        private static AdvertisingOperationResult FailedOperation(
            AdMobAdvertisingPlacement placement,
            string message) =>
            new(
                placement.Definition.Id,
                AdvertisingOperationStatus.Failed,
                message);
    }
}
