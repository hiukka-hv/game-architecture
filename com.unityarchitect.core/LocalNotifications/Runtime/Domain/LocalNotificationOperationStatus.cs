

namespace UnityArchitect.Systems.LocalNotifications
{
    /// <summary>Outcome of a schedule or cancel operation.</summary>
    public enum LocalNotificationOperationStatus
    {
        /// <summary>The operation completed.</summary>
        Succeeded = 0,

        /// <summary>The platform or provider does not support the operation.</summary>
        Unsupported = 1,

        /// <summary>Notification permission has not been granted.</summary>
        NotAuthorized = 2,

        /// <summary>The target notification is not owned by this service.</summary>
        NotFound = 3,

        /// <summary>The provider reported a failure.</summary>
        Failed = 4
    }
}
