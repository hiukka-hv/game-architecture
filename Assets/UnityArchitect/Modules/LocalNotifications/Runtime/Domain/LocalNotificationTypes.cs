namespace UnityArchitect.Systems.LocalNotifications
{
    public enum LocalNotificationServiceState
    {
        Uninitialized = 0,
        Initializing = 1,
        Ready = 2,
        Degraded = 3,
        Failed = 4,
        Disposed = 5
    }

    public enum LocalNotificationAuthorizationStatus
    {
        Unknown = 0,
        NotDetermined = 1,
        Requesting = 2,
        Granted = 3,
        Denied = 4,
        Blocked = 5,
        Unsupported = 6
    }

    public enum LocalNotificationScheduleKind
    {
        Delay = 0,
        DateTime = 1,
        DailyLocalTime = 2,
        Immediate = 3
    }

    public enum LocalNotificationOperationStatus
    {
        Succeeded = 0,
        Unsupported = 1,
        NotAuthorized = 2,
        NotFound = 3,
        Failed = 4
    }
}
