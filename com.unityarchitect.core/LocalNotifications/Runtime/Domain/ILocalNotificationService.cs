using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.LocalNotifications
{
    /// <summary>
    /// Schedules and cancels local notifications on the device. Every notification is owned by the service and
    /// tracked in a registry, so cancelling never touches notifications the app did not schedule.
    /// </summary>
    public interface ILocalNotificationService
    {
        /// <summary>Gets the latest snapshot of the service state and permission status.</summary>
        LocalNotificationServiceSnapshot Current { get; }

        /// <summary>Raised after <see cref="Current"/> changes.</summary>
        event Action<LocalNotificationServiceSnapshot> Changed;

        /// <summary>Raised when the user opens the app from one of this app's notifications.</summary>
        event Action<LocalNotificationOpened> Opened;

        /// <summary>Starts the provider and loads the registry; repeated calls share one initialization.</summary>
        Task InitializeAsync(CancellationToken cancellationToken = default);

        /// <summary>Reads the current permission status without prompting the user.</summary>
        Task<LocalNotificationAuthorizationStatus> RefreshAuthorizationAsync(
            CancellationToken cancellationToken = default);

        /// <summary>Asks the user for notification permission when it has not been decided yet.</summary>
        Task<LocalNotificationAuthorizationStatus> RequestAuthorizationAsync(
            CancellationToken cancellationToken = default);

        /// <summary>Schedules the notification, replacing an earlier one with the same id.</summary>
        Task<LocalNotificationOperationResult> ScheduleAsync(
            LocalNotificationRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>Returns whether the id belongs to a notification scheduled through this service.</summary>
        Task<bool> IsOwnedAsync(string id, CancellationToken cancellationToken = default);

        /// <summary>Cancels one owned notification.</summary>
        Task<LocalNotificationOperationResult> CancelAsync(string id, CancellationToken cancellationToken = default);

        /// <summary>Cancels every owned notification in the group.</summary>
        Task<LocalNotificationOperationResult> CancelGroupAsync(
            string group,
            CancellationToken cancellationToken = default);

        /// <summary>Cancels every notification this service owns.</summary>
        Task<LocalNotificationOperationResult> CancelAllOwnedAsync(CancellationToken cancellationToken = default);

        /// <summary>Clears the app icon badge where the platform supports it.</summary>
        Task<LocalNotificationOperationResult> ClearBadgeAsync(CancellationToken cancellationToken = default);

        /// <summary>Opens the system notification settings so the user can re-enable a blocked permission.</summary>
        Task<LocalNotificationOperationResult> OpenSettingsAsync(CancellationToken cancellationToken = default);
    }
}
