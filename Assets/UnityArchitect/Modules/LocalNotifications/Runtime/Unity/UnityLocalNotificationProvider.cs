using System;
using System.Threading;
using System.Threading.Tasks;
#if UNITYARCHITECT_MOBILE_NOTIFICATIONS
using Unity.Notifications;
#endif
using UnityArchitect.Systems.LocalNotifications;
using UnityArchitect.Systems.Threading;

#if UNITYARCHITECT_MOBILE_NOTIFICATIONS && UNITY_ANDROID
using Unity.Notifications.Android;
#elif UNITYARCHITECT_MOBILE_NOTIFICATIONS && UNITY_IOS
using Unity.Notifications.iOS;
#endif

namespace UnityArchitect.Platforms.Unity.LocalNotifications
{
#if UNITYARCHITECT_MOBILE_NOTIFICATIONS
    internal sealed class UnityLocalNotificationProvider :
        ILocalNotificationProvider
    {
        private readonly object _sync = new object();
        private readonly LocalNotificationsConfig _config;
        private readonly IMainThreadDispatcher _dispatcher;

        private LocalNotificationAuthorizationStatus _authorization =
            LocalNotificationAuthorizationStatus.Unknown;
        private bool _initialized;

        public event Action<LocalNotificationProviderOpened> Opened;

        public bool IsSupported
        {
            get
            {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        public LocalNotificationAuthorizationStatus Authorization
        {
            get
            {
                lock (_sync)
                {
                    return _authorization;
                }
            }
        }

        public UnityLocalNotificationProvider(
            LocalNotificationsConfig config,
            IMainThreadDispatcher dispatcher)
        {
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
        }

        public async Task InitializeAsync(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            lock (_sync)
            {
                if (_initialized)
                {
                    return;
                }
            }

            _config.Validate();

            if (!IsSupported)
            {
                lock (_sync)
                {
                    _authorization =
                        LocalNotificationAuthorizationStatus.Unsupported;
                    _initialized = true;
                }

                return;
            }

            await _dispatcher.InvokeAsync(
                    () => NotificationCenter.Initialize(CreateArguments()),
                    cancellationToken)
                .ConfigureAwait(false);

            lock (_sync)
            {
                _initialized = true;
            }

            await RefreshAuthorizationAsync(cancellationToken)
                .ConfigureAwait(false);
            await QueryOpenedNotificationAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task<LocalNotificationAuthorizationStatus>
            RefreshAuthorizationAsync(CancellationToken cancellationToken)
        {
            EnsureInitialized();

            if (!IsSupported)
            {
                return SetAuthorization(
                    LocalNotificationAuthorizationStatus.Unsupported);
            }

            LocalNotificationAuthorizationStatus status =
                await _dispatcher.InvokeAsync(
                        ReadAuthorizationOnMainThread,
                        cancellationToken)
                    .ConfigureAwait(false);
            return SetAuthorization(status);
        }

        public async Task<LocalNotificationAuthorizationStatus>
            RequestAuthorizationAsync(CancellationToken cancellationToken)
        {
            EnsureInitialized();

            if (!IsSupported)
            {
                return SetAuthorization(
                    LocalNotificationAuthorizationStatus.Unsupported);
            }

            SetAuthorization(
                LocalNotificationAuthorizationStatus.Requesting);

            NotificationsPermissionRequest request = null;
            await _dispatcher.InvokeAsync(
                    () => request = NotificationCenter.RequestPermission(),
                    cancellationToken)
                .ConfigureAwait(false);

            while (true)
            {
                NotificationsPermissionStatus status =
                    await _dispatcher.InvokeAsync(
                            () => request.Status,
                            cancellationToken)
                        .ConfigureAwait(false);

                if (status !=
                    NotificationsPermissionStatus.RequestPending)
                {
                    break;
                }

                await Task.Delay(16, cancellationToken)
                    .ConfigureAwait(false);
            }

            return await RefreshAuthorizationAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task ScheduleAsync(
            LocalNotificationProviderRequest request,
            CancellationToken cancellationToken)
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

            int scheduledId = await _dispatcher.InvokeAsync(
                    () => ScheduleOnMainThread(request),
                    cancellationToken)
                .ConfigureAwait(false);

            if (scheduledId != request.NativeId)
            {
                throw new InvalidOperationException(
                    $"Notification provider returned native id {scheduledId} " +
                    $"instead of owned id {request.NativeId}.");
            }
        }

        public Task CancelAsync(
            int nativeId,
            CancellationToken cancellationToken)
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
            return _dispatcher.InvokeAsync(
                NotificationCenter.ClearBadge,
                cancellationToken);
        }

        public Task OpenSettingsAsync(CancellationToken cancellationToken)
        {
            EnsureInitialized();
            return _dispatcher.InvokeAsync(
                () => NotificationCenter.OpenNotificationSettings(
                    NotificationSettingsSection.Application),
                cancellationToken);
        }

        private int ScheduleOnMainThread(
            LocalNotificationProviderRequest request)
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

        private async Task QueryOpenedNotificationAsync(
            CancellationToken cancellationToken)
        {
            QueryLastRespondedNotificationOp operation =
                await _dispatcher.InvokeAsync(
                        NotificationCenter.QueryLastRespondedNotification,
                        cancellationToken)
                    .ConfigureAwait(false);

            while (true)
            {
                QueryLastRespondedNotificationState state =
                    await _dispatcher.InvokeAsync(
                            () => operation.State,
                            cancellationToken)
                        .ConfigureAwait(false);

                if (state ==
                    QueryLastRespondedNotificationState.Pending)
                {
                    await Task.Delay(16, cancellationToken)
                        .ConfigureAwait(false);
                    continue;
                }

                if (state ==
                    QueryLastRespondedNotificationState.HaveRespondedNotification)
                {
                    LocalNotificationProviderOpened opened =
                        await _dispatcher.InvokeAsync(
                                () =>
                                {
                                    Notification notification =
                                        operation.Notification;
                                    return notification.Identifier.HasValue
                                        ? new LocalNotificationProviderOpened(
                                            notification.Identifier.Value,
                                            notification.Data)
                                        : null;
                                },
                                cancellationToken)
                            .ConfigureAwait(false);
                    InvokeOpenedSafely(opened);
                }

                return;
            }
        }

        private LocalNotificationAuthorizationStatus SetAuthorization(
            LocalNotificationAuthorizationStatus status)
        {
            lock (_sync)
            {
                _authorization = status;
                return _authorization;
            }
        }

        private void EnsureInitialized()
        {
            lock (_sync)
            {
                if (!_initialized)
                {
                    throw new InvalidOperationException(
                        "Local notification provider is not initialized.");
                }
            }
        }

        private void InvokeOpenedSafely(
            LocalNotificationProviderOpened opened)
        {
            if (opened == null || Opened == null)
            {
                return;
            }

            Delegate[] invocationList = Opened.GetInvocationList();

            for (int index = 0; index < invocationList.Length; index++)
            {
                try
                {
                    ((Action<LocalNotificationProviderOpened>)
                        invocationList[index]).Invoke(opened);
                }
                catch
                {
                    // Observers must not interrupt provider initialization.
                }
            }
        }
    }
#else
    internal sealed class UnityLocalNotificationProvider :
        ILocalNotificationProvider
    {
        private LocalNotificationAuthorizationStatus _authorization =
            LocalNotificationAuthorizationStatus.Unknown;

        public event Action<LocalNotificationProviderOpened> Opened
        {
            add { }
            remove { }
        }

        public bool IsSupported => false;

        public LocalNotificationAuthorizationStatus Authorization =>
            _authorization;

        public UnityLocalNotificationProvider(
            LocalNotificationsConfig config,
            IMainThreadDispatcher dispatcher)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (dispatcher == null)
            {
                throw new ArgumentNullException(nameof(dispatcher));
            }
        }

        public Task InitializeAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _authorization =
                LocalNotificationAuthorizationStatus.Unsupported;
            return Task.CompletedTask;
        }

        public Task<LocalNotificationAuthorizationStatus>
            RefreshAuthorizationAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _authorization =
                LocalNotificationAuthorizationStatus.Unsupported;
            return Task.FromResult(_authorization);
        }

        public Task<LocalNotificationAuthorizationStatus>
            RequestAuthorizationAsync(CancellationToken cancellationToken)
        {
            return RefreshAuthorizationAsync(cancellationToken);
        }

        public Task ScheduleAsync(
            LocalNotificationProviderRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw MissingPackage();
        }

        public Task CancelAsync(
            int nativeId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw MissingPackage();
        }

        public Task ClearBadgeAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw MissingPackage();
        }

        public Task OpenSettingsAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw MissingPackage();
        }

        private static PlatformNotSupportedException MissingPackage()
        {
            return new PlatformNotSupportedException(
                "Install com.unity.mobile.notifications 2.4 or newer to " +
                "enable the Unity local notification provider.");
        }
    }
#endif
}
