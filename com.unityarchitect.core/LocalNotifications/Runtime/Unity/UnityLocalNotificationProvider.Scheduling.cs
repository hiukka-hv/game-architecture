using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
#if UNITYARCHITECT_MOBILE_NOTIFICATIONS
using Unity.Notifications;
#endif
using UnityArchitect.Systems.LocalNotifications;
using UnityArchitect.Systems.Threading;
using static UnityArchitect.Core.Async.SafeEventInvoker;

#if UNITYARCHITECT_MOBILE_NOTIFICATIONS && UNITY_ANDROID
using Unity.Notifications.Android;
#elif UNITYARCHITECT_MOBILE_NOTIFICATIONS && UNITY_IOS
using Unity.Notifications.iOS;
#endif

namespace UnityArchitect.Platforms.Unity.LocalNotifications
{
#if UNITYARCHITECT_MOBILE_NOTIFICATIONS
    internal sealed partial class UnityLocalNotificationProvider
    {
        public async Task ScheduleAsync(LocalNotificationProviderRequest request, CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            EnsureInitialized();

            if (!IsSupported)
            {
                throw new PlatformNotSupportedException(
                    "Local notifications are only available on Android and iOS devices.");
            }

            int scheduledId = await _dispatcher.InvokeAsync(() => ScheduleOnMainThread(request), cancellationToken)
                .ConfigureAwait(false);

            if (scheduledId != request.NativeId)
            {
                throw new InvalidOperationException(
                    $"Notification provider returned native id {scheduledId} " +
                    $"instead of owned id {request.NativeId}.");
            }
        }

        public Task CancelAsync(int nativeId, CancellationToken cancellationToken)
        {
            if (nativeId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(nativeId));
            }

            EnsureInitialized();
            return _dispatcher.InvokeAsync(
                () =>
                {
                    NotificationCenter.CancelScheduledNotification(nativeId);
                    NotificationCenter.CancelDeliveredNotification(nativeId);
                },
                cancellationToken);
        }

        public Task ClearBadgeAsync(CancellationToken cancellationToken)
        {
            EnsureInitialized();
            return _dispatcher.InvokeAsync(NotificationCenter.ClearBadge, cancellationToken);
        }

        public Task OpenSettingsAsync(CancellationToken cancellationToken)
        {
            EnsureInitialized();
            return _dispatcher.InvokeAsync(
                () => NotificationCenter.OpenNotificationSettings(NotificationSettingsSection.Application),
                cancellationToken);
        }

        private int ScheduleOnMainThread(LocalNotificationProviderRequest request)
        {
            LocalNotificationRequest source = request.Notification;
            var notification = new Notification
            {
                Identifier = request.NativeId,
                Title = source.Title,
                Text = source.Body,
                Data = source.Payload,
                Badge = source.Badge,
                ShowInForeground = source.ShowInForeground,
                Group = string.IsNullOrEmpty(source.Group)
                    ? null
                    : source.Group
            };

            switch (source.Schedule.Kind)
            {
                case LocalNotificationScheduleKind.Immediate:
                case LocalNotificationScheduleKind.Delay:
                    return NotificationCenter.ScheduleNotification(
                        notification,
                        new NotificationIntervalSchedule(
                            source.Schedule.Delay));

                case LocalNotificationScheduleKind.DateTime:
                    return NotificationCenter.ScheduleNotification(
                        notification,
                        new NotificationDateTimeSchedule(
                            source.Schedule.FireTime.LocalDateTime));

                case LocalNotificationScheduleKind.DailyLocalTime:
                    var dailyTime = new DateTime(
                        2000,
                        1,
                        1,
                        source.Schedule.Hour,
                        source.Schedule.Minute,
                        0,
                        DateTimeKind.Local);
                    return NotificationCenter.ScheduleNotification(
                        notification,
                        new NotificationDateTimeSchedule(
                            dailyTime,
                            NotificationRepeatInterval.Daily));

                default:
                    throw new InvalidOperationException(
                        $"Unsupported notification schedule " +
                        $"'{source.Schedule.Kind}'.");
            }
        }

        private NotificationCenterArgs CreateArguments()
        {
            NotificationPresentation presentation = 0;

            if (_config.Alert)
            {
                presentation |= NotificationPresentation.Alert;
            }

            if (_config.Badge)
            {
                presentation |= NotificationPresentation.Badge;
            }

            if (_config.Sound)
            {
                presentation |= NotificationPresentation.Sound;
            }

            if (_config.Vibrate)
            {
                presentation |= NotificationPresentation.Vibrate;
            }

            NotificationCenterArgs arguments = NotificationCenterArgs.Default;
            arguments.PresentationOptions = presentation;
            arguments.AndroidChannelId = _config.AndroidChannelId;
            arguments.AndroidChannelName = _config.AndroidChannelName;
            arguments.AndroidChannelDescription =
                _config.AndroidChannelDescription;
            return arguments;
        }
    }
#endif
}
