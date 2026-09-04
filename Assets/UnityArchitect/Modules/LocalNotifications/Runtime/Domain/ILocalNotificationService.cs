using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.LocalNotifications
{
    public interface ILocalNotificationService
    {
        LocalNotificationServiceSnapshot Current { get; }

        event Action<LocalNotificationServiceSnapshot> Changed;
        event Action<LocalNotificationOpened> Opened;

        Task InitializeAsync(
            CancellationToken cancellationToken = default);

        Task<LocalNotificationAuthorizationStatus> RefreshAuthorizationAsync(
            CancellationToken cancellationToken = default);

        Task<LocalNotificationAuthorizationStatus> RequestAuthorizationAsync(
            CancellationToken cancellationToken = default);

        Task<LocalNotificationOperationResult> ScheduleAsync(
            LocalNotificationRequest request,
            CancellationToken cancellationToken = default);

        Task<bool> IsOwnedAsync(
            string id,
            CancellationToken cancellationToken = default);

        Task<LocalNotificationOperationResult> CancelAsync(
            string id,
            CancellationToken cancellationToken = default);

        Task<LocalNotificationOperationResult> CancelGroupAsync(
            string group,
            CancellationToken cancellationToken = default);

        Task<LocalNotificationOperationResult> CancelAllOwnedAsync(
            CancellationToken cancellationToken = default);

        Task<LocalNotificationOperationResult> ClearBadgeAsync(
            CancellationToken cancellationToken = default);

        Task<LocalNotificationOperationResult> OpenSettingsAsync(
            CancellationToken cancellationToken = default);
    }
}
