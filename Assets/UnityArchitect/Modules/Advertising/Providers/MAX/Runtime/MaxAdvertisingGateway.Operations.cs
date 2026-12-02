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
        public async Task<AdvertisingOperationResult> PreloadAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            string normalizedId = AdvertisingPlacementId.Require(placementId, nameof(placementId));
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();

            AdvertisingOperationResult rejected = TryRejectPreload(normalizedId, out MaxAdvertisingPlacement placement);
            if (rejected != null)
            {
                return rejected;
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
                return Operation(normalizedId, AdvertisingOperationStatus.Failed, exception.Message);
            }
        }

        // Returns a result when the preload must not start; null when the placement may begin loading.
        private AdvertisingOperationResult TryRejectPreload(string placementId, out MaxAdvertisingPlacement placement)
        {
            lock (_sync)
            {
                ThrowIfDisposedLocked();
                if (!_placementById.TryGetValue(placementId, out placement))
                {
                    return Operation(
                        placementId,
                        AdvertisingOperationStatus.Failed,
                        "Advertising placement is not registered.");
                }

                if (!placement.Definition.Enabled || placement.AdUnitId.Length == 0)
                {
                    return Operation(
                        placementId,
                        AdvertisingOperationStatus.Skipped,
                        "Advertising placement is disabled on this platform.");
                }

                if (!_isInitialized || !_canRequestAds)
                {
                    return Operation(
                        placementId,
                        AdvertisingOperationStatus.NotReady,
                        "AppLovin MAX is not ready to request ads.");
                }

                bool active = placement.Availability == AdvertisingAvailability.Ready ||
                    placement.Availability == AdvertisingAvailability.Loading ||
                    placement.Availability == AdvertisingAvailability.Showing;
                return active
                    ? Operation(
                        placementId,
                        AdvertisingOperationStatus.Skipped,
                        "Advertising placement is already active or ready.")
                    : null;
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

            AdvertisingShowResult rejected = TryRejectShow(request, out MaxAdvertisingPlacement placement);
            if (rejected != null)
            {
                return rejected;
            }

            if (!IsReadyMainThread(placement))
            {
                lock (_sync)
                {
                    placement.Availability = AdvertisingAvailability.Unavailable;
                }

                NotifyChanged();
                TryBeginLoadMainThread(placement, true);

                return ShowResult(request, AdvertisingShowStatus.NotReady, "MAX has no ready ad for this placement.");
            }

            MaxAdvertisingPendingShow pendingShow = ReservePendingShow(request, placement, cancellationToken, out rejected);
            if (rejected != null)
            {
                return rejected;
            }

            NotifyChanged();
            DispatchPendingShow(pendingShow, placement);

            return await WaitForCallerAsync(pendingShow.Completion.Task, cancellationToken)
                .ConfigureAwait(false);
        }

        // Validates the request against the current gateway state; returns null when the show may proceed.
        private AdvertisingShowResult TryRejectShow(AdvertisingShowRequest request, out MaxAdvertisingPlacement placement)
        {
            lock (_sync)
            {
                ThrowIfDisposedLocked();
                if (!_placementById.TryGetValue(request.PlacementId, out placement))
                {
                    return ShowResult(request, AdvertisingShowStatus.Failed, "Advertising placement is not registered.");
                }

                if (!placement.Definition.Enabled || placement.AdUnitId.Length == 0)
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
                    return ShowResult(request, AdvertisingShowStatus.NotReady, "AppLovin MAX is not ready to show ads.");
                }

                return _pendingShow != null
                    ? ShowResult(request, AdvertisingShowStatus.NotReady, "Another MAX full-screen ad owns the screen.")
                    : null;
            }
        }

        // Takes ownership of the screen for this show; returns null in rejected when the reservation succeeded.
        private MaxAdvertisingPendingShow ReservePendingShow(
            AdvertisingShowRequest request,
            MaxAdvertisingPlacement placement,
            CancellationToken cancellationToken,
            out AdvertisingShowResult rejected)
        {
            lock (_sync)
            {
                ThrowIfDisposedLocked();
                cancellationToken.ThrowIfCancellationRequested();
                if (_pendingShow != null || !_canRequestAds)
                {
                    rejected = ShowResult(
                        request,
                        AdvertisingShowStatus.NotReady,
                        "MAX presentation is no longer available.");
                    return null;
                }

                var pendingShow = new MaxAdvertisingPendingShow(request, placement);
                _pendingShow = pendingShow;
                placement.Availability = AdvertisingAvailability.Showing;
                rejected = null;
                return pendingShow;
            }
        }

        // Starts the native show unless consent changed or the service was disposed; failures complete the show.
        private void DispatchPendingShow(MaxAdvertisingPendingShow pendingShow, MaxAdvertisingPlacement placement)
        {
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
                FailPendingShow(pendingShow, placement, exception);
            }
        }

        private void FailPendingShow(MaxAdvertisingPendingShow pendingShow, MaxAdvertisingPlacement placement, Exception exception)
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

        public async Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
            string placementId,
            bool visible,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            string normalizedId = AdvertisingPlacementId.Require(placementId, nameof(placementId));
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            ThrowIfDisposed();

            AdvertisingOperationResult rejection;
            MaxAdvertisingPlacement placement = ResolveDisplayPlacement(normalizedId, out rejection);

            if (placement == null)
            {
                return rejection;
            }

            if (visible)
            {
                rejection = PrepareDisplayShow(placement);

                if (rejection != null)
                {
                    return rejection;
                }
            }

            return ApplyDisplayVisibility(placement, visible);
        }

        private MaxAdvertisingPlacement ResolveDisplayPlacement(
            string placementId,
            out AdvertisingOperationResult rejection)
        {
            rejection = null;

            lock (_sync)
            {
                ThrowIfDisposedLocked();

                if (!_placementById.TryGetValue(placementId, out MaxAdvertisingPlacement placement))
                {
                    rejection = Operation(
                        placementId,
                        AdvertisingOperationStatus.Failed,
                        "Advertising placement is not registered.");
                    return null;
                }

                if (!placement.Definition.IsDisplay)
                {
                    rejection = Operation(
                        placementId,
                        AdvertisingOperationStatus.Failed,
                        "Placement is not a banner or medium rectangle.");
                    return null;
                }

                if (!placement.Definition.Enabled ||
                    placement.AdUnitId.Length == 0)
                {
                    rejection = Operation(
                        placementId,
                        AdvertisingOperationStatus.Skipped,
                        "Advertising placement is disabled on this platform.");
                    return null;
                }

                return placement;
            }
        }

        /// <summary>
        /// Returns a result when showing is not possible or not needed yet; null when the view can be shown now.
        /// </summary>
        private AdvertisingOperationResult PrepareDisplayShow(MaxAdvertisingPlacement placement)
        {
            string placementId = placement.Definition.Id;
            bool requiresLoad;

            lock (_sync)
            {
                if (!_isInitialized || !_canRequestAds)
                {
                    return Operation(
                        placementId,
                        AdvertisingOperationStatus.NotReady,
                        "AppLovin MAX is not ready to show ads.");
                }

                requiresLoad = placement.Availability != AdvertisingAvailability.Ready || !placement.IsCreated;

                if (!requiresLoad && placement.IsVisible)
                {
                    return Operation(placementId, AdvertisingOperationStatus.Completed);
                }
            }

            if (!requiresLoad)
            {
                return null;
            }

            TryBeginLoadMainThread(placement, true);
            return Operation(
                placementId,
                AdvertisingOperationStatus.NotReady,
                "Display placement is loading and is not visible yet.");
        }

        private AdvertisingOperationResult ApplyDisplayVisibility(MaxAdvertisingPlacement placement, bool visible)
        {
            string placementId = placement.Definition.Id;

            try
            {
                if (visible)
                {
                    ShowAdViewMainThread(placement);
                }
                else
                {
                    HideAdViewMainThread(placement);
                }

                lock (_sync)
                {
                    placement.IsVisible = visible;
                }

                NotifyChanged();
                return Operation(placementId, AdvertisingOperationStatus.Completed);
            }
            catch (Exception exception)
            {
                return FailVisibility(placementId, exception);
            }
        }

        public async Task<AdvertisingOperationResult> DestroyDisplayAsync(
            string placementId,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            string normalizedId = AdvertisingPlacementId.Require(placementId, nameof(placementId));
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
                return Operation(normalizedId, AdvertisingOperationStatus.Completed);
            }
            catch (Exception exception)
            {
                return FailVisibility(normalizedId, exception);
            }
        }

        private AdvertisingOperationResult FailVisibility(string placementId, Exception exception)
        {
            SetLastError(exception.Message);
            ReportFailure(
                new AdvertisingFailure(
                    placementId,
                    ProviderKey,
                    AdvertisingFailureStage.Visibility,
                    exception.GetType().Name,
                    exception.Message));
            return Operation(placementId, AdvertisingOperationStatus.Failed, exception.Message);
        }
    }
}
