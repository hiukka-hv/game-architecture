

namespace UnityArchitect.Systems.LocalNotifications
{
    /// <summary>Whether the user allows the app to show notifications.</summary>
    public enum LocalNotificationAuthorizationStatus
    {
        /// <summary>The status has not been read yet.</summary>
        Unknown = 0,

        /// <summary>The user has not been asked yet.</summary>
        NotDetermined = 1,

        /// <summary>The permission prompt is showing.</summary>
        Requesting = 2,

        /// <summary>Notifications are allowed.</summary>
        Granted = 3,

        /// <summary>The user declined; the prompt can still be shown again.</summary>
        Denied = 4,

        /// <summary>The user declined permanently; only system settings can re-enable notifications.</summary>
        Blocked = 5,

        /// <summary>The platform does not support local notifications.</summary>
        Unsupported = 6
    }
}
