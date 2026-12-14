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
    internal sealed partial class UnityLocalNotificationProvider :
        ILocalNotificationProvider,
        IDisposable
    {
        private readonly object _sync = new object();
        private readonly LocalNotificationsConfig _config;
        private readonly IMainThreadDispatcher _dispatcher;

        private LocalNotificationAuthorizationStatus _authorization =
            LocalNotificationAuthorizationStatus.Unknown;
        private bool _initialized;
        private bool _lifecycleSubscribed;
        private volatile bool _disposed;
        private const int PollDelayMilliseconds = 16;
        private int _openedQueryActive;
#if UNITY_ANDROID && !UNITY_EDITOR
        private bool _hasAndroidIntentIdentity;
        private int _lastAndroidIntentIdentity;
#endif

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

        public UnityLocalNotificationProvider(LocalNotificationsConfig config, IMainThreadDispatcher dispatcher)
        {
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
        }

        public async Task InitializeAsync(CancellationToken cancellationToken)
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

            await _dispatcher.InvokeAsync(() => NotificationCenter.Initialize(CreateArguments()), cancellationToken)
                .ConfigureAwait(false);

            lock (_sync)
            {
                _initialized = true;
            }

            await RefreshAuthorizationAsync(cancellationToken)
                .ConfigureAwait(false);
            await QueryOpenedNotificationAsync(cancellationToken)
                .ConfigureAwait(false);
            await _dispatcher.InvokeAsync(SubscribeLifecycleOnMainThread, cancellationToken)
                .ConfigureAwait(false);
        }

        // Application events are static: without this, a provider from an
        // earlier scope (or Editor play session with domain reload off) keeps
        // receiving focus callbacks after its owner is gone.
        public void Dispose()
        {
            _disposed = true;
            if (_dispatcher.IsMainThread)
            {
                UnsubscribeLifecycleOnMainThread();
            }
            else
            {
                _dispatcher.TryPost(UnsubscribeLifecycleOnMainThread);
            }
        }

        private void EnsureInitialized()
        {
            lock (_sync)
            {
                if (!_initialized)
                {
                    throw new InvalidOperationException("Local notification provider is not initialized.");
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

        public UnityLocalNotificationProvider(LocalNotificationsConfig config, IMainThreadDispatcher dispatcher)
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

        public Task ScheduleAsync(LocalNotificationProviderRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw MissingPackage();
        }

        public Task CancelAsync(int nativeId, CancellationToken cancellationToken)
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
