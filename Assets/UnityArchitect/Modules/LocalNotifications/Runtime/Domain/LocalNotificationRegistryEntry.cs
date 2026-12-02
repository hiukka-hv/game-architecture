using System;

namespace UnityArchitect.Systems.LocalNotifications
{
    [Serializable]
    internal sealed class LocalNotificationRegistryEntry
    {
        public string id;
        public int nativeId;
        public bool repeats;
        public string group;

        public LocalNotificationRegistryEntry()
        {
        }

        public LocalNotificationRegistryEntry(string id, int nativeId, bool repeats, string group)
        {
            this.id = id;
            this.nativeId = nativeId;
            this.repeats = repeats;
            this.group = group;
        }
    }
}
