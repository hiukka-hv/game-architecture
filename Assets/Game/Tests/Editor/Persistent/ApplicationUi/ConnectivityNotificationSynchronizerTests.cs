using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent.ApplicationUi.InAppNotifications;
using NUnit.Framework;
using UnityArchitect.Systems.Network;

namespace Game.Tests.Persistent.ApplicationUi
{
    public sealed class ConnectivityNotificationSynchronizerTests
    {
        [Test]
        public async Task Initialize_WhenConnectionUnavailable_ShowsWarningBanner()
        {
            RecordingNotifications notifications =
                new RecordingNotifications();
            MutableNetworkStatus network =
                new MutableNetworkStatus(NetworkConnectionType.Unavailable);
            ConnectivityNotificationSynchronizer synchronizer =
                new ConnectivityNotificationSynchronizer(
                    notifications,
                    network,
                    "ui.system.network.no_connection");

            await synchronizer.InitializeAsync().AsTask();

            InAppNotificationRequest request = notifications.LastShown;
            Assert.That(request, Is.Not.Null);
            Assert.That(
                request.Id,
                Is.EqualTo(ConnectivityNotificationSynchronizer.NotificationId));
            Assert.That(
                request.Severity,
                Is.EqualTo(InAppNotificationSeverity.Warning));
            Assert.That(
                request.Lifetime,
                Is.EqualTo(InAppNotificationLifetime.UntilDismissed));

            await synchronizer.ShutdownAsync().AsTask();
        }

        [TestCase(NetworkConnectionType.Unknown)]
        [TestCase(NetworkConnectionType.Carrier)]
        [TestCase(NetworkConnectionType.LocalAreaNetwork)]
        public async Task Initialize_WhenConnectionIsNotUnavailable_DoesNotShow(
            NetworkConnectionType connectionType)
        {
            RecordingNotifications notifications =
                new RecordingNotifications();
            MutableNetworkStatus network =
                new MutableNetworkStatus(connectionType);
            ConnectivityNotificationSynchronizer synchronizer =
                new ConnectivityNotificationSynchronizer(
                    notifications,
                    network,
                    "ui.system.network.no_connection");

            await synchronizer.InitializeAsync().AsTask();

            Assert.That(notifications.LastShown, Is.Null);

            await synchronizer.ShutdownAsync().AsTask();
        }

        [Test]
        public async Task Changed_WhenConnectionRecovers_DismissesBanner()
        {
            RecordingNotifications notifications =
                new RecordingNotifications();
            MutableNetworkStatus network =
                new MutableNetworkStatus(NetworkConnectionType.Unavailable);
            ConnectivityNotificationSynchronizer synchronizer =
                new ConnectivityNotificationSynchronizer(
                    notifications,
                    network,
                    "ui.system.network.no_connection");

            await synchronizer.InitializeAsync().AsTask();
            network.Set(NetworkConnectionType.LocalAreaNetwork);

            Assert.That(
                notifications.Dismissed,
                Does.Contain(ConnectivityNotificationSynchronizer.NotificationId));

            await synchronizer.ShutdownAsync().AsTask();
        }

        private sealed class RecordingNotifications : IInAppNotificationService
        {
            public InAppNotificationRequest LastShown { get; private set; }
            public List<InAppNotificationId> Dismissed { get; } =
                new List<InAppNotificationId>();

            public void Show(InAppNotificationRequest request)
            {
                LastShown = request;
            }

            public bool Dismiss(InAppNotificationId id)
            {
                Dismissed.Add(id);
                return true;
            }

            public bool IsVisible(InAppNotificationId id)
            {
                return LastShown != null && LastShown.Id == id;
            }
        }

        private sealed class MutableNetworkStatus : INetworkStatus
        {
            public NetworkConnectionType ConnectionType { get; private set; }
            public bool HasNetworkInterface =>
                ConnectionType == NetworkConnectionType.Carrier ||
                ConnectionType == NetworkConnectionType.LocalAreaNetwork;

            public event Action<NetworkConnectionType> Changed;

            public MutableNetworkStatus(NetworkConnectionType connectionType)
            {
                ConnectionType = connectionType;
            }

            public void Set(NetworkConnectionType connectionType)
            {
                ConnectionType = connectionType;
                Changed?.Invoke(connectionType);
            }
        }
    }
}
