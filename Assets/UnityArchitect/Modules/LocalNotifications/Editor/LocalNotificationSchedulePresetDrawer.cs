using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    [CustomPropertyDrawer(typeof(LocalNotificationSchedulePreset))]
    public sealed class LocalNotificationSchedulePresetDrawer : PropertyDrawer
    {
        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            float line = EditorGUIUtility.singleLineHeight;
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            var row = new Rect(position.x, position.y, position.width, line);
            SerializedProperty kind = property.FindPropertyRelative("kind");
            var selectedKind =
                (LocalNotificationSchedulePresetKind)kind.enumValueIndex;
            EditorGUI.BeginChangeCheck();
            selectedKind =
                (LocalNotificationSchedulePresetKind)EditorGUI.EnumPopup(
                    row,
                    label,
                    selectedKind);
            if (EditorGUI.EndChangeCheck())
            {
                kind.enumValueIndex = (int)selectedKind;
                GUI.changed = true;
            }

            row.y += line + spacing;

            switch (selectedKind)
            {
                case LocalNotificationSchedulePresetKind.Delay:
                    DrawCompactInts(
                        row,
                        "Delay",
                        new[] { "Days", "Hours", "Minutes" },
                        new[]
                        {
                            property.FindPropertyRelative("delayDays"),
                            property.FindPropertyRelative("delayHours"),
                            property.FindPropertyRelative("delayMinutes")
                        },
                        new[]
                        {
                            LocalNotificationSchedulePreset.MinimumDelayDays,
                            LocalNotificationSchedulePreset.MinimumDelayHours,
                            LocalNotificationSchedulePreset.MinimumMinute
                        },
                        new[]
                        {
                            int.MaxValue,
                            LocalNotificationSchedulePreset.MaximumDelayHours,
                            LocalNotificationSchedulePreset.MaximumMinute
                        },
                        preserveBelowMinimum: true);
                    DrawDelayError(row, property);
                    break;

                case LocalNotificationSchedulePresetKind.Daily:
                    DrawCompactInts(
                        row,
                        "Local Time",
                        new[] { "Hour", "Minute" },
                        new[]
                        {
                            property.FindPropertyRelative("dailyHour"),
                            property.FindPropertyRelative("dailyMinute")
                        },
                        new[]
                        {
                            LocalNotificationSchedulePreset.MinimumHour,
                            LocalNotificationSchedulePreset.MinimumMinute
                        },
                        new[]
                        {
                            LocalNotificationSchedulePreset.MaximumHour,
                            LocalNotificationSchedulePreset.MaximumMinute
                        },
                        preserveBelowMinimum: false);
                    break;

                case LocalNotificationSchedulePresetKind.Scheduled:
                    DrawCompactInts(
                        row,
                        "Local Date",
                        new[] { "Year", "Month", "Day" },
                        new[]
                        {
                            property.FindPropertyRelative("scheduledYear"),
                            property.FindPropertyRelative("scheduledMonth"),
                            property.FindPropertyRelative("scheduledDay")
                        },
                        new[]
                        {
                            LocalNotificationSchedulePreset.MinimumYear,
                            LocalNotificationSchedulePreset.MinimumMonth,
                            LocalNotificationSchedulePreset.MinimumDay
                        },
                        new[]
                        {
                            LocalNotificationSchedulePreset.MaximumYear,
                            LocalNotificationSchedulePreset.MaximumMonth,
                            LocalNotificationSchedulePreset.MaximumDay
                        },
                        preserveBelowMinimum: false);
                    row.y += line * 2f + spacing * 2f;
                    DrawCompactInts(
                        row,
                        "Local Time",
                        new[] { "Hour", "Minute" },
                        new[]
                        {
                            property.FindPropertyRelative("scheduledHour"),
                            property.FindPropertyRelative("scheduledMinute")
                        },
                        new[]
                        {
                            LocalNotificationSchedulePreset.MinimumHour,
                            LocalNotificationSchedulePreset.MinimumMinute
                        },
                        new[]
                        {
                            LocalNotificationSchedulePreset.MaximumHour,
                            LocalNotificationSchedulePreset.MaximumMinute
                        },
                        preserveBelowMinimum: false);
                    break;

                default:
                    EditorGUI.HelpBox(
                        new Rect(row.x, row.y, row.width, line * 1.8f),
                        "Game code supplies the schedule for each occurrence.",
                        MessageType.Info);
                    break;
            }

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            SerializedProperty kind = property.FindPropertyRelative("kind");
            float line = EditorGUIUtility.singleLineHeight;
            float spacing = EditorGUIUtility.standardVerticalSpacing;

            if (kind != null &&
                (LocalNotificationSchedulePresetKind)kind.enumValueIndex ==
                LocalNotificationSchedulePresetKind.Scheduled)
            {
                return line * 5f + spacing * 4f;
            }

            if (kind != null &&
                (LocalNotificationSchedulePresetKind)kind.enumValueIndex ==
                LocalNotificationSchedulePresetKind.Runtime)
            {
                return line + spacing + line * 1.8f;
            }

            if (kind != null &&
                (LocalNotificationSchedulePresetKind)kind.enumValueIndex ==
                LocalNotificationSchedulePresetKind.Delay &&
                !string.IsNullOrEmpty(GetDelayError(property)))
            {
                return line * 4.8f + spacing * 3f;
            }

            return line * 3f + spacing * 2f;
        }

        private static void DrawCompactInts(
            Rect rect,
            string label,
            string[] captions,
            SerializedProperty[] properties,
            int[] minimums,
            int[] maximums,
            bool preserveBelowMinimum)
        {
            float line = EditorGUIUtility.singleLineHeight;
            float verticalSpacing = EditorGUIUtility.standardVerticalSpacing;
            Rect captionsRect = EditorGUI.PrefixLabel(
                new Rect(rect.x, rect.y, rect.width, line),
                new GUIContent(label));
            var valuesRect = new Rect(
                captionsRect.x,
                rect.y + line + verticalSpacing,
                captionsRect.width,
                line);
            float spacing = 4f;
            float cellWidth =
                (captionsRect.width - spacing * (properties.Length - 1)) /
                properties.Length;

            for (int index = 0; index < properties.Length; index++)
            {
                float x =
                    captionsRect.x + index * (cellWidth + spacing);
                var captionCell = new Rect(
                    x,
                    captionsRect.y,
                    cellWidth,
                    captionsRect.height);
                var valueCell = new Rect(
                    x,
                    valuesRect.y,
                    cellWidth,
                    valuesRect.height);
                EditorGUI.LabelField(
                    captionCell,
                    captions[index],
                    EditorStyles.centeredGreyMiniLabel);
                int current = properties[index].intValue;
                int entered = EditorGUI.IntField(valueCell, current);
                if (entered == current)
                {
                    continue;
                }

                properties[index].intValue =
                    preserveBelowMinimum && entered < minimums[index]
                        ? entered
                        : Mathf.Clamp(
                            entered,
                            minimums[index],
                            maximums[index]);
            }
        }

        private static void DrawDelayError(
            Rect row,
            SerializedProperty property)
        {
            string error = GetDelayError(property);
            if (string.IsNullOrEmpty(error))
            {
                return;
            }

            float line = EditorGUIUtility.singleLineHeight;
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            EditorGUI.HelpBox(
                new Rect(
                    row.x,
                    row.y + line * 2f + spacing * 2f,
                    row.width,
                    line * 1.8f),
                error,
                MessageType.Error);
        }

        private static string GetDelayError(SerializedProperty property)
        {
            int days = property.FindPropertyRelative("delayDays").intValue;
            int hours = property.FindPropertyRelative("delayHours").intValue;
            int minutes =
                property.FindPropertyRelative("delayMinutes").intValue;

            if (days < 0 || hours < 0 || minutes < 0)
            {
                return "Delay values cannot be negative.";
            }

            return days == 0 && hours == 0 && minutes == 0
                ? "Delay must be at least one minute."
                : string.Empty;
        }
    }
}
