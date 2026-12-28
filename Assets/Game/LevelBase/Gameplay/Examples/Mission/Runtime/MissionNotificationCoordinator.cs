using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent.ApplicationUi.InAppNotifications;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;
using Game.Gameplay;

namespace Game.Mission
{
    internal sealed class MissionNotificationCoordinator : IDisposable
    {
        private static readonly InAppNotificationId LowTimeId =
            new InAppNotificationId("gameplay.mission.low_time");
        private static readonly InAppNotificationId MilestoneId =
            new InAppNotificationId("gameplay.mission.milestone");

        private readonly MissionConfig _config;
        private readonly MissionSnapshotEventChannel _snapshots;
        private readonly IInAppNotificationService _notifications;
        private readonly MissionSensoryFeedback _sensory;
        private readonly MissionResultRepository _results;
        private readonly IUIPopupService _popups;
        private readonly string _winPopupRoute;
        private readonly string _losePopupRoute;
        private readonly ILogService _logging;
        private readonly CancellationTokenSource _lifetimeSource =
            new CancellationTokenSource();

        private IDisposable _subscription;
        private IInAppNotificationHandle _lowTimeNotification;
        private IInAppNotificationHandle _milestoneNotification;
        private int _lastCollectedEnergy;
        private bool _warningShown;
        private Task<MissionResult> _recordTask;
        private Task _presentationTask;
        private bool _presentationHandled;
        private int _attempt;
        private int _activationVersion;
        private bool _disposed;

        public MissionNotificationCoordinator(
            MissionConfig config,
            MissionSnapshotEventChannel snapshots,
            IInAppNotificationService notifications,
            MissionSensoryFeedback sensory,
            MissionResultRepository results,
            IUIPopupService popups,
            string winPopupRoute,
            string losePopupRoute,
            ILogService logging)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _snapshots = snapshots
                ?? throw new ArgumentNullException(nameof(snapshots));
            _notifications = notifications
                ?? throw new ArgumentNullException(nameof(notifications));
            _sensory = sensory
                ?? throw new ArgumentNullException(nameof(sensory));
            _results = results
                ?? throw new ArgumentNullException(nameof(results));
            _popups = popups ?? throw new ArgumentNullException(nameof(popups));
            _winPopupRoute = string.IsNullOrWhiteSpace(winPopupRoute)
                ? throw new ArgumentException("Win popup route is required.", nameof(winPopupRoute))
                : winPopupRoute;
            _losePopupRoute = string.IsNullOrWhiteSpace(losePopupRoute)
                ? throw new ArgumentException("Lose popup route is required.", nameof(losePopupRoute))
                : losePopupRoute;
            _logging = logging
                ?.For<MissionNotificationCoordinator>()
                ?? throw new ArgumentNullException(nameof(logging));
        }

