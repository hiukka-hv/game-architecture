using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.LocalNotifications
{
    public interface ILocalNotificationProvider
    {
        bool IsSupported { get; }
        LocalNotificationAuthorizationStatus Authorization { get; }

        event Action<LocalNotificationProviderOpened> Opened;

        Task InitializeAsync(CancellationToken cancellationToken);

        Task<LocalNotificationAuthorizationStatus> RefreshAuthorizationAsync(
            CancellationToken cancellationToken);

        Task<LocalNotificationAuthorizationStatus> RequestAuthorizationAsync(
            CancellationToken cancellationToken);

        Task ScheduleAsync(
            LocalNotificationProviderRequest request,
            CancellationToken cancellationToken);

        Task CancelAsync(
            int nativeId,
            CancellationToken cancellationToken);

        Task ClearBadgeAsync(CancellationToken cancellationToken);

        Task OpenSettingsAsync(CancellationToken cancellationToken);
    }

    public sealed class LocalNotificationProviderRequest
    {
        public int NativeId { get; }
        public LocalNotificationRequest Notification { get; }

        public LocalNotificationProviderRequest(
            int nativeId,
            LocalNotificationRequest notification)
        {
            if (nativeId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(nativeId));
            }

            NativeId = nativeId;
            Notification = notification
                ?? throw new ArgumentNullException(nameof(notification));
        }
    }

    public sealed class LocalNotificationProviderOpened
    {
        public int NativeId { get; }
        public string Payload { get; }

        public LocalNotificationProviderOpened(
            int nativeId,
            string payload)
        {
            NativeId = nativeId;
            Payload = payload ?? string.Empty;
        }
    }
}
