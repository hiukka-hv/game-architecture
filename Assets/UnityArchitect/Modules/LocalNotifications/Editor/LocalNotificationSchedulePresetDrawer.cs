using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    [CustomPropertyDrawer(typeof(LocalNotificationSchedulePreset))]
    public sealed partial class LocalNotificationSchedulePresetDrawer : PropertyDrawer
    {
        private static readonly GUIContent SchemaErrorContent = new GUIContent(
            "LocalNotificationSchedulePreset schema is incomplete.");
        private static readonly GUIContent MixedScheduleContent = new GUIContent(
            "Multiple schedule presets are selected.");
        private static readonly GUIContent RuntimeScheduleContent = new GUIContent(
            "Game code supplies the schedule for each occurrence.");
        private static readonly GUIContent NegativeDelayContent = new GUIContent("Delay values cannot be negative.");
        private static readonly GUIContent DelayHoursContent = new GUIContent("Delay hours cannot exceed 23.");
        private static readonly GUIContent DelayMinutesContent = new GUIContent("Delay minutes cannot exceed 59.");
        private static readonly GUIContent EmptyDelayContent = new GUIContent("Delay must be at least one minute.");
        private static readonly GUIContent OversizedDelayContent = new GUIContent("Delay is too large.");
        private static readonly GUIContent DailyTimeContent = new GUIContent("Daily local time is invalid.");
        private static readonly GUIContent ScheduledDateContent = new GUIContent("Scheduled local date is invalid.");
        private static readonly GUIContent ScheduledDateTimeContent =
            new GUIContent("Scheduled local date or time is invalid.");
        private static readonly GUIContent UnsupportedScheduleContent =
            new GUIContent("Unsupported notification schedule preset.");
        private static readonly GUIContent DelayDaysLabel =
            new GUIContent("Delay Days");
        private static readonly GUIContent DelayHoursLabel =
            new GUIContent("Delay Hours");
        private static readonly GUIContent DelayMinutesLabel =
            new GUIContent("Delay Minutes");
        private static readonly GUIContent LocalTimeHourLabel =
            new GUIContent("Local Time Hour");
        private static readonly GUIContent LocalTimeMinuteLabel =
            new GUIContent("Local Time Minute");
        private static readonly GUIContent LocalDateYearLabel =
            new GUIContent("Local Date Year");
        private static readonly GUIContent LocalDateMonthLabel =
            new GUIContent("Local Date Month");
        private static readonly GUIContent LocalDateDayLabel =
            new GUIContent("Local Date Day");

        private readonly struct ScheduleProperties
        {
            public ScheduleProperties(SerializedProperty property)
            {
                Kind = property?.FindPropertyRelative("kind");
                DelayDays = property?.FindPropertyRelative("delayDays");
                DelayHours = property?.FindPropertyRelative("delayHours");
                DelayMinutes = property?.FindPropertyRelative("delayMinutes");
                DailyHour = property?.FindPropertyRelative("dailyHour");
                DailyMinute = property?.FindPropertyRelative("dailyMinute");
                ScheduledYear = property?.FindPropertyRelative("scheduledYear");
                ScheduledMonth = property?.FindPropertyRelative("scheduledMonth");
                ScheduledDay = property?.FindPropertyRelative("scheduledDay");
                ScheduledHour = property?.FindPropertyRelative("scheduledHour");
                ScheduledMinute = property?.FindPropertyRelative("scheduledMinute");
            }

            public SerializedProperty Kind { get; }
            public SerializedProperty DelayDays { get; }
            public SerializedProperty DelayHours { get; }
            public SerializedProperty DelayMinutes { get; }
            public SerializedProperty DailyHour { get; }
            public SerializedProperty DailyMinute { get; }
            public SerializedProperty ScheduledYear { get; }
            public SerializedProperty ScheduledMonth { get; }
            public SerializedProperty ScheduledDay { get; }
            public SerializedProperty ScheduledHour { get; }
            public SerializedProperty ScheduledMinute { get; }

            public bool IsComplete =>
                Kind != null && DelayDays != null && DelayHours != null &&
                DelayMinutes != null && DailyHour != null && DailyMinute != null &&
                ScheduledYear != null && ScheduledMonth != null &&
                ScheduledDay != null && ScheduledHour != null &&
                ScheduledMinute != null;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            using (var contentScope =
                   new EditorUiProperty.ContentScope(position))
            using (EditorUiProperty.AuthoringBusyScope())
            {
            Rect contentPosition = contentScope.Position;
            ScheduleProperties properties = new ScheduleProperties(property);
            float line = EditorGUIUtility.singleLineHeight;
            float spacing = EditorGUIUtility.standardVerticalSpacing;

            if (!properties.IsComplete)
            {
                EditorGUI.HelpBox(contentPosition, SchemaErrorContent.text, MessageType.Error);
                EditorGUI.EndProperty();
                return;
            }

            Rect row = new Rect(contentPosition.x, contentPosition.y, contentPosition.width, line);
            bool previousMixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = properties.Kind.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            LocalNotificationSchedulePresetKind selectedKind =
                (LocalNotificationSchedulePresetKind)EditorGUI.EnumPopup(
                    row,
                    label,
                    (LocalNotificationSchedulePresetKind)
                    properties.Kind.enumValueIndex);
            if (EditorGUI.EndChangeCheck())
            {
                properties.Kind.enumValueIndex = (int)selectedKind;
            }
            EditorGUI.showMixedValue = previousMixed;
            row.y += line + spacing;

            if (properties.Kind.hasMultipleDifferentValues)
            {
                DrawMessage(row, MixedScheduleContent, MessageType.Info);
                EditorGUI.EndProperty();
                return;
            }

            switch (selectedKind)
            {
                case LocalNotificationSchedulePresetKind.Delay:
                    DrawValueGroup(
                        row,
                        contentPosition.width,
                        "Delay",
                        "Days",
                        properties.DelayDays,
                        LocalNotificationSchedulePreset.MinimumDelayDays,
                        int.MaxValue,
                        true,
                        "Hours",
                        properties.DelayHours,
                        LocalNotificationSchedulePreset.MinimumDelayHours,
                        LocalNotificationSchedulePreset.MaximumDelayHours,
                        true,
                        "Minutes",
                        properties.DelayMinutes,
                        LocalNotificationSchedulePreset.MinimumMinute,
                        LocalNotificationSchedulePreset.MaximumMinute,
                        true);
                    break;

                case LocalNotificationSchedulePresetKind.Daily:
                    DrawValueGroup(
                        row,
                        contentPosition.width,
                        "Local Time",
                        "Hour",
                        properties.DailyHour,
                        LocalNotificationSchedulePreset.MinimumHour,
                        LocalNotificationSchedulePreset.MaximumHour,
                        false,
                        "Minute",
                        properties.DailyMinute,
                        LocalNotificationSchedulePreset.MinimumMinute,
                        LocalNotificationSchedulePreset.MaximumMinute,
                        false);
                    break;

                case LocalNotificationSchedulePresetKind.Scheduled:
                    DrawValueGroup(
                        row,
                        contentPosition.width,
                        "Local Date",
                        "Year",
                        properties.ScheduledYear,
                        LocalNotificationSchedulePreset.MinimumYear,
                        LocalNotificationSchedulePreset.MaximumYear,
                        false,
                        "Month",
                        properties.ScheduledMonth,
                        LocalNotificationSchedulePreset.MinimumMonth,
                        LocalNotificationSchedulePreset.MaximumMonth,
                        false,
                        "Day",
                        properties.ScheduledDay,
                        LocalNotificationSchedulePreset.MinimumDay,
                        LocalNotificationSchedulePreset.MaximumDay,
                        false);
                    row.y += GetValueGroupHeight(
                        contentPosition.width,
                        3) + spacing;
                    DrawValueGroup(
                        row,
                        contentPosition.width,
                        "Local Time",
                        "Hour",
                        properties.ScheduledHour,
                        LocalNotificationSchedulePreset.MinimumHour,
                        LocalNotificationSchedulePreset.MaximumHour,
                        false,
                        "Minute",
                        properties.ScheduledMinute,
                        LocalNotificationSchedulePreset.MinimumMinute,
                        LocalNotificationSchedulePreset.MaximumMinute,
                        false);
                    break;
            }

            GUIContent message = GetValidationContent(properties, selectedKind);
            if (selectedKind == LocalNotificationSchedulePresetKind.Runtime)
            {
                message = RuntimeScheduleContent;
            }

            if (message != null)
            {
                float fieldsHeight =
                    GetFieldsHeight(contentPosition.width, selectedKind);
                row.y = contentPosition.y + line + spacing;
                if (fieldsHeight > 0f)
                {
                    row.y += fieldsHeight + spacing;
                }
                DrawMessage(
                    row,
                    message,
                    selectedKind == LocalNotificationSchedulePresetKind.Runtime
                        ? MessageType.Info
                        : MessageType.Error);
            }
            }

            EditorGUI.EndProperty();
        }
    }
}
