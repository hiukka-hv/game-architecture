using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    [CustomPropertyDrawer(typeof(LocalNotificationSchedulePreset))]
    public sealed class LocalNotificationSchedulePresetDrawer : PropertyDrawer
    {
        private static readonly GUIContent SchemaErrorContent = new GUIContent(
            "LocalNotificationSchedulePreset schema is incomplete.");
        private static readonly GUIContent MixedScheduleContent = new GUIContent(
            "Multiple schedule presets are selected.");
        private static readonly GUIContent RuntimeScheduleContent = new GUIContent(
            "Game code supplies the schedule for each occurrence.");
        private static readonly GUIContent NegativeDelayContent = new GUIContent(
            "Delay values cannot be negative.");
        private static readonly GUIContent DelayHoursContent = new GUIContent(
            "Delay hours cannot exceed 23.");
        private static readonly GUIContent DelayMinutesContent = new GUIContent(
            "Delay minutes cannot exceed 59.");
        private static readonly GUIContent EmptyDelayContent = new GUIContent(
            "Delay must be at least one minute.");
        private static readonly GUIContent OversizedDelayContent = new GUIContent(
            "Delay is too large.");
        private static readonly GUIContent DailyTimeContent = new GUIContent(
            "Daily local time is invalid.");
        private static readonly GUIContent ScheduledDateContent = new GUIContent(
            "Scheduled local date is invalid.");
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

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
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
                EditorGUI.HelpBox(
                    contentPosition,
                    SchemaErrorContent.text,
                    MessageType.Error);
                EditorGUI.EndProperty();
                return;
            }

            Rect row = new Rect(
                contentPosition.x,
                contentPosition.y,
                contentPosition.width,
                line);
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
                DrawMessage(
                    row,
                    MixedScheduleContent,
                    MessageType.Info);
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

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            return GetHeightForWidth(
                property,
                EditorUiProperty.GetCurrentContentWidth());
        }

        internal static float GetHeightForWidth(
            SerializedProperty property,
            float width)
        {
            float line = EditorGUIUtility.singleLineHeight;
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            ScheduleProperties properties = new ScheduleProperties(property);
            if (!properties.IsComplete)
            {
                return EditorUiProperty.GetHelpBoxHeight(
                    SchemaErrorContent,
                    width);
            }

            if (properties.Kind.hasMultipleDifferentValues)
            {
                return line + spacing +
                       EditorUiProperty.GetHelpBoxHeight(
                           MixedScheduleContent,
                           width);
            }

            LocalNotificationSchedulePresetKind kind =
                (LocalNotificationSchedulePresetKind)
                properties.Kind.enumValueIndex;
            float height = line;
            float fieldsHeight = GetFieldsHeight(width, kind);
            if (fieldsHeight > 0f)
            {
                height += spacing + fieldsHeight;
            }

            if (kind == LocalNotificationSchedulePresetKind.Runtime ||
                GetValidationContent(properties, kind) != null)
            {
                GUIContent message =
                    kind == LocalNotificationSchedulePresetKind.Runtime
                        ? RuntimeScheduleContent
                        : GetValidationContent(properties, kind);
                height += spacing +
                          EditorUiProperty.GetHelpBoxHeight(message, width);
            }

            return height;
        }

        private static float GetFieldsHeight(
            float width,
            LocalNotificationSchedulePresetKind kind)
        {
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            switch (kind)
            {
                case LocalNotificationSchedulePresetKind.Delay:
                    return GetValueGroupHeight(width, 3);
                case LocalNotificationSchedulePresetKind.Daily:
                    return GetValueGroupHeight(width, 2);
                case LocalNotificationSchedulePresetKind.Scheduled:
                    return GetValueGroupHeight(width, 3) + spacing +
                           GetValueGroupHeight(width, 2);
                default:
                    return 0f;
            }
        }

        private static float GetValueGroupHeight(float width, int fieldCount)
        {
            float line = EditorGUIUtility.singleLineHeight;
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            return width >= EditorUiMetrics.PropertyInlineMinimumWidth
                ? line * 2f + spacing
                : line * fieldCount + spacing * Mathf.Max(0, fieldCount - 1);
        }

        private static void DrawValueGroup(
            Rect rect,
            float width,
            string groupLabel,
            string firstLabel,
            SerializedProperty first,
            int firstMinimum,
            int firstMaximum,
            bool firstPreservesInvalid,
            string secondLabel,
            SerializedProperty second,
            int secondMinimum,
            int secondMaximum,
            bool secondPreservesInvalid,
            string thirdLabel = null,
            SerializedProperty third = null,
            int thirdMinimum = 0,
            int thirdMaximum = 0,
            bool thirdPreservesInvalid = false)
        {
            int count = third == null ? 2 : 3;
            if (width < EditorUiMetrics.PropertyInlineMinimumWidth)
            {
                DrawStackedValue(
                    rect,
                    GetStackedLabel(groupLabel, firstLabel),
                    first,
                    firstMinimum,
                    firstMaximum,
                    firstPreservesInvalid);
                rect.y += EditorGUIUtility.singleLineHeight +
                          EditorGUIUtility.standardVerticalSpacing;
                DrawStackedValue(
                    rect,
                    GetStackedLabel(groupLabel, secondLabel),
                    second,
                    secondMinimum,
                    secondMaximum,
                    secondPreservesInvalid);
                if (third != null)
                {
                    rect.y += EditorGUIUtility.singleLineHeight +
                              EditorGUIUtility.standardVerticalSpacing;
                    DrawStackedValue(
                        rect,
                        GetStackedLabel(groupLabel, thirdLabel),
                        third,
                        thirdMinimum,
                        thirdMaximum,
                        thirdPreservesInvalid);
                }
                return;
            }

            float line = EditorGUIUtility.singleLineHeight;
            float spacing = EditorUiMetrics.InnerSpacing;
            Rect cells = EditorGUI.PrefixLabel(
                new Rect(rect.x, rect.y, rect.width, line),
                EditorGUIUtility.TrTempContent(groupLabel));
            float cellWidth = Mathf.Max(
                0f,
                (cells.width - spacing * (count - 1)) / count);
            DrawInlineValue(cells, cellWidth, 0, firstLabel, first,
                firstMinimum, firstMaximum, firstPreservesInvalid);
            DrawInlineValue(cells, cellWidth, 1, secondLabel, second,
                secondMinimum, secondMaximum, secondPreservesInvalid);
            if (third != null)
            {
                DrawInlineValue(cells, cellWidth, 2, thirdLabel, third,
                    thirdMinimum, thirdMaximum, thirdPreservesInvalid);
            }
        }

        private static void DrawInlineValue(
            Rect captions,
            float cellWidth,
            int index,
            string caption,
            SerializedProperty property,
            int minimum,
            int maximum,
            bool preserveInvalid)
        {
            float x = captions.x + index *
                (cellWidth + EditorUiMetrics.InnerSpacing);
            float line = EditorGUIUtility.singleLineHeight;
            EditorGUI.LabelField(
                new Rect(x, captions.y, cellWidth, line),
                caption,
                EditorStyles.centeredGreyMiniLabel);
            DrawIntField(
                new Rect(
                    x,
                    captions.y + line +
                    EditorGUIUtility.standardVerticalSpacing,
                    cellWidth,
                    line),
                GUIContent.none,
                property,
                minimum,
                maximum,
                preserveInvalid);
        }

        private static void DrawStackedValue(
            Rect rect,
            GUIContent caption,
            SerializedProperty property,
            int minimum,
            int maximum,
            bool preserveInvalid)
        {
            rect.height = EditorGUIUtility.singleLineHeight;
            DrawIntField(
                rect,
                caption,
                property,
                minimum,
                maximum,
                preserveInvalid);
        }

        private static void DrawIntField(
            Rect rect,
            GUIContent label,
            SerializedProperty property,
            int minimum,
            int maximum,
            bool preserveInvalid)
        {
            bool previousMixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            int current = property.intValue;
            EditorGUI.BeginChangeCheck();
            int entered = EditorGUI.IntField(rect, label, current);
            if (EditorGUI.EndChangeCheck())
            {
                property.intValue = preserveInvalid &&
                                    (entered < minimum || entered > maximum)
                    ? entered
                    : Mathf.Clamp(entered, minimum, maximum);
            }
            EditorGUI.showMixedValue = previousMixed;
        }

        private static void DrawMessage(
            Rect rect,
            GUIContent message,
            MessageType type)
        {
            rect.height = EditorUiProperty.GetHelpBoxHeight(
                message,
                rect.width);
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
                    return IsTimeValid(
                        properties.DailyHour.intValue,
                        properties.DailyMinute.intValue)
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

        private static GUIContent GetStackedLabel(
            string groupLabel,
            string fieldLabel)
        {
            if (groupLabel == "Delay")
            {
                return fieldLabel == "Days"
                    ? DelayDaysLabel
                    : fieldLabel == "Hours"
                        ? DelayHoursLabel
                        : DelayMinutesLabel;
            }

            if (groupLabel == "Local Date")
            {
                return fieldLabel == "Year"
                    ? LocalDateYearLabel
                    : fieldLabel == "Month"
                        ? LocalDateMonthLabel
                        : LocalDateDayLabel;
            }

            return fieldLabel == "Hour"
                ? LocalTimeHourLabel
                : LocalTimeMinuteLabel;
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
