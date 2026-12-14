using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.LocalNotifications;

namespace UnityArchitect.Platforms.Unity.LocalNotifications
{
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
            return service.CancelAsync(notification.RequireTemplate().NotificationId, cancellationToken);
        }

        private static void RequireService(ILocalNotificationService service)
        {
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }
        }
    }
}
