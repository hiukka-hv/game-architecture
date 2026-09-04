using System;

namespace UnityArchitect.Systems.LocalNotifications
{
    public readonly struct LocalNotificationSchedule
    {
        public LocalNotificationScheduleKind Kind { get; }
        public TimeSpan Delay { get; }
        public DateTimeOffset FireTime { get; }
        public int Hour { get; }
        public int Minute { get; }

        private LocalNotificationSchedule(
            LocalNotificationScheduleKind kind,
            TimeSpan delay,
            DateTimeOffset fireTime,
            int hour,
            int minute)
        {
            Kind = kind;
            Delay = delay;
            FireTime = fireTime;
            Hour = hour;
            Minute = minute;
        }

        public static LocalNotificationSchedule Immediate()
        {
            return new LocalNotificationSchedule(
                LocalNotificationScheduleKind.Immediate,
                TimeSpan.FromSeconds(1),
                default,
                0,
                0);
        }

        public static LocalNotificationSchedule After(TimeSpan delay)
        {
            if (delay < TimeSpan.FromSeconds(1))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(delay),
                    "Notification delay must be at least one second.");
            }

            return new LocalNotificationSchedule(
                LocalNotificationScheduleKind.Delay,
                delay,
                default,
                0,
                0);
        }

        public static LocalNotificationSchedule At(DateTimeOffset fireTime)
        {
            if (fireTime <= DateTimeOffset.UtcNow)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(fireTime),
                    "Notification fire time must be in the future.");
            }

            return new LocalNotificationSchedule(
                LocalNotificationScheduleKind.DateTime,
                default,
                fireTime,
                0,
                0);
        }

        public static LocalNotificationSchedule Daily(
            int hour,
            int minute)
        {
            if (hour < 0 || hour > 23)
            {
                throw new ArgumentOutOfRangeException(nameof(hour));
            }

            if (minute < 0 || minute > 59)
            {
                throw new ArgumentOutOfRangeException(nameof(minute));
            }

            return new LocalNotificationSchedule(
                LocalNotificationScheduleKind.DailyLocalTime,
                default,
                default,
                hour,
                minute);
        }

        internal void ValidateForScheduling()
        {
            switch (Kind)
            {
                case LocalNotificationScheduleKind.Immediate:
                    if (Delay != TimeSpan.FromSeconds(1))
                    {
                        throw new InvalidOperationException(
                            "An immediate notification must use the " +
                            "platform-safe one-second interval.");
                    }

                    break;

                case LocalNotificationScheduleKind.Delay:
                    if (Delay < TimeSpan.FromSeconds(1))
                    {
                        throw new InvalidOperationException(
                            "Notification delay must be at least one second.");
                    }

                    break;

                case LocalNotificationScheduleKind.DateTime:
                    if (FireTime <= DateTimeOffset.UtcNow)
                    {
                        throw new InvalidOperationException(
                            "Notification fire time has already passed.");
                    }

                    break;

                case LocalNotificationScheduleKind.DailyLocalTime:
                    if (Hour < 0 || Hour > 23 || Minute < 0 || Minute > 59)
                    {
                        throw new InvalidOperationException(
                            "Daily notification time is invalid.");
                    }

                    break;

                default:
                    throw new InvalidOperationException(
                        $"Unsupported notification schedule '{Kind}'.");
            }
        }
    }
}
