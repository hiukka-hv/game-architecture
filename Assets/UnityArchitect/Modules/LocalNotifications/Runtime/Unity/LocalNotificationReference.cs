using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.LocalNotifications;

namespace UnityArchitect.Platforms.Unity.LocalNotifications
{
    [Serializable]
    public struct LocalNotificationReference
    {
        [SerializeField]
        private LocalNotificationTemplate template;

        public LocalNotificationTemplate Template => template;
        public bool IsAssigned => template != null;
        public string NotificationId =>
            template == null ? string.Empty : template.NotificationId;

        public LocalNotificationReference(
            LocalNotificationTemplate template)
        {
            this.template = template;
        }

        public LocalNotificationTemplate RequireTemplate()
        {
            if (template == null)
            {
                throw new InvalidOperationException(
                    "A Local Notification Template must be assigned.");
            }

            return template;
        }

        public override string ToString()
        {
            return NotificationId;
        }
    }

    public static class LocalNotificationServiceReferenceExtensions
    {
        public static Task<LocalNotificationOperationResult> ScheduleAsync(
            this ILocalNotificationService service,
            LocalNotificationReference notification,
            CancellationToken cancellationToken = default)
        {
            RequireService(service);
            LocalNotificationRequest request = notification
                .RequireTemplate()
                .CreateRequest();
            return service.ScheduleAsync(request, cancellationToken);
        }

        public static Task<LocalNotificationOperationResult> ScheduleAsync(
            this ILocalNotificationService service,
            LocalNotificationReference notification,
            string payload,
            CancellationToken cancellationToken = default)
        {
            RequireService(service);
            LocalNotificationRequest request = notification
                .RequireTemplate()
                .CreateRequest(payload);
            return service.ScheduleAsync(request, cancellationToken);
        }

        public static Task<LocalNotificationOperationResult> ScheduleAsync(
            this ILocalNotificationService service,
            LocalNotificationReference notification,
            LocalNotificationContent content,
            string payload = "",
            CancellationToken cancellationToken = default)
        {
            RequireService(service);
            LocalNotificationRequest request = notification
                .RequireTemplate()
                .CreateRequest(content, payload);
            return service.ScheduleAsync(request, cancellationToken);
        }

        public static Task<LocalNotificationOperationResult> ScheduleAsync(
            this ILocalNotificationService service,
            LocalNotificationReference notification,
            LocalNotificationSchedule schedule,
            string payload = "",
            CancellationToken cancellationToken = default)
        {
            RequireService(service);
            LocalNotificationRequest request = notification
                .RequireTemplate()
                .CreateRequest(schedule, payload);
            return service.ScheduleAsync(request, cancellationToken);
        }

        public static Task<LocalNotificationOperationResult> ScheduleAsync(
            this ILocalNotificationService service,
            LocalNotificationReference notification,
            LocalNotificationContent content,
            LocalNotificationSchedule schedule,
            string payload = "",
            CancellationToken cancellationToken = default)
        {
            RequireService(service);
            LocalNotificationRequest request = notification
                .RequireTemplate()
                .CreateRequest(content, schedule, payload);
            return service.ScheduleAsync(request, cancellationToken);
        }

        public static Task<LocalNotificationOperationResult> CancelAsync(
            this ILocalNotificationService service,
            LocalNotificationReference notification,
            CancellationToken cancellationToken = default)
        {
            RequireService(service);
            return service.CancelAsync(
                notification.RequireTemplate().NotificationId,
                cancellationToken);
        }

        private static void RequireService(
            ILocalNotificationService service)
        {
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }
        }
    }
}
