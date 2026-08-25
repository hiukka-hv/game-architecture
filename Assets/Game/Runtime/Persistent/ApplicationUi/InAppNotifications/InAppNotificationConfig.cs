using System;
using UnityEngine;

namespace Game.Persistent.ApplicationUi.InAppNotifications
{
    [CreateAssetMenu(
        fileName = "InAppNotificationConfig",
        menuName = "Unity Architect/Application UI/In-App Notification Config")]
    public sealed class InAppNotificationConfig : ScriptableObject
    {
        [Min(0.1f)]
        [SerializeField]
        private float toastDurationSeconds = 3f;

        [Min(0)]
        [SerializeField]
        private int maximumQueuedToasts = 4;

        public float ToastDurationSeconds => toastDurationSeconds;
        public int MaximumQueuedToasts => maximumQueuedToasts;

        public void Validate()
        {
            if (float.IsNaN(toastDurationSeconds) ||
                float.IsInfinity(toastDurationSeconds) ||
                toastDurationSeconds <= 0f)
            {
                throw new InvalidOperationException(
                    "Toast duration must be finite and greater than zero.");
            }

            if (maximumQueuedToasts < 0)
            {
                throw new InvalidOperationException(
                    "Maximum queued toasts cannot be negative.");
            }
        }
    }
}
