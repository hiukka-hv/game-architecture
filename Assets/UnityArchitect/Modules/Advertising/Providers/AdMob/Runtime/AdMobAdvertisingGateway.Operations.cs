using System;
using System.Threading;
using System.Threading.Tasks;
using GoogleMobileAds.Api;
using UnityEngine;
using UnityArchitect.Systems.Advertising;
using static UnityArchitect.Core.Async.TaskCancellation;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    internal sealed partial class AdMobAdvertisingGateway
    {
        public async Task<AdvertisingShowResult> ShowAsync(
            AdvertisingShowRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            AdMobAdvertisingPlacement placement =
                RequirePlacement(request.PlacementId);
            if (placement.Definition.IsDisplay)
            {
                return new AdvertisingShowResult(
                    request.RequestId,
                    placement.Definition.Id,
                    AdvertisingShowStatus.Failed,
                    "Use ShowDisplayAsync for AdMob display placements.");
            }

            if (placement.Availability != AdvertisingAvailability.Ready)
            {
                // Same contract as MAX: never wait for a load; start one and report NotReady.
                _ = ObservePreloadAsync(placement.Definition.Id);
                return new AdvertisingShowResult(
                    request.RequestId,
                    placement.Definition.Id,
                    AdvertisingShowStatus.NotReady,
                    "AdMob has no ready ad for this placement; a load was started.");
            }

            bool canShow = await _mainThread.RunAsync(() => CanShowMainThread(placement), cancellationToken);
            AdMobPendingShow pending = TryReservePendingShow(placement, request, canShow, out AdvertisingShowResult rejected);
            if (pending == null)
            {
                return rejected;
            }

            try
            {
                await _mainThread.RunAsync(() => ShowMainThread(placement), cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The show was never posted, so the loaded ad is untouched: release the slot and keep the ad.
                ReleaseUnstartedShow(pending);
                throw;
            }
            catch (Exception exception)
            {
                await FailShowAsync(pending, exception);
            }

            NotifyChanged();
            return await WaitForCallerAsync(pending.Completion.Task, cancellationToken);
        }

        // Claims the single full-screen slot; returns null (with the reason in rejected) when it cannot be claimed.
        private AdMobPendingShow TryReservePendingShow(
            AdMobAdvertisingPlacement placement,
            AdvertisingShowRequest request,
            bool canShow,
            out AdvertisingShowResult rejected)
        {
            lock (_sync)
            {
                if (_pendingShow != null || !canShow)
                {
                    string reason = _pendingShow != null
                        ? "Another AdMob full-screen placement is already showing."
                        : "The AdMob placement is not ready to show.";
                    rejected = new AdvertisingShowResult(
                        request.RequestId,
                        placement.Definition.Id,
                        AdvertisingShowStatus.NotReady,
                        reason);
                    return null;
                }

                var pending = new AdMobPendingShow(placement, request);
                _pendingShow = pending;
                placement.Availability = AdvertisingAvailability.Showing;
                rejected = null;
                return pending;
            }
        }

        private void ReleaseUnstartedShow(AdMobPendingShow pending)
        {
            lock (_sync)
            {
                if (ReferenceEquals(_pendingShow, pending))
                {
                    _pendingShow = null;
                    pending.Placement.Availability = AdvertisingAvailability.Ready;
                }
            }

            pending.Completion.TrySetResult(
                new AdvertisingShowResult(
                    pending.Request.RequestId,
                    pending.Placement.Definition.Id,
                    AdvertisingShowStatus.Failed,
                    "The AdMob show was cancelled before it started."));
            NotifyChanged();
        }

        private async Task FailShowAsync(AdMobPendingShow pending, Exception exception)
        {
            AdMobAdvertisingPlacement placement = pending.Placement;
            lock (_sync)
            {
                if (ReferenceEquals(_pendingShow, pending))
                {
                    _pendingShow = null;
                    placement.Availability = AdvertisingAvailability.Unavailable;
                }
            }

            pending.Completion.TrySetResult(
                new AdvertisingShowResult(
                    pending.Request.RequestId,
                    placement.Definition.Id,
                    AdvertisingShowStatus.Failed,
                    exception.Message));
            ReportFailure(
                new AdvertisingFailure(
                    placement.Definition.Id,
                    ProviderId,
                    AdvertisingFailureStage.Show,
                    exception.GetType().Name,
                    exception.Message,
                    true));
            await _mainThread.RunAsync(() => DestroyFullScreenAd(placement));
            StartReload(placement);
        }

        public async Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
            string placementId,
            bool visible,
            CancellationToken cancellationToken = default)
        {
            AdMobAdvertisingPlacement placement = RequirePlacement(placementId);
            if (!placement.Definition.IsDisplay)
            {
                return FailedOperation(placement, "Only AdMob display placements support visibility.");
            }

            if (visible &&
                placement.Availability != AdvertisingAvailability.Ready)
            {
                AdvertisingOperationResult preload = await PreloadAsync(placementId, cancellationToken);
                if (!preload.Succeeded)
                {
                    return preload;
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                bool changed = await _mainThread.RunAsync(
                    () => SetDisplayVisibleMainThread(placement, visible),
                    cancellationToken);
                if (!changed)
                {
                    return FailedOperation(placement, "AdMob display ad is not loaded.");
                }

                lock (_sync)
                {
                    placement.IsVisible = visible;
                }

                NotifyChanged();
                return CompletedOperation(placement, visible ? "AdMob display shown." : "AdMob display hidden.");
            }
            catch (Exception exception)
            {
                ReportFailure(
                    new AdvertisingFailure(
                        placement.Definition.Id,
                        ProviderId,
                        AdvertisingFailureStage.Visibility,
                        exception.GetType().Name,
                        exception.Message));
                return FailedOperation(placement, exception.Message);
            }
        }

        public async Task<AdvertisingOperationResult> DestroyDisplayAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            AdMobAdvertisingPlacement placement = RequirePlacement(placementId);
            cancellationToken.ThrowIfCancellationRequested();
            if (!placement.Definition.IsDisplay)
            {
                return FailedOperation(placement, "Only AdMob display placements can be destroyed.");
            }

            await _mainThread.RunAsync(() => DestroyAd(placement), cancellationToken);
            lock (_sync)
            {
                placement.LoadGeneration++;
                placement.LoadCompletion = null;
                placement.Availability = AdvertisingAvailability.Unavailable;
                placement.IsVisible = false;
            }

            NotifyChanged();
            return CompletedOperation(placement, "AdMob display destroyed.");
        }

        public async Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(
            AdvertisingNativeOverlayRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            AdMobAdvertisingPlacement placement =
                RequirePlacement(request.PlacementId);
            if (placement.Definition.FormatKey != "native")
            {
                return FailedOperation(placement, "Only an AdMob Native placement accepts overlay layout.");
            }

            if (placement.Availability != AdvertisingAvailability.Ready)
            {
                AdvertisingOperationResult preload = await PreloadAsync(placement.Definition.Id, cancellationToken);
                if (!preload.Succeeded)
                {
                    return preload;
                }
            }

            try
            {
                await _mainThread.RunAsync(
                    () => UpdateNativeOverlayMainThread(placement, request.ViewportRect),
                    cancellationToken);

                return CompletedOperation(placement, "AdMob Native overlay layout updated.");
            }
            catch (Exception exception)
            {
                ReportFailure(
                    new AdvertisingFailure(
                        placement.Definition.Id,
                        ProviderId,
                        AdvertisingFailureStage.Visibility,
                        exception.GetType().Name,
                        exception.Message));
                return FailedOperation(placement, exception.Message);
            }
        }

        private static bool CanShowMainThread(AdMobAdvertisingPlacement placement)
        {
            switch (placement.Definition.FormatKey)
            {
                case "interstitial":
                    return placement.Interstitial?.CanShowAd() == true;
                case "rewarded":
                    return placement.Rewarded?.CanShowAd() == true;
                case "rewarded_interstitial":
                    return placement.RewardedInterstitial?.CanShowAd() == true;
                case "app_open":
                    return placement.AppOpen?.CanShowAd() == true;
                default:
                    return false;
            }
        }

        private void ShowMainThread(AdMobAdvertisingPlacement placement)
        {
            switch (placement.Definition.FormatKey)
            {
                case "interstitial":
                    placement.Interstitial.Show();
                    break;
                case "rewarded":
                    placement.Rewarded.Show(
                        reward => _mainThread.Post(
                            () => HandleReward(
                                placement,
                                placement.Rewarded?.GetResponseInfo(),
                                reward)));
                    break;
                case "rewarded_interstitial":
                    placement.RewardedInterstitial.Show(
                        reward => _mainThread.Post(
                            () => HandleReward(
                                placement,
                                placement.RewardedInterstitial
                                    ?.GetResponseInfo(),
                                reward)));
                    break;
                case "app_open":
                    placement.AppOpen.Show();
                    break;
                default:
                    throw new InvalidOperationException(
                        $"AdMob format '{placement.Definition.FormatKey}' cannot be shown full-screen.");
            }
        }

        private static bool SetDisplayVisibleMainThread(AdMobAdvertisingPlacement placement, bool visible)
        {
            if (placement.Banner != null)
            {
                if (visible)
                {
                    placement.Banner.Show();
                }
                else
                {
                    placement.Banner.Hide();
                }

                return true;
            }

            if (placement.Native == null)
            {
                return false;
            }

            if (visible)
            {
                placement.Native.Show();
            }
            else
            {
                placement.Native.Hide();
            }

            return true;
        }

        private static void UpdateNativeOverlayMainThread(
            AdMobAdvertisingPlacement placement,
            AdvertisingNativeOverlayRect rect)
        {
            float scale = Mathf.Max(1f, MobileAds.Utils.GetDeviceScale());
            int width = Mathf.Max(1, Mathf.RoundToInt(Screen.width * rect.Width / scale));
            int height = Mathf.Max(1, Mathf.RoundToInt(Screen.height * rect.Height / scale));
            int x = Mathf.RoundToInt(Screen.width * rect.X);
            int y = Mathf.RoundToInt(Screen.height * (1f - rect.Y - rect.Height));
            var style = new NativeTemplateStyle
            {
                TemplateId = placement.Options.NativeTemplate ==
                             AdMobNativeTemplate.Medium
                    ? NativeTemplateId.Medium
                    : NativeTemplateId.Small,
                MainBackgroundColor = placement.Options.NativeBackgroundColor
            };

            placement.Native.RenderTemplate(style, new AdSize(width, height), x, y);
            if (!placement.IsVisible)
            {
                placement.Native.Hide();
            }
        }

        private void StartReload(AdMobAdvertisingPlacement placement)
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                placement.LoadCompletion = null;
                placement.RetryAttempt = 0;
            }

            _ = PreloadAsync(placement.Definition.Id, _lifetime.Token);
        }

        private static void DestroyFullScreenAd(AdMobAdvertisingPlacement placement)
        {
            placement.Interstitial?.Destroy();
            placement.Rewarded?.Destroy();
            placement.RewardedInterstitial?.Destroy();
            placement.AppOpen?.Destroy();
            placement.Interstitial = null;
            placement.Rewarded = null;
            placement.RewardedInterstitial = null;
            placement.AppOpen = null;
        }

        private static void DestroyAd(AdMobAdvertisingPlacement placement)
        {
            placement.Banner?.Destroy();
            placement.Native?.Destroy();
            placement.Banner = null;
            placement.Native = null;
            DestroyFullScreenAd(placement);
        }
    }
}
