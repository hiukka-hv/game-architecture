using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.AppLovinMAX;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed partial class MaxAdvertisingGateway
    {
        public async Task<AdvertisingOperationResult> PreloadAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            string normalizedId = AdvertisingPlacementId.Require(
                placementId,
                nameof(placementId));
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);

            MaxAdvertisingPlacement placement;

            lock (_sync)
            {
                if (!_placementById.TryGetValue(normalizedId, out placement))
                {
                    return Operation(
                        normalizedId,
                        AdvertisingOperationStatus.Failed,
                        "Advertising placement is not registered.");
                }

                if (!placement.Definition.Enabled ||
                    placement.AdUnitId.Length == 0)
                {
                    return Operation(
                        normalizedId,
                        AdvertisingOperationStatus.Skipped,
                        "Advertising placement is disabled on this platform.");
                }

                if (!_isInitialized || !_canRequestAds)
                {
                    return Operation(
                        normalizedId,
                        AdvertisingOperationStatus.NotReady,
                        "AppLovin MAX is not ready to request ads.");
                }

                if (placement.Availability == AdvertisingAvailability.Ready ||
                    placement.Availability == AdvertisingAvailability.Loading ||
                    placement.Availability == AdvertisingAvailability.Showing)
                {
                    return Operation(
                        normalizedId,
                        AdvertisingOperationStatus.Skipped,
                        "Advertising placement is already active or ready.");
                }
            }

            try
            {
                BeginLoadMainThread(placement, true);
                return Operation(
                    normalizedId,
                    AdvertisingOperationStatus.Completed,
                    "MAX accepted the ad load request.");
            }
            catch (Exception exception)
            {
                HandleLoadStartFailure(placement, exception);
                return Operation(
                    normalizedId,
                    AdvertisingOperationStatus.Failed,
                    exception.Message);
            }
        }

        public async Task<AdvertisingShowResult> ShowAsync(
            AdvertisingShowRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);

            MaxAdvertisingPlacement placement;

            lock (_sync)
            {
                if (!_placementById.TryGetValue(
                        request.PlacementId,
                        out placement))
                {
                    return ShowResult(
                        request,
                        AdvertisingShowStatus.Failed,
                        "Advertising placement is not registered.");
                }

                if (!placement.Definition.Enabled ||
                    placement.AdUnitId.Length == 0)
                {
                    return ShowResult(
                        request,
                        AdvertisingShowStatus.Skipped,
                        "Advertising placement is disabled on this platform.");
                }

                if (!placement.Definition.IsFullScreen)
                {
                    return ShowResult(
                        request,
                        AdvertisingShowStatus.Failed,
                        "Use SetBannerVisibleAsync for banner placements.");
                }

                if (!_isInitialized || !_canRequestAds)
                {
                    return ShowResult(
                        request,
                        AdvertisingShowStatus.NotReady,
                        "AppLovin MAX is not ready to show ads.");
                }

                if (_pendingShow != null)
                {
                    return ShowResult(
                        request,
                        AdvertisingShowStatus.NotReady,
                        "Another MAX full-screen ad owns the screen.");
                }
            }

            if (!IsReadyMainThread(placement))
            {
                lock (_sync)
                {
                    placement.Availability =
                        AdvertisingAvailability.Unavailable;
                }

                NotifyChanged();
                TryBeginLoadMainThread(placement, true);

                return ShowResult(
                    request,
                    AdvertisingShowStatus.NotReady,
                    "MAX has no ready ad for this placement.");
            }

            MaxAdvertisingPendingShow pendingShow;

            lock (_sync)
            {
                pendingShow = new MaxAdvertisingPendingShow(
                    request,
                    placement);
                _pendingShow = pendingShow;
                placement.Availability = AdvertisingAvailability.Showing;
            }

            NotifyChanged();

            try
            {
                ShowMainThread(placement);
            }
            catch (Exception exception)
            {
                lock (_sync)
                {
                    if (ReferenceEquals(_pendingShow, pendingShow))
                    {
                        _pendingShow = null;
                    }

                    placement.Availability =
                        AdvertisingAvailability.Unavailable;
                    _lastError = exception.Message;
                }

                pendingShow.Completion.TrySetResult(
                    CreateShowResult(
                        pendingShow,
                        AdvertisingShowStatus.Failed,
                        exception.Message));
                NotifyChanged();
                TryBeginLoadMainThread(placement, true);
            }

            return await WaitForCallerAsync(
                    pendingShow.Completion.Task,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task<AdvertisingOperationResult> SetBannerVisibleAsync(
            string placementId,
            bool visible,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            string normalizedId = AdvertisingPlacementId.Require(
                placementId,
                nameof(placementId));
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);

            MaxAdvertisingPlacement placement;
            bool requiresLoad = false;

            lock (_sync)
            {
                if (!_placementById.TryGetValue(normalizedId, out placement))
                {
                    return Operation(
                        normalizedId,
                        AdvertisingOperationStatus.Failed,
                        "Advertising placement is not registered.");
                }

                if (!placement.Definition.IsBanner)
                {
                    return Operation(
                        normalizedId,
                        AdvertisingOperationStatus.Failed,
                        "Placement is not a banner or medium rectangle.");
                }

                if (!placement.Definition.Enabled ||
                    placement.AdUnitId.Length == 0)
                {
                    return Operation(
                        normalizedId,
                        AdvertisingOperationStatus.Skipped,
                        "Advertising placement is disabled on this platform.");
                }
            }

            if (!visible)
            {
                try
                {
                    HideAdViewMainThread(placement);

                    lock (_sync)
                    {
                        placement.IsVisible = false;
                    }

                    NotifyChanged();
                    return Operation(
                        normalizedId,
                        AdvertisingOperationStatus.Completed);
                }
                catch (Exception exception)
                {
                    SetLastError(exception.Message);
                    return Operation(
                        normalizedId,
                        AdvertisingOperationStatus.Failed,
                        exception.Message);
                }
            }

            lock (_sync)
            {
                if (!_isInitialized || !_canRequestAds)
                {
                    return Operation(
                        normalizedId,
                        AdvertisingOperationStatus.NotReady,
                        "AppLovin MAX is not ready to show ads.");
                }

                if (placement.Availability != AdvertisingAvailability.Ready ||
                    !placement.IsCreated)
                {
                    requiresLoad = true;
                }
                else if (placement.IsVisible)
                {
                    return Operation(
                        normalizedId,
                        AdvertisingOperationStatus.Completed);
                }
            }

            if (requiresLoad)
            {
                TryBeginLoadMainThread(placement, true);
                return Operation(
                    normalizedId,
                    AdvertisingOperationStatus.NotReady,
                    "Banner is loading and is not visible yet.");
            }

            try
            {
                ShowAdViewMainThread(placement);

                lock (_sync)
                {
                    placement.IsVisible = true;
                }

                NotifyChanged();
                return Operation(
                    normalizedId,
                    AdvertisingOperationStatus.Completed);
            }
            catch (Exception exception)
            {
                SetLastError(exception.Message);
                return Operation(
                    normalizedId,
                    AdvertisingOperationStatus.Failed,
                    exception.Message);
            }
        }

        public async Task<AdvertisingOperationResult>
            ShowPrivacyOptionsAsync(
                CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);

            Task<AdvertisingOperationResult> operation;
            TaskCompletionSource<AdvertisingOperationResult> owner = null;

            lock (_sync)
            {
                if (!_isInitialized)
                {
                    return Operation(
                        string.Empty,
                        AdvertisingOperationStatus.NotReady,
                        "AppLovin MAX is not initialized.");
                }

                if (_privacyCompletion != null)
                {
                    operation = _privacyCompletion.Task;
                }
                else if (!MaxSdk.CmpService.HasSupportedCmp)
                {
                    return Operation(
                        string.Empty,
                        AdvertisingOperationStatus.Skipped,
                        "No supported MAX consent form is available.");
                }
                else
                {
                    owner = new TaskCompletionSource<
                        AdvertisingOperationResult>(
                            TaskCreationOptions.RunContinuationsAsynchronously);
                    operation = owner.Task;
                    _privacyCompletion = owner;
                }
            }

            if (owner != null)
            {
                _ = RunPrivacyOperationAsync(owner);
            }

            return await WaitForCallerAsync(operation, cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task RunPrivacyOperationAsync(
            TaskCompletionSource<AdvertisingOperationResult> owner)
        {
            try
            {
                MaxCmpError error =
                    await AppLovinMaxCmpCoordinator
                        .ShowForExistingUserAsync(_lifetime.Token)
                        .ConfigureAwait(false);

                await UniTask.SwitchToMainThread();
                CompletePrivacyOperation(owner, error);
            }
            catch (OperationCanceledException)
                when (_lifetime.IsCancellationRequested)
            {
                // Dispose completes the gateway-owned operation.
            }
            catch (Exception exception)
            {
                await UniTask.SwitchToMainThread();
                FailPrivacyOperation(owner, exception);
            }
        }

        private void CompletePrivacyOperation(
            TaskCompletionSource<AdvertisingOperationResult> completion,
            MaxCmpError error)
        {
            AdvertisingOperationResult result;

            lock (_sync)
            {
                if (_disposed ||
                    !ReferenceEquals(_privacyCompletion, completion))
                {
                    return;
                }

                _privacyCompletion = null;
                _consentStatus = ResolveConsentStatus(
                    MaxSdk.GetSdkConfiguration());

                if (error == null)
                {
                    _lastError = string.Empty;
                    result = Operation(
                        string.Empty,
                        AdvertisingOperationStatus.Completed);
                }
                else if (error.Code == MaxCmpError.ErrorCode.FormNotRequired)
                {
                    result = Operation(
                        string.Empty,
                        AdvertisingOperationStatus.Skipped,
                        error.Message);
                }
                else
                {
                    _lastError = string.IsNullOrEmpty(error.Message)
                        ? "MAX consent form failed."
                        : error.Message;
                    result = Operation(
                        string.Empty,
                        AdvertisingOperationStatus.Failed,
                        _lastError);
                }
            }

            completion.TrySetResult(result);
            NotifyChanged();
        }

        private void FailPrivacyOperation(
            TaskCompletionSource<AdvertisingOperationResult> completion,
            Exception exception)
        {
            string message = exception?.Message ??
                "MAX consent form failed.";

            lock (_sync)
            {
                if (_disposed ||
                    !ReferenceEquals(_privacyCompletion, completion))
                {
                    return;
                }

                _privacyCompletion = null;
                _lastError = message;
            }

            completion.TrySetResult(
                Operation(
                    string.Empty,
                    AdvertisingOperationStatus.Failed,
                    message));
            NotifyChanged();
        }

        private void BeginLoadMainThread(
            MaxAdvertisingPlacement placement,
            bool resetRetry)
        {
            lock (_sync)
            {
                if (_disposed)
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

            NotifyChanged();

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

        private void TryBeginLoadMainThread(
            MaxAdvertisingPlacement placement,
            bool resetRetry)
        {
            lock (_sync)
            {
                if (_disposed ||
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

        private void HandleLoadStartFailure(
            MaxAdvertisingPlacement placement,
            Exception exception)
        {
            lock (_sync)
            {
                placement.Availability = AdvertisingAvailability.Unavailable;
                _lastError = exception?.Message ??
                    "MAX failed to start loading an ad.";
            }

            NotifyChanged();
            ScheduleRetry(placement);
        }

        private void RecreateBannerMainThread(
            MaxAdvertisingPlacement placement)
        {
            if (placement.IsCreated)
            {
                MaxSdk.DestroyBanner(placement.AdUnitId);
            }

            placement.IsCreated = true;
            var configuration = new MaxSdkBase.AdViewConfiguration(
                _options.BannerPosition)
            {
                IsAdaptive = _options.AdaptiveBanners
            };
            MaxSdk.CreateBanner(placement.AdUnitId, configuration);
            MaxSdk.SetBannerPlacement(
                placement.AdUnitId,
                placement.Definition.Id);
            MaxSdk.SetBannerBackgroundColor(
                placement.AdUnitId,
                _options.BannerBackgroundColor);
            MaxSdk.HideBanner(placement.AdUnitId);
            MaxSdk.StopBannerAutoRefresh(placement.AdUnitId);
            placement.IsVisible = false;
        }

        private void RecreateMRecMainThread(
            MaxAdvertisingPlacement placement)
        {
            if (placement.IsCreated)
            {
                MaxSdk.DestroyMRec(placement.AdUnitId);
            }

            placement.IsCreated = true;
            var configuration = new MaxSdkBase.AdViewConfiguration(
                _options.MediumRectanglePosition);
            MaxSdk.CreateMRec(placement.AdUnitId, configuration);
            MaxSdk.SetMRecPlacement(
                placement.AdUnitId,
                placement.Definition.Id);
            MaxSdk.HideMRec(placement.AdUnitId);
            MaxSdk.StopMRecAutoRefresh(placement.AdUnitId);
            placement.IsVisible = false;
        }

        private static bool IsReadyMainThread(
            MaxAdvertisingPlacement placement)
        {
            switch (placement.Definition.Format)
            {
                case AdvertisingFormat.Interstitial:
                    return MaxSdk.IsInterstitialReady(placement.AdUnitId);
                case AdvertisingFormat.Rewarded:
                    return MaxSdk.IsRewardedAdReady(placement.AdUnitId);
                case AdvertisingFormat.AppOpen:
                    return MaxSdk.IsAppOpenAdReady(placement.AdUnitId);
                default:
                    return false;
            }
        }

        private static void ShowMainThread(
            MaxAdvertisingPlacement placement)
        {
            switch (placement.Definition.Format)
            {
                case AdvertisingFormat.Interstitial:
                    MaxSdk.ShowInterstitial(
                        placement.AdUnitId,
                        placement.Definition.Id);
                    break;
                case AdvertisingFormat.Rewarded:
                    MaxSdk.ShowRewardedAd(
                        placement.AdUnitId,
                        placement.Definition.Id);
                    break;
                case AdvertisingFormat.AppOpen:
                    MaxSdk.ShowAppOpenAd(
                        placement.AdUnitId,
                        placement.Definition.Id);
                    break;
                default:
                    throw new InvalidOperationException(
                        "MAX placement is not full-screen.");
            }
        }

        private static void ShowAdViewMainThread(
            MaxAdvertisingPlacement placement)
        {
            if (placement.Definition.Format == AdvertisingFormat.Banner)
            {
                MaxSdk.ShowBanner(placement.AdUnitId);
                MaxSdk.StartBannerAutoRefresh(placement.AdUnitId);
                return;
            }

            MaxSdk.ShowMRec(placement.AdUnitId);
            MaxSdk.StartMRecAutoRefresh(placement.AdUnitId);
        }

        private static void HideAdViewMainThread(
            MaxAdvertisingPlacement placement)
        {
            if (!placement.IsCreated)
            {
                return;
            }

            if (placement.Definition.Format == AdvertisingFormat.Banner)
            {
                MaxSdk.StopBannerAutoRefresh(placement.AdUnitId);
                MaxSdk.HideBanner(placement.AdUnitId);
                return;
            }

            MaxSdk.StopMRecAutoRefresh(placement.AdUnitId);
            MaxSdk.HideMRec(placement.AdUnitId);
        }

        private static void DestroyAdViews(
            System.Collections.Generic.IReadOnlyList<
                MaxAdvertisingPlacement> placements)
        {
            for (int index = 0; index < placements.Count; index++)
            {
                MaxAdvertisingPlacement placement = placements[index];

                try
                {
                    if (placement.Definition.Format ==
                        AdvertisingFormat.Banner)
                    {
                        MaxSdk.DestroyBanner(placement.AdUnitId);
                    }
                    else
                    {
                        MaxSdk.DestroyMRec(placement.AdUnitId);
                    }
                }
                catch
                {
                    // Disposal is best effort and must stay idempotent.
                }
            }
        }

        private void SetLastError(string message)
        {
            lock (_sync)
            {
                _lastError = message ?? string.Empty;
            }

            NotifyChanged();
        }

        private static AdvertisingOperationResult Operation(
            string placementId,
            AdvertisingOperationStatus status,
            string message = null)
        {
            return new AdvertisingOperationResult(
                placementId,
                status,
                message);
        }

        private static AdvertisingShowResult ShowResult(
            AdvertisingShowRequest request,
            AdvertisingShowStatus status,
            string message = null)
        {
            return new AdvertisingShowResult(
                request.RequestId,
                request.PlacementId,
                status,
                message);
        }
    }
}
