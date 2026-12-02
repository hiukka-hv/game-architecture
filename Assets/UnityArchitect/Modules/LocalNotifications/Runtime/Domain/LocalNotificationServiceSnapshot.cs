using System;

namespace UnityArchitect.Systems.LocalNotifications
{
    public sealed class LocalNotificationServiceSnapshot
    {
        public LocalNotificationServiceState State { get; }
        public bool IsSupported { get; }
        public LocalNotificationAuthorizationStatus Authorization { get; }
        public int OwnedNotificationCount { get; }
        public LocalNotificationOpened LastOpened { get; }
        public string LastError { get; }

        public LocalNotificationServiceSnapshot(
            LocalNotificationServiceState state,
            bool isSupported,
            LocalNotificationAuthorizationStatus authorization,
            int ownedNotificationCount,
            LocalNotificationOpened lastOpened = null,
            string lastError = "")
        {
            State = state;
            IsSupported = isSupported;
            Authorization = authorization;
            OwnedNotificationCount = Math.Max(0, ownedNotificationCount);
            LastOpened = lastOpened;
            LastError = lastError ?? string.Empty;
        }
    }
}
