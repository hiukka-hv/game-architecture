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
        private int _lossVersion;
        private int _reminderVersion;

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
                ShutdownAsync().GetAwaiter().GetResult();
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

            _initialized = false;
            _connectivityGate.Changed -= OnConnectivityChanged;
            CancelPendingLoss();
            CancelPreferredReminder();
            ReleaseUnavailableNotification();
            ReleaseRestoredNotification();
            _wasUnavailablePresented = false;
            return UniTask.CompletedTask;
        }

        private void OnConnectivityChanged(ConnectivitySnapshot snapshot)
        {
            Apply(snapshot);
        }

        private void Apply(ConnectivitySnapshot snapshot)
        {
            if (!_initialized || snapshot.State == ConnectivityState.Unknown ||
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

            int version = ++_lossVersion;
            _pendingLoss = _scheduler.Schedule(
                TimeSpan.FromSeconds(_config.LossGraceSeconds),
                () => ShowUnavailableAfterGrace(version),
                ScheduleTimeMode.Unscaled);
        }

        private void ShowUnavailableAfterGrace(int version)
        {
            if (!_initialized || version != _lossVersion)
            {
                return;
            }
            _pendingLoss = null;
            ShowUnavailableToastAndScheduleReminder();
        }

        private void ShowUnavailableToastAndScheduleReminder()
        {
            if (!_initialized)
            {
                return;
            }
            _wasUnavailablePresented = true;
            ReleaseUnavailableNotification();
            IInAppNotificationHandle notification = _notifications.Show(
                new InAppNotificationRequest(
                    UnavailableNotificationId,
                    _config.UnavailableMessageKey,
                    InAppNotificationSeverity.Warning,
                    InAppNotificationLifetime.Transient));
            if (!_initialized)
            {
                notification.Dispose();
                return;
            }

            _unavailableNotification = notification;
            int version = ++_reminderVersion;
            _preferredReminder = _scheduler.Schedule(
                TimeSpan.FromSeconds(
                    _config.PreferredReminderIntervalSeconds),
                () => ShowPreferredReminder(version),
                ScheduleTimeMode.Unscaled);
        }

        private void ShowPreferredReminder(int version)
        {
            if (!_initialized || version != _reminderVersion)
            {
                return;
            }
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
            _lossVersion++;
            IScheduledTask pending = _pendingLoss;
            _pendingLoss = null;
            pending?.Dispose();
        }

        private void CancelPreferredReminder()
        {
            _reminderVersion++;
            IScheduledTask pending = _preferredReminder;
            _preferredReminder = null;
            pending?.Dispose();
        }

        private void ReleaseUnavailableNotification()
        {
            IInAppNotificationHandle previous = _unavailableNotification;
            _unavailableNotification = null;
            previous?.Dispose();
        }

        private void ReleaseRestoredNotification()
        {
            IInAppNotificationHandle previous = _restoredNotification;
            _restoredNotification = null;
            previous?.Dispose();
        }
    }
}
