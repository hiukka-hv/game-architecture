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
        public async Task<LocalNotificationAuthorizationStatus>
            RefreshAuthorizationAsync(CancellationToken cancellationToken)
        {
            EnsureInitialized();

            if (!IsSupported)
            {
                return SetAuthorization(LocalNotificationAuthorizationStatus.Unsupported);
            }

            LocalNotificationAuthorizationStatus status =
                await _dispatcher.InvokeAsync(ReadAuthorizationOnMainThread, cancellationToken)
                    .ConfigureAwait(false);
            return SetAuthorization(status);
        }

        public async Task<LocalNotificationAuthorizationStatus>
            RequestAuthorizationAsync(CancellationToken cancellationToken)
        {
            EnsureInitialized();

            if (!IsSupported)
            {
                return SetAuthorization(LocalNotificationAuthorizationStatus.Unsupported);
            }

            SetAuthorization(LocalNotificationAuthorizationStatus.Requesting);

            NotificationsPermissionRequest request = null;
            await _dispatcher.InvokeAsync(() => request = NotificationCenter.RequestPermission(), cancellationToken)
                .ConfigureAwait(false);

            while (true)
            {
                NotificationsPermissionStatus status =
                    await _dispatcher.InvokeAsync(() => request.Status, cancellationToken)
                        .ConfigureAwait(false);

                if (status !=
                    NotificationsPermissionStatus.RequestPending)
                {
                    break;
                }

                await Task.Delay(PollDelayMilliseconds, cancellationToken)
                    .ConfigureAwait(false);
            }

            return await RefreshAuthorizationAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        private LocalNotificationAuthorizationStatus
            ReadAuthorizationOnMainThread()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            switch (AndroidNotificationCenter.UserPermissionToPost)
            {
                case PermissionStatus.NotRequested:
                    return LocalNotificationAuthorizationStatus.NotDetermined;
                case PermissionStatus.Allowed:
                    return LocalNotificationAuthorizationStatus.Granted;
                case PermissionStatus.RequestPending:
                    return LocalNotificationAuthorizationStatus.Requesting;
                case PermissionStatus.NotificationsBlockedForApp:
                case PermissionStatus.DeniedDontAskAgain:
                    return LocalNotificationAuthorizationStatus.Blocked;
                case PermissionStatus.Denied:
                    return LocalNotificationAuthorizationStatus.Denied;
                default:
                    return LocalNotificationAuthorizationStatus.Unknown;
            }
#elif UNITY_IOS && !UNITY_EDITOR
            switch (iOSNotificationCenter
                    .GetNotificationSettings()
                    .AuthorizationStatus)
            {
                case AuthorizationStatus.NotDetermined:
                    return LocalNotificationAuthorizationStatus.NotDetermined;
                case AuthorizationStatus.Authorized:
                case AuthorizationStatus.Provisional:
                case AuthorizationStatus.Ephemeral:
                    return LocalNotificationAuthorizationStatus.Granted;
                case AuthorizationStatus.Denied:
                    return LocalNotificationAuthorizationStatus.Denied;
                default:
                    return LocalNotificationAuthorizationStatus.Unknown;
            }
#else
            return LocalNotificationAuthorizationStatus.Unsupported;
#endif
        }

        private LocalNotificationAuthorizationStatus SetAuthorization(LocalNotificationAuthorizationStatus status)
        {
            lock (_sync)
            {
                _authorization = status;
                return _authorization;
            }
        }
    }
#endif
}
