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
        private async Task QueryOpenedNotificationAsync(CancellationToken cancellationToken)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            bool shouldQuery = await _dispatcher.InvokeAsync(ShouldQueryAndroidIntentOnMainThread, cancellationToken)
                .ConfigureAwait(false);

            if (!shouldQuery)
            {
                return;
            }
#endif

            QueryLastRespondedNotificationOp operation =
                await _dispatcher.InvokeAsync(NotificationCenter.QueryLastRespondedNotification, cancellationToken)
                    .ConfigureAwait(false);

            while (true)
            {
                QueryLastRespondedNotificationState state =
                    await _dispatcher.InvokeAsync(() => operation.State, cancellationToken)
                        .ConfigureAwait(false);

                if (state ==
                    QueryLastRespondedNotificationState.Pending)
                {
                    await Task.Delay(PollDelayMilliseconds, cancellationToken)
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
                    if (opened != null && !_disposed)
                    {
                        InvokeSafely(Opened, opened);
                    }
                }

                return;
            }
        }

        private void SubscribeLifecycleOnMainThread()
        {
            if (_lifecycleSubscribed || _disposed)
            {
                return;
            }

            Application.focusChanged += HandleApplicationFocusChanged;
            Application.quitting += HandleApplicationQuitting;
            _lifecycleSubscribed = true;
        }

        private void HandleApplicationFocusChanged(bool hasFocus)
        {
            if (hasFocus)
            {
                _ = ObserveOpenedQueryAsync();
            }
        }

        private void HandleApplicationQuitting()
        {
            UnsubscribeLifecycleOnMainThread();
        }

        private void UnsubscribeLifecycleOnMainThread()
        {
            if (!_lifecycleSubscribed)
            {
                return;
            }

            Application.focusChanged -= HandleApplicationFocusChanged;
            Application.quitting -= HandleApplicationQuitting;
            _lifecycleSubscribed = false;
        }

        private async Task ObserveOpenedQueryAsync()
        {
            if (Interlocked.CompareExchange(ref _openedQueryActive, 1, 0) != 0)
            {
                return;
            }

            try
            {
                await QueryOpenedNotificationAsync(CancellationToken.None)
                    .ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                Volatile.Write(ref _openedQueryActive, 0);
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private bool ShouldQueryAndroidIntentOnMainThread()
        {
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity =
                   unityPlayer.GetStatic<AndroidJavaObject>(
                       "currentActivity"))
            using (AndroidJavaObject intent =
                   activity?.Call<AndroidJavaObject>("getIntent"))
            {
                if (intent == null)
                {
                    return false;
                }

                int identity = intent.Call<int>("hashCode");

                if (_hasAndroidIntentIdentity &&
                    identity == _lastAndroidIntentIdentity)
                {
                    return false;
                }

                _hasAndroidIntentIdentity = true;
                _lastAndroidIntentIdentity = identity;
                return true;
            }
        }
#endif
    }
#endif
}
