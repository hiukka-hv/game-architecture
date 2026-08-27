using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Persistent.Network;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.Scheduling;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    internal sealed class ConnectivityPresentationCoordinator :
        ISceneServiceLifetime
    {
        internal static readonly InAppNotificationId UnavailableNotificationId =
            new InAppNotificationId("system.connectivity.unavailable");

        internal static readonly InAppNotificationId RestoredNotificationId =
            new InAppNotificationId("system.connectivity.restored");

        private readonly IInAppNotificationService _notifications;
        private readonly IConnectivityGate _connectivityGate;
        private readonly IScheduler _scheduler;
        private readonly ConnectivityPresentationConfig _config;

        private IInAppNotificationHandle _unavailableNotification;
        private IInAppNotificationHandle _restoredNotification;
        private IScheduledTask _pendingLoss;
        private IScheduledTask _preferredReminder;
        private bool _wasUnavailablePresented;
        private bool _initialized;

        public ConnectivityPresentationCoordinator(
            IInAppNotificationService notifications,
            IConnectivityGate connectivityGate,
            IScheduler scheduler,
            ConnectivityPresentationConfig config)
        {
            _notifications = notifications
                ?? throw new ArgumentNullException(nameof(notifications));
            _connectivityGate = connectivityGate
                ?? throw new ArgumentNullException(nameof(connectivityGate));
            _scheduler = scheduler
                ?? throw new ArgumentNullException(nameof(scheduler));
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _config.Validate();
        }

        public UniTask InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            if (_initialized)
            {
                return UniTask.CompletedTask;
            }

            cancellationToken.ThrowIfCancellationRequested();
            _connectivityGate.Changed += OnConnectivityChanged;
            _initialized = true;

            try
            {
                Apply(_connectivityGate.Current);
            }
            catch
            {
                _connectivityGate.Changed -= OnConnectivityChanged;
                _initialized = false;
                throw;
            }

            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            if (!_initialized)
            {
                return UniTask.CompletedTask;
            }

            _connectivityGate.Changed -= OnConnectivityChanged;
            CancelPendingLoss();
            CancelPreferredReminder();
            ReleaseUnavailableNotification();
            ReleaseRestoredNotification();
            _initialized = false;
            return UniTask.CompletedTask;
        }

        private void OnConnectivityChanged(ConnectivitySnapshot snapshot)
        {
            Apply(snapshot);
        }

        private void Apply(ConnectivitySnapshot snapshot)
        {
            if (snapshot.State == ConnectivityState.Unknown ||
                snapshot.State == ConnectivityState.Checking)
            {
                return;
            }

            IConnectivityGate.AccessResult result = _connectivityGate.Evaluate(
                _config.AccessPolicy,
                snapshot);

            if (result.Decision == IConnectivityGate.AccessDecision.Allowed)
            {
                CancelPendingLoss();
                CancelPreferredReminder();
                ReleaseUnavailableNotification();

                if (_wasUnavailablePresented && _config.ShowRecoveryToast)
                {
                    ShowRecoveryToast();
                }

                _wasUnavailablePresented = false;

                return;
            }

            if (_config.AccessPolicy.Access !=
                ConnectivityAccessPolicy.AccessMode.OnlinePreferred)
            {
                _wasUnavailablePresented = true;
                CancelPendingLoss();
                CancelPreferredReminder();
                ReleaseUnavailableNotification();
                return;
            }

            ReleaseRestoredNotification();
            if (_preferredReminder != null || _pendingLoss != null)
            {
                return;
            }

            if (_config.LossGraceSeconds <= 0f)
            {
                ShowUnavailableToastAndScheduleReminder();
                return;
            }

            _pendingLoss = _scheduler.Schedule(
                TimeSpan.FromSeconds(_config.LossGraceSeconds),
                ShowUnavailableAfterGrace,
                ScheduleTimeMode.Unscaled);
        }

        private void ShowUnavailableAfterGrace()
        {
            _pendingLoss = null;
            ShowUnavailableToastAndScheduleReminder();
        }

        private void ShowUnavailableToastAndScheduleReminder()
        {
            _wasUnavailablePresented = true;
            ReleaseUnavailableNotification();
            _unavailableNotification = _notifications.Show(
                new InAppNotificationRequest(
                    UnavailableNotificationId,
                    _config.UnavailableMessageKey,
                    InAppNotificationSeverity.Warning,
                    InAppNotificationLifetime.Transient));
            _preferredReminder = _scheduler.Schedule(
                TimeSpan.FromSeconds(
                    _config.PreferredReminderIntervalSeconds),
                ShowPreferredReminder,
                ScheduleTimeMode.Unscaled);
        }

        private void ShowPreferredReminder()
        {
            _preferredReminder = null;
            IConnectivityGate.AccessResult result =
                _connectivityGate.Evaluate(
                    _config.AccessPolicy,
                    _connectivityGate.Current);
            if (result.Decision ==
                IConnectivityGate.AccessDecision.Degraded)
            {
                ShowUnavailableToastAndScheduleReminder();
            }
        }

        private void ShowRecoveryToast()
        {
            ReleaseRestoredNotification();
            _restoredNotification = _notifications.Show(
                new InAppNotificationRequest(
                    RestoredNotificationId,
                    _config.RestoredMessageKey,
                    InAppNotificationSeverity.Success,
                    InAppNotificationLifetime.Transient));
        }

        private void CancelPendingLoss()
        {
            _pendingLoss?.Dispose();
            _pendingLoss = null;
        }

        private void CancelPreferredReminder()
        {
            _preferredReminder?.Dispose();
            _preferredReminder = null;
        }

        private void ReleaseUnavailableNotification()
        {
            _unavailableNotification?.Dispose();
            _unavailableNotification = null;
        }

        private void ReleaseRestoredNotification()
        {
            _restoredNotification?.Dispose();
            _restoredNotification = null;
        }
    }
}
