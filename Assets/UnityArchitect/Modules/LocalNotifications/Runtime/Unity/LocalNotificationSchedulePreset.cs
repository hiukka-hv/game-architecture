using System;
using UnityEngine;
using UnityArchitect.Systems.LocalNotifications;

namespace UnityArchitect.Platforms.Unity.LocalNotifications
{
    public enum LocalNotificationSchedulePresetKind
    {
        Runtime,
        Delay,
        Daily,
        Scheduled
    }

    [Serializable]
    public sealed class LocalNotificationSchedulePreset
    {
        public const int MinimumDelayDays = 0;
        public const int MinimumDelayHours = 0;
        public const int MaximumDelayHours = 23;
        public const int MinimumMinute = 0;
        public const int MaximumMinute = 59;
        public const int MinimumHour = 0;
        public const int MaximumHour = 23;
        public const int MinimumYear = 1;
        public const int MaximumYear = 9999;
        public const int MinimumMonth = 1;
        public const int MaximumMonth = 12;
        public const int MinimumDay = 1;
        public const int MaximumDay = 31;

        [SerializeField] private LocalNotificationSchedulePresetKind kind = LocalNotificationSchedulePresetKind.Runtime;
        [SerializeField] private int delayDays;
        [SerializeField] private int delayHours = 1;
        [SerializeField] private int delayMinutes;
        [SerializeField] private int dailyHour = 9;
        [SerializeField] private int dailyMinute;
        [SerializeField] private int scheduledYear;
        [SerializeField] private int scheduledMonth;
        [SerializeField] private int scheduledDay;
        [SerializeField] private int scheduledHour = 9;
        [SerializeField] private int scheduledMinute;

        public LocalNotificationSchedulePresetKind Kind => kind;
        public int DelayDays => delayDays;
        public int DelayHours => delayHours;
        public int DelayMinutes => delayMinutes;
        public int DailyHour => dailyHour;
        public int DailyMinute => dailyMinute;
        public int ScheduledYear => scheduledYear;
        public int ScheduledMonth => scheduledMonth;
        public int ScheduledDay => scheduledDay;
        public int ScheduledHour => scheduledHour;
        public int ScheduledMinute => scheduledMinute;
        public bool HasDefaultSchedule => kind != LocalNotificationSchedulePresetKind.Runtime;

        public LocalNotificationSchedulePreset()
        {
            DateTime tomorrow = DateTime.Today.AddDays(1);
            scheduledYear = tomorrow.Year;
            scheduledMonth = tomorrow.Month;
            scheduledDay = tomorrow.Day;
        }

        public LocalNotificationSchedule CreateSchedule()
        {
            switch (kind)
            {
                case LocalNotificationSchedulePresetKind.Delay:
                    return LocalNotificationSchedule.After(BuildDelay());
                case LocalNotificationSchedulePresetKind.Daily:
                    return LocalNotificationSchedule.Daily(dailyHour, dailyMinute);
                case LocalNotificationSchedulePresetKind.Scheduled:
                    return LocalNotificationSchedule.At(BuildScheduledTime());
                case LocalNotificationSchedulePresetKind.Runtime:
                    throw new InvalidOperationException(
                        "This notification uses a Runtime schedule. Supply a " +
                        "LocalNotificationSchedule when scheduling it.");
                default:
                    throw new InvalidOperationException(
                        $"Unsupported notification schedule preset '{kind}'.");
            }
        }

        public void Validate()
        {
            if (kind != LocalNotificationSchedulePresetKind.Runtime)
            {
                CreateSchedule();
            }
        }

        public string GetSummary()
        {
            switch (kind)
            {
                case LocalNotificationSchedulePresetKind.Delay:
                    TimeSpan delay = BuildDelay();
                    if (delay.Days > 0)
                    {
                        return $"After {delay.Days}d {delay.Hours}h {delay.Minutes}m";
                    }

                    return delay.Hours > 0
                        ? $"After {delay.Hours}h {delay.Minutes}m"
                        : $"After {delay.Minutes}m";
                case LocalNotificationSchedulePresetKind.Daily:
                    return $"Daily {dailyHour:00}:{dailyMinute:00}";
                case LocalNotificationSchedulePresetKind.Scheduled:
                    return BuildScheduledTime().ToString("yyyy-MM-dd HH:mm");
                default:
                    return "Runtime";
            }
        }

        private TimeSpan BuildDelay()
        {
            if (delayDays < 0 || delayHours < 0 || delayMinutes < 0)
            {
                throw new InvalidOperationException(
                    "Notification delay values cannot be negative.");
            }

            if (delayHours > MaximumDelayHours)
            {
                throw new InvalidOperationException(
                    $"Notification delay hours cannot exceed " +
                    $"{MaximumDelayHours}.");
            }

            if (delayMinutes > MaximumMinute)
            {
                throw new InvalidOperationException(
                    $"Notification delay minutes cannot exceed " +
                    $"{MaximumMinute}.");
            }

            TimeSpan delay;
            try
            {
                delay = TimeSpan.FromDays(delayDays) +
                        TimeSpan.FromHours(delayHours) +
                        TimeSpan.FromMinutes(delayMinutes);
            }
            catch (OverflowException exception)
            {
                throw new InvalidOperationException(
                    "Notification delay is too large.", exception);
            }

            if (delay < TimeSpan.FromSeconds(1))
            {
                throw new InvalidOperationException(
                    "Notification delay must be at least one minute.");
            }

            return delay;
        }

        private DateTimeOffset BuildScheduledTime()
        {
            try
            {
                return new DateTimeOffset(new DateTime(
                    scheduledYear,
                    scheduledMonth,
                    scheduledDay,
                    scheduledHour,
                    scheduledMinute,
                    0,
                    DateTimeKind.Local));
            }
            catch (ArgumentOutOfRangeException exception)
            {
                throw new InvalidOperationException(
                    "Scheduled notification date or time is invalid.", exception);
            }
        }
    }
}
