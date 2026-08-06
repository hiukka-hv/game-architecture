using System;

namespace UnityArchitect.Systems.LocalNotifications
{
    public sealed class LocalNotificationOpened
    {
        public string Id { get; }
        public string Payload { get; }
        public DateTimeOffset OpenedAtUtc { get; }

        public LocalNotificationOpened(
            string id,
            string payload,
            DateTimeOffset openedAtUtc)
        {
            Id = id ?? string.Empty;
            Payload = payload ?? string.Empty;
            OpenedAtUtc = openedAtUtc;
        }
    }

    public sealed class LocalNotificationOperationResult
    {
        public LocalNotificationOperationStatus Status { get; }
        public string Id { get; }
        public string Error { get; }

        public bool Success =>
            Status == LocalNotificationOperationStatus.Succeeded;

        public LocalNotificationOperationResult(
            LocalNotificationOperationStatus status,
            string id = "",
            string error = "")
        {
            Status = status;
            Id = id ?? string.Empty;
            Error = error ?? string.Empty;
        }
    }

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
