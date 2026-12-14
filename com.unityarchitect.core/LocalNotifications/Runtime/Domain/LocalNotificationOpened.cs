
using System;

namespace UnityArchitect.Systems.LocalNotifications
{
    public sealed class LocalNotificationOpened
    {
        public string Id { get; }
        public string Payload { get; }
        public DateTimeOffset OpenedAtUtc { get; }

        public LocalNotificationOpened(string id, string payload, DateTimeOffset openedAtUtc)
        {
            Id = id ?? string.Empty;
            Payload = payload ?? string.Empty;
            OpenedAtUtc = openedAtUtc;
        }
    }
}
