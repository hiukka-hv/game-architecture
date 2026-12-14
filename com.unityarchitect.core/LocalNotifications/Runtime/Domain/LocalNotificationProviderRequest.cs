using System;

namespace UnityArchitect.Systems.LocalNotifications
{
    public sealed class LocalNotificationProviderRequest
    {
        public int NativeId { get; }
        public LocalNotificationRequest Notification { get; }

        public LocalNotificationProviderRequest(int nativeId, LocalNotificationRequest notification)
        {
            if (nativeId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(nativeId));
            }

            NativeId = nativeId;
            Notification = notification
                ?? throw new ArgumentNullException(nameof(notification));
        }
    }
}
