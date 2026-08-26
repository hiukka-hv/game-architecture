using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent.ApplicationUi.InAppNotifications;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.Gameplay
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
        private readonly string _resultPopupRoute;
        private readonly ILogService _logging;
        private readonly CancellationTokenSource _lifetimeSource =
            new CancellationTokenSource();

        private IDisposable _subscription;
        private IInAppNotificationHandle _lowTimeNotification;
        private IInAppNotificationHandle _milestoneNotification;
        private int _lastCollectedEnergy;
        private bool _warningShown;
        private bool _completionHandled;

        public MissionNotificationCoordinator(
            MissionConfig config,
            MissionSnapshotEventChannel snapshots,
            IInAppNotificationService notifications,
            MissionSensoryFeedback sensory,
            MissionResultRepository results,
            IUIPopupService popups,
            string resultPopupRoute,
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
            _resultPopupRoute = string.IsNullOrWhiteSpace(resultPopupRoute)
                ? throw new ArgumentException(
                    "Result popup route is required.",
                    nameof(resultPopupRoute))
                : resultPopupRoute;
            _logging = logging
                ?.For<MissionNotificationCoordinator>()
                ?? throw new ArgumentNullException(nameof(logging));
        }

        internal void Activate()
        {
            _subscription ??= _snapshots.Subscribe(OnSnapshot);
        }

        internal void Deactivate()
        {
            _subscription?.Dispose();
            _subscription = null;
            Release(ref _lowTimeNotification);
            Release(ref _milestoneNotification);
        }

        private async void OnSnapshot(MissionSnapshot snapshot)
        {
            try
            {
                await ProcessAsync(snapshot, _lifetimeSource.Token);
            }
            catch (OperationCanceledException)
                when (_lifetimeSource.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Error(
                    "Processing mission presentation feedback failed.",
                    exception);
            }
        }

        internal async Task ProcessAsync(
            MissionSnapshot snapshot,
            CancellationToken cancellationToken = default)
        {
            bool shouldHandleCompletion =
                snapshot.IsCompleted && !_completionHandled;
            if (shouldHandleCompletion)
            {
                _completionHandled = true;
            }

            if (snapshot.CollectedEnergy > _lastCollectedEnergy)
            {
                _lastCollectedEnergy = snapshot.CollectedEnergy;
                await _sensory.PlayCollectedAsync(cancellationToken);

                if (snapshot.CollectedEnergy > 0 &&
                    snapshot.CollectedEnergy %
                        _config.MilestoneEnergyInterval == 0)
                {
                    Replace(
                        ref _milestoneNotification,
                        _notifications.Show(
                            new InAppNotificationRequest(
                                MilestoneId,
                                "ui.gameplay.notification.milestone",
                                InAppNotificationSeverity.Success,
                                InAppNotificationLifetime.Transient,
                                snapshot.CollectedEnergy,
                                snapshot.TargetEnergy)));
                }
            }

            if (!_warningShown &&
                snapshot.IsRunning &&
                snapshot.RemainingSeconds <= _config.LowTimeWarningSeconds)
            {
                _warningShown = true;
                _lowTimeNotification = _notifications.Show(
                    new InAppNotificationRequest(
                        LowTimeId,
                        "ui.gameplay.notification.low_time",
                        InAppNotificationSeverity.Warning,
                        InAppNotificationLifetime.UntilDismissed));
                await _sensory.PlayWarningAsync(cancellationToken);
            }

            if (!shouldHandleCompletion)
            {
                return;
            }

            Release(ref _lowTimeNotification);
            MissionResult result =
                await _results.RecordAsync(snapshot, cancellationToken);
            await _sensory.PlayResultAsync(
                snapshot.IsSuccessful,
                cancellationToken);
            await _popups.PresentAsync(
                new UINavigationRequest(_resultPopupRoute, result),
                UIPopupPresentationMode.ReplaceCurrent,
                cancellationToken);
        }

        public void Dispose()
        {
            Deactivate();
            _lifetimeSource.Cancel();
            _lifetimeSource.Dispose();
        }

        private static void Replace(
            ref IInAppNotificationHandle current,
            IInAppNotificationHandle next)
        {
            current?.Dispose();
            current = next;
        }

        private static void Release(
            ref IInAppNotificationHandle notification)
        {
            notification?.Dispose();
            notification = null;
        }
    }
}
