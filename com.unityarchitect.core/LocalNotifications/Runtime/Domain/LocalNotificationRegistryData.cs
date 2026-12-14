using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.LocalNotifications
{
    [Serializable]
    internal sealed class LocalNotificationRegistryData
    {
        public List<LocalNotificationRegistryEntry> entries =
            new List<LocalNotificationRegistryEntry>();
    }
}
