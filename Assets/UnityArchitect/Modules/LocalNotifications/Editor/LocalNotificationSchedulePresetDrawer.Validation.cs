using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    public sealed partial class LocalNotificationSchedulePresetDrawer : PropertyDrawer
    {
        private static void DrawMessage(Rect rect, GUIContent message, MessageType type)
        {
            rect.height = EditorUiProperty.GetHelpBoxHeight(message, rect.width);
            EditorGUI.HelpBox(rect, message.text, type);
        }

        private static GUIContent GetValidationContent(
            ScheduleProperties properties,
            LocalNotificationSchedulePresetKind kind)
        {
            switch (kind)
            {
                case LocalNotificationSchedulePresetKind.Delay:
                {
                    int days = properties.DelayDays.intValue;
                    int hours = properties.DelayHours.intValue;
                    int minutes = properties.DelayMinutes.intValue;
                    if (days < 0 || hours < 0 || minutes < 0)
                    {
                        return NegativeDelayContent;
                    }
                    if (hours > LocalNotificationSchedulePreset.MaximumDelayHours)
                    {
                        return DelayHoursContent;
                    }
                    if (minutes > LocalNotificationSchedulePreset.MaximumMinute)
                    {
                        return DelayMinutesContent;
                    }
                    if (days == 0 && hours == 0 && minutes == 0)
                    {
                        return EmptyDelayContent;
                    }
                    if (days > TimeSpan.MaxValue.TotalDays - 1d)
                    {
                        return OversizedDelayContent;
                    }
                    return null;
                }

                case LocalNotificationSchedulePresetKind.Daily:
                    return IsTimeValid(properties.DailyHour.intValue, properties.DailyMinute.intValue)
                        ? null
                        : DailyTimeContent;

                case LocalNotificationSchedulePresetKind.Scheduled:
                {
                    int year = properties.ScheduledYear.intValue;
                    int month = properties.ScheduledMonth.intValue;
                    int day = properties.ScheduledDay.intValue;
                    if (year < LocalNotificationSchedulePreset.MinimumYear ||
                        year > LocalNotificationSchedulePreset.MaximumYear ||
                        month < LocalNotificationSchedulePreset.MinimumMonth ||
                        month > LocalNotificationSchedulePreset.MaximumMonth)
                    {
                        return ScheduledDateContent;
                    }
                    int maximumDay = DateTime.DaysInMonth(year, month);
                    if (day < LocalNotificationSchedulePreset.MinimumDay ||
                        day > maximumDay ||
                        !IsTimeValid(
                            properties.ScheduledHour.intValue,
                            properties.ScheduledMinute.intValue))
                    {
                        return ScheduledDateTimeContent;
                    }
                    return null;
                }

                case LocalNotificationSchedulePresetKind.Runtime:
                    return null;
                default:
                    return UnsupportedScheduleContent;
            }
        }

        private static bool IsTimeValid(int hour, int minute)
        {
            return hour >= LocalNotificationSchedulePreset.MinimumHour &&
                   hour <= LocalNotificationSchedulePreset.MaximumHour &&
                   minute >= LocalNotificationSchedulePreset.MinimumMinute &&
                   minute <= LocalNotificationSchedulePreset.MaximumMinute;
        }
    }
}
