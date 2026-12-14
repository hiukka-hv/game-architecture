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

        Task<LocalNotificationAuthorizationStatus> RefreshAuthorizationAsync(CancellationToken cancellationToken);

        Task<LocalNotificationAuthorizationStatus> RequestAuthorizationAsync(CancellationToken cancellationToken);

        Task ScheduleAsync(LocalNotificationProviderRequest request, CancellationToken cancellationToken);

        Task CancelAsync(int nativeId, CancellationToken cancellationToken);

        Task ClearBadgeAsync(CancellationToken cancellationToken);

        Task OpenSettingsAsync(CancellationToken cancellationToken);
    }
}