        internal void Activate()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(MissionNotificationCoordinator));
            }
            if (_subscription != null)
            {
                return;
            }

            int version = ++_activationVersion;
            _subscription = _snapshots.Subscribe(snapshot =>
            {
                if (version == _activationVersion)
                {
                    ObserveSnapshot(snapshot);
                }
            });
        }

        internal void BeginAttempt()
        {
            Deactivate();
            _attempt++;
            _lastCollectedEnergy = 0;
            _warningShown = false;
            _recordTask = null;
            _presentationTask = null;
            _presentationHandled = false;
            Activate();
        }

        internal void Deactivate()
        {
            _activationVersion++;
            IDisposable subscription = _subscription;
            _subscription = null;
            try
            {
                subscription?.Dispose();
            }
            finally
            {
                try
                {
                    Release(ref _lowTimeNotification);
                }
                finally
                {
                    Release(ref _milestoneNotification);
                }
            }
        }

        internal async void ObserveSnapshot(MissionSnapshot snapshot)
        {
            if (_disposed)
            {
                return;
            }
            CancellationToken token = _lifetimeSource.Token;
            try
            {
                await ProcessAsync(snapshot, token);
            }
            catch (OperationCanceledException)
                when (token.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Error(
                    "Processing mission presentation feedback failed.",
                    exception);
            }
        }

        internal async Task ProcessAsync(MissionSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(MissionNotificationCoordinator));
            }

            cancellationToken.ThrowIfCancellationRequested();
            int version = _activationVersion;
            if (!snapshot.IsCompleted)
            {
                if (_recordTask == null)
                {
                    await PresentFeedbackAsync(snapshot, version, cancellationToken);
                }
                return;
            }

            if (_presentationHandled)
            {
                return;
            }

            MissionResult result = await RecordOnceAsync(snapshot);
            while (IsCurrent(version, cancellationToken) && !_presentationHandled)
            {
                Task pending = _presentationTask;
                if (pending != null)
                {
                    await pending;
                    continue;
                }

                TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _presentationTask = completion.Task;
                _ = CompletePresentationAsync(result, version, cancellationToken, completion);
                await completion.Task;
            }
        }

        private async Task CompletePresentationAsync(MissionResult result, int version, CancellationToken cancellationToken,
            TaskCompletionSource<bool> completion)
        {
            try
            {
                await PresentResultAsync(result, version, cancellationToken);
                ClearPresentation(completion.Task);
                completion.TrySetResult(true);
            }
            catch (Exception exception)
            {
                ClearPresentation(completion.Task);
                completion.TrySetException(exception);
            }
        }

        private void ClearPresentation(Task finished)
        {
            if (ReferenceEquals(_presentationTask, finished))
            {
                _presentationTask = null;
            }
        }

        private async Task PresentResultAsync(MissionResult result, int version, CancellationToken cancellationToken)
        {
            MissionSnapshot snapshot = result.Snapshot;
            int attempt = _attempt;
            await PresentFeedbackAsync(snapshot, version, cancellationToken);
            if (!IsCurrent(version, cancellationToken))
            {
                return;
            }

            await TryFeedbackAsync(() =>
            {
                Release(ref _lowTimeNotification);
                return Task.CompletedTask;
            });
            await TryFeedbackAsync(() => _sensory.PlayResultAsync(snapshot.IsSuccessful, cancellationToken));
            if (!IsCurrent(version, cancellationToken))
            {
                return;
            }

            await _popups.PresentAsync(new UINavigationRequest(snapshot.IsSuccessful ? _winPopupRoute : _losePopupRoute, result),
                UIPopupPresentationMode.ReplaceCurrent, cancellationToken);
            _presentationHandled |= attempt == _attempt;
        }

        private Task<MissionResult> RecordOnceAsync(MissionSnapshot snapshot)
        {
            if (_recordTask != null)
            {
                return _recordTask;
            }

            // An admitted completion owns its durable commit independently of presentation.
            TaskCompletionSource<MissionResult> completion = new TaskCompletionSource<MissionResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            _recordTask = completion.Task;
            _ = CompleteRecordAsync(snapshot, completion);
            return _recordTask;
        }

        private async Task CompleteRecordAsync(MissionSnapshot snapshot, TaskCompletionSource<MissionResult> completion)
        {
            try
            {
                MissionResult result = await _results.RecordAsync(snapshot, CancellationToken.None);
                completion.TrySetResult(result);
            }
            catch (Exception exception)
            {
                // Retain the outcome; an ambiguous persistence failure must not duplicate the result.
                completion.TrySetException(exception);
            }
        }

        private async Task PresentFeedbackAsync(MissionSnapshot snapshot, int version, CancellationToken cancellationToken)
        {
            if (snapshot.CollectedEnergy > _lastCollectedEnergy)
            {
                _lastCollectedEnergy = snapshot.CollectedEnergy;
                await TryFeedbackAsync(() => _sensory.PlayCollectedAsync(cancellationToken));
                if (IsCurrent(version, cancellationToken) && (snapshot.IsCompleted || _recordTask == null) &&
                    snapshot.CollectedEnergy == _lastCollectedEnergy &&
                    snapshot.CollectedEnergy % _config.MilestoneEnergyInterval == 0)
                {
                    await TryFeedbackAsync(() =>
                    {
                        IInAppNotificationHandle next = _notifications.Show(new InAppNotificationRequest(
                            MilestoneId, "ui.gameplay.notification.milestone", InAppNotificationSeverity.Success,
                            InAppNotificationLifetime.Transient, snapshot.CollectedEnergy, snapshot.TargetEnergy));
                        if (IsCurrent(version, cancellationToken))
                        {
                            Replace(ref _milestoneNotification, next);
                        }
                        else
                        {
                            next?.Dispose();
                        }
                        return Task.CompletedTask;
                    });
                }
            }

            if (IsCurrent(version, cancellationToken) && _recordTask == null && !_warningShown &&
                snapshot.IsRunning && snapshot.RemainingSeconds <= _config.LowTimeWarningSeconds)
            {
                _warningShown = true;
                await TryFeedbackAsync(() =>
                {
                    IInAppNotificationHandle next = _notifications.Show(new InAppNotificationRequest(
                        LowTimeId, "ui.gameplay.notification.low_time", InAppNotificationSeverity.Warning,
                        InAppNotificationLifetime.UntilDismissed));
                    if (!IsCurrent(version, cancellationToken))
                    {
                        next?.Dispose();
                        return Task.CompletedTask;
                    }

                    Replace(ref _lowTimeNotification, next);
                    return _sensory.PlayWarningAsync(cancellationToken);
                });
            }
        }

        private async Task TryFeedbackAsync(Func<Task> operation)
        {
            try
            {
                await operation();
            }
            catch (Exception exception)
            {
                _logging.Error("Playing mission presentation feedback failed.", exception);
            }
        }

        private bool IsCurrent(int version, CancellationToken cancellationToken)
        {
            return !_disposed && version == _activationVersion && !cancellationToken.IsCancellationRequested;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            try
            {
                Deactivate();
            }
            finally
            {
                try
                {
                    _lifetimeSource.Cancel();
                }
                finally
                {
                    _lifetimeSource.Dispose();
                }
            }
        }

        private static void Replace(
            ref IInAppNotificationHandle current,
            IInAppNotificationHandle next)
        {
            IInAppNotificationHandle previous = current;
            current = next;
            previous?.Dispose();
        }

        private static void Release(
            ref IInAppNotificationHandle notification)
        {
            IInAppNotificationHandle previous = notification;
            notification = null;
            previous?.Dispose();
        }
    }
}
