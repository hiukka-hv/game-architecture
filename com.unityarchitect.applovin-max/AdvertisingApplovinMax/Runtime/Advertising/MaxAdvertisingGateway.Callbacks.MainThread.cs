using System;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed partial class MaxAdvertisingGateway
    {
        private void HandleLoadedMainThread(string adUnitId, AdvertisingFormat format, MaxAdvertisingPlacement owner, int generation)
        {
            MaxAdvertisingPlacement placement;

            lock (_sync)
            {
                if (!IsLoadOwnerLocked(adUnitId, format, owner, generation, out placement))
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

        private void HandleLoadFailedMainThread(
            string adUnitId,
            AdvertisingFormat format,
            string errorCode,
            string message,
            MaxAdvertisingPlacement owner,
            int generation)
        {
            MaxAdvertisingPlacement placement;
            bool shouldRetry;
            string error;

            lock (_sync)
            {
                if (!IsLoadOwnerLocked(adUnitId, format, owner, generation, out placement))
                {
                    return;
                }

                error = string.IsNullOrEmpty(message)
                    ? $"MAX failed to load '{placement.Definition.Id}'."
                    : message;
                _lastError = error;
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
                    error,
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
                if (!TryGetActiveShowLocked(adUnitId, format, owner, out MaxAdvertisingPendingShow pendingShow))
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
                if (!TryGetActiveShowLocked(adUnitId, format, owner, out pendingShow))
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
            string errorCode,
            string message,
            MaxAdvertisingPendingShow owner)
        {
            MaxAdvertisingPendingShow pendingShow;
            string error;

            lock (_sync)
            {
                if (!TryGetActiveShowLocked(adUnitId, format, owner, out pendingShow))
                {
                    return;
                }

                _pendingShow = null;
                pendingShow.Placement.Availability = AdvertisingAvailability.Unavailable;
                error = string.IsNullOrEmpty(message)
                    ? $"MAX failed to display '{pendingShow.Placement.Definition.Id}'."
                    : message;
                _lastError = error;
            }

            pendingShow.Completion.TrySetResult(
                CreateShowResult(
                    pendingShow,
                    pendingShow.RewardEarned ? AdvertisingShowStatus.RewardEarned : AdvertisingShowStatus.Failed,
                    error));
            ReportFailure(
                new AdvertisingFailure(
                    pendingShow.Placement.Definition.Id,
                    ProviderKey,
                    AdvertisingFailureStage.Show,
                    errorCode,
                    error,
                    true));
            NotifyChanged();
            TryBeginLoadMainThread(pendingShow.Placement, true);
        }

        private void HandleClickMainThread(string adUnitId, AdvertisingFormat format, string network)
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

        private static AdvertisingRevenuePrecision ResolveRevenuePrecision(string value)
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

        private bool IsLoadOwnerLocked(
            string adUnitId,
            AdvertisingFormat format,
            MaxAdvertisingPlacement owner,
            int generation,
            out MaxAdvertisingPlacement placement)
        {
            return TryGetPlacementLocked(adUnitId, format, out placement) &&
                ReferenceEquals(placement, owner) &&
                placement.AcceptsLoadCallback(generation);
        }

        private bool TryCaptureLoadOwner(
            string adUnitId,
            AdvertisingFormat format,
            out MaxAdvertisingPlacement placement,
            out int generation)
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
