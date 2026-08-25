using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Network;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    internal sealed class ConnectivityNotificationSynchronizer :
        ISceneServiceLifetime
    {
        internal static readonly InAppNotificationId NotificationId =
            new InAppNotificationId("system.connectivity.no_interface");

        private readonly IInAppNotificationService _notifications;
        private readonly INetworkStatus _networkStatus;
        private readonly string _messageKey;

        private bool _initialized;

        public ConnectivityNotificationSynchronizer(
            IInAppNotificationService notifications,
            INetworkStatus networkStatus,
            string messageKey)
        {
            _notifications = notifications
                ?? throw new ArgumentNullException(nameof(notifications));
            _networkStatus = networkStatus
                ?? throw new ArgumentNullException(nameof(networkStatus));

            if (string.IsNullOrWhiteSpace(messageKey))
            {
                throw new ArgumentException(
                    "No-network localization key is required.",
                    nameof(messageKey));
            }

            _messageKey = messageKey;
        }

        public UniTask InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            if (_initialized)
            {
                return UniTask.CompletedTask;
            }

            cancellationToken.ThrowIfCancellationRequested();
            _networkStatus.Changed += OnConnectionTypeChanged;
            _initialized = true;

            try
            {
                Apply(_networkStatus.ConnectionType);
            }
            catch
            {
                _networkStatus.Changed -= OnConnectionTypeChanged;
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

            _networkStatus.Changed -= OnConnectionTypeChanged;
            _notifications.Dismiss(NotificationId);
            _initialized = false;
            return UniTask.CompletedTask;
        }

        private void OnConnectionTypeChanged(NetworkConnectionType connectionType)
        {
            Apply(connectionType);
        }

        private void Apply(NetworkConnectionType connectionType)
        {
            if (connectionType == NetworkConnectionType.Unavailable)
            {
                _notifications.Show(
                    new InAppNotificationRequest(
                        NotificationId,
                        _messageKey,
                        InAppNotificationSeverity.Warning,
                        InAppNotificationLifetime.UntilDismissed));
                return;
            }

            _notifications.Dismiss(NotificationId);
        }
    }
}
