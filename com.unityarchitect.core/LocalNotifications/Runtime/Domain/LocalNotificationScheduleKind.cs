

namespace UnityArchitect.Systems.LocalNotifications
{
    /// <summary>How a notification's fire time is expressed.</summary>
    public enum LocalNotificationScheduleKind
    {
        /// <summary>After a delay from now.</summary>
        Delay = 0,

        /// <summary>At an absolute date and time.</summary>
        DateTime = 1,

        /// <summary>Every day at a local hour and minute.</summary>
        DailyLocalTime = 2,

        /// <summary>As soon as possible, using the minimum platform-safe delay.</summary>
        Immediate = 3
    }
}
