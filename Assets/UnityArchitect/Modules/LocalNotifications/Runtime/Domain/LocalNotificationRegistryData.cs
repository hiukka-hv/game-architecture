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

    [Serializable]
    internal sealed class LocalNotificationRegistryEntry
    {
        public string id;
        public int nativeId;
        public bool repeats;

        public LocalNotificationRegistryEntry()
        {
        }

        public LocalNotificationRegistryEntry(
            string id,
            int nativeId,
            bool repeats)
        {
            this.id = id;
            this.nativeId = nativeId;
            this.repeats = repeats;
        }
    }
}
