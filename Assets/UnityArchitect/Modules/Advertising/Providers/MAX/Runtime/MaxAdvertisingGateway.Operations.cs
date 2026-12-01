using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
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
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();

            MaxAdvertisingPlacement placement;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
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
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();

            MaxAdvertisingPlacement placement;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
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
                        "Use SetDisplayVisibleAsync for display placements.");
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
                ThrowIfDisposedLocked();
                cancellationToken.ThrowIfCancellationRequested();
                if (_pendingShow != null || !_canRequestAds)
                {
                    return ShowResult(request, AdvertisingShowStatus.NotReady, "MAX presentation is no longer available.");
                }

                pendingShow = new MaxAdvertisingPendingShow(
                    request,
                    placement);
                _pendingShow = pendingShow;
                placement.Availability = AdvertisingAvailability.Showing;
            }

            NotifyChanged();

            try
            {
                bool dispatch;
                lock (_sync)
                {
                    dispatch = !_disposed && ReferenceEquals(_pendingShow, pendingShow);
                    if (dispatch && !_canRequestAds)
                    {
                        _pendingShow = null;
                        placement.Availability = AdvertisingAvailability.Ready;
                        pendingShow.Completion.TrySetResult(CreateShowResult(pendingShow, AdvertisingShowStatus.NotReady,
                            "MAX consent no longer allows presentation."));
                        dispatch = false;
                    }

                    if (dispatch)
                    {
                        pendingShow.DispatchStarted = true;
                    }
                }

                if (dispatch)
                {
                    ShowMainThread(placement);
                }
                else
                {
                    NotifyChanged();
                }
            }
            catch (Exception exception)
            {
                bool failed;
                lock (_sync)
                {
                    failed = !_disposed && ReferenceEquals(_pendingShow, pendingShow);
                    if (failed)
                    {
                        _pendingShow = null;
                        placement.Availability = AdvertisingAvailability.Unavailable;
                        _lastError = exception.Message;
                        pendingShow.Completion.TrySetResult(CreateShowResult(pendingShow,
                            pendingShow.RewardEarned ? AdvertisingShowStatus.RewardEarned : AdvertisingShowStatus.Failed,
                            exception.Message));
                    }
                }

                if (failed)
                {
                    ReportFailure(new AdvertisingFailure(placement.Definition.Id, ProviderKey,
                        AdvertisingFailureStage.Show, exception.GetType().Name, exception.Message, true));
                    NotifyChanged();
                    TryBeginLoadMainThread(placement, true);
                }
            }

            return await WaitForCallerAsync(
                    pendingShow.Completion.Task,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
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
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();

            MaxAdvertisingPlacement placement;
            bool requiresLoad = false;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                if (!_placementById.TryGetValue(normalizedId, out placement))
                {
                    return Operation(
                        normalizedId,
                        AdvertisingOperationStatus.Failed,
                        "Advertising placement is not registered.");
                }

                if (!placement.Definition.IsDisplay)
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
                    ReportFailure(
                        new AdvertisingFailure(
                            placement.Definition.Id,
                            ProviderKey,
                            AdvertisingFailureStage.Visibility,
                            exception.GetType().Name,
                            exception.Message));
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
                    "Display placement is loading and is not visible yet.");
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
                ReportFailure(
                    new AdvertisingFailure(
                        placement.Definition.Id,
                        ProviderKey,
                        AdvertisingFailureStage.Visibility,
                        exception.GetType().Name,
                        exception.Message));
                return Operation(
                    normalizedId,
                    AdvertisingOperationStatus.Failed,
                    exception.Message);
            }
        }

        public async Task<AdvertisingOperationResult> DestroyDisplayAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            string normalizedId = AdvertisingPlacementId.Require(
                placementId,
                nameof(placementId));
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();

            MaxAdvertisingPlacement placement;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                if (!_placementById.TryGetValue(normalizedId, out placement))
                {
                    return Operation(
                        normalizedId,
                        AdvertisingOperationStatus.Failed,
                        "Advertising placement is not registered.");
                }

                if (!placement.Definition.IsDisplay)
                {
                    return Operation(
                        normalizedId,
                        AdvertisingOperationStatus.Failed,
                        "Only display placements can be destroyed explicitly.");
                }
            }

            try
            {
                DestroyAdViewMainThread(placement);

                lock (_sync)
                {
                    placement.IsCreated = false;
                    placement.IsVisible = false;
                    placement.Availability = AdvertisingAvailability.Unknown;
                    placement.RetryGeneration++;
                    placement.RetryAttempt = 0;
                }

                NotifyChanged();
                return Operation(
                    normalizedId,
                    AdvertisingOperationStatus.Completed);
            }
            catch (Exception exception)
            {
                SetLastError(exception.Message);
                ReportFailure(
                    new AdvertisingFailure(
                        placement.Definition.Id,
                        ProviderKey,
                        AdvertisingFailureStage.Visibility,
                        exception.GetType().Name,
                        exception.Message));
                return Operation(
                    normalizedId,
                    AdvertisingOperationStatus.Failed,
                    exception.Message);
            }
        }

        private void BeginLoadMainThread(
            MaxAdvertisingPlacement placement,
            bool resetRetry)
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
            return !_disposed && _isInitialized && _canRequestAds && placement.Definition.Enabled &&
                _placementById.TryGetValue(placement.Definition.Id, out MaxAdvertisingPlacement current) && ReferenceEquals(current, placement);
        }

        private void TryBeginLoadMainThread(
            MaxAdvertisingPlacement placement,
            bool resetRetry)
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

        private void HandleLoadStartFailure(
            MaxAdvertisingPlacement placement,
            Exception exception)
        {
            lock (_sync)
            {
                if (_disposed || !_placementById.TryGetValue(placement.Definition.Id, out MaxAdvertisingPlacement current) || !ReferenceEquals(current, placement))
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

        private void RecreateBannerMainThread(
            MaxAdvertisingPlacement placement)
        {
            if (placement.IsCreated)
            {
                MaxSdk.DestroyBanner(placement.AdUnitId);
            }

            placement.IsCreated = true;
            var configuration = new MaxSdkBase.AdViewConfiguration(
                placement.Options.Position)
            {
                IsAdaptive = placement.Options.AdaptiveBanner
            };
            MaxSdk.CreateBanner(placement.AdUnitId, configuration);
            ConfigureAdViewRefreshMainThread(placement);
            MaxSdk.SetBannerPlacement(
                placement.AdUnitId,
                placement.Definition.Id);
            MaxSdk.SetBannerBackgroundColor(
                placement.AdUnitId,
                placement.Options.BannerBackgroundColor);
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
                placement.Options.Position);
            MaxSdk.CreateMRec(placement.AdUnitId, configuration);
            ConfigureAdViewRefreshMainThread(placement);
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

                if (placement.Options.AdViewRefreshMode !=
                    MaxAdvertisingAdViewRefreshMode.Disabled)
                {
                    MaxSdk.StartBannerAutoRefresh(placement.AdUnitId);
                }

                return;
            }

            MaxSdk.ShowMRec(placement.AdUnitId);

            if (placement.Options.AdViewRefreshMode !=
                MaxAdvertisingAdViewRefreshMode.Disabled)
            {
                MaxSdk.StartMRecAutoRefresh(placement.AdUnitId);
            }
        }

        private static void ConfigureAdViewRefreshMainThread(
            MaxAdvertisingPlacement placement)
        {
            if (placement.Options.AdViewRefreshMode !=
                MaxAdvertisingAdViewRefreshMode.CustomInterval)
            {
                return;
            }

            string value = placement.Options
                .CustomAdViewRefreshIntervalSeconds
                .ToString("0.###", CultureInfo.InvariantCulture);

            if (placement.Definition.Format == AdvertisingFormat.Banner)
            {
                MaxSdk.SetBannerExtraParameter(
                    placement.AdUnitId,
                    "ad_refresh_seconds",
                    value);
                return;
            }

            MaxSdk.SetMRecExtraParameter(
                placement.AdUnitId,
                "ad_refresh_seconds",
                value);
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

        private static void DestroyAdViewMainThread(
            MaxAdvertisingPlacement placement)
        {
            if (!placement.IsCreated)
            {
                return;
            }

            if (placement.Definition.Format == AdvertisingFormat.Banner)
            {
                MaxSdk.StopBannerAutoRefresh(placement.AdUnitId);
                MaxSdk.DestroyBanner(placement.AdUnitId);
                return;
            }

            MaxSdk.StopMRecAutoRefresh(placement.AdUnitId);
            MaxSdk.DestroyMRec(placement.AdUnitId);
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
                if (_disposed)
                {
                    return;
                }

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
