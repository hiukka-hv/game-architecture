using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    public sealed partial class LocalNotificationSchedulePresetDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return GetHeightForWidth(property, EditorUiProperty.GetCurrentContentWidth());
        }

        internal static float GetHeightForWidth(SerializedProperty property, float width)
        {
            float line = EditorGUIUtility.singleLineHeight;
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            ScheduleProperties properties = new ScheduleProperties(property);
            if (!properties.IsComplete)
            {
                return EditorUiProperty.GetHelpBoxHeight(SchemaErrorContent, width);
            }

            if (properties.Kind.hasMultipleDifferentValues)
            {
                return line + spacing +
                       EditorUiProperty.GetHelpBoxHeight(MixedScheduleContent, width);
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

        private static float GetFieldsHeight(float width, LocalNotificationSchedulePresetKind kind)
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
            float cellWidth = Mathf.Max(0f, (cells.width - spacing * (count - 1)) / count);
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
            EditorGUI.LabelField(new Rect(x, captions.y, cellWidth, line), caption, EditorStyles.centeredGreyMiniLabel);
            DrawIntField(
                new Rect(x, captions.y + line + EditorGUIUtility.standardVerticalSpacing, cellWidth, line),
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
            DrawIntField(rect, caption, property, minimum, maximum, preserveInvalid);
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

        private static GUIContent GetStackedLabel(string groupLabel, string fieldLabel)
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
    }
}
