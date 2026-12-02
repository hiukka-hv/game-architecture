using System;
using UnityEngine;
using UnityArchitect.Systems.LocalNotifications;

namespace UnityArchitect.Platforms.Unity.LocalNotifications
{
    [Serializable]
    public struct LocalNotificationReference
    {
        [SerializeField]
        private LocalNotificationTemplate template;

        public LocalNotificationTemplate Template => template;
        public bool IsAssigned => template != null;
        public string NotificationId =>
            template == null ? string.Empty : template.NotificationId;

        public LocalNotificationReference(LocalNotificationTemplate template)
        {
            this.template = template;
        }

        public LocalNotificationTemplate RequireTemplate()
        {
            if (template == null)
            {
                throw new InvalidOperationException("A Local Notification Template must be assigned.");
            }

            return template;
        }

        public override string ToString()
        {
            return NotificationId;
        }
    }
}
