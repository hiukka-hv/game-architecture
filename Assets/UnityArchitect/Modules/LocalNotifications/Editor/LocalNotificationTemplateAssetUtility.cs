using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityEngine;
using Object = UnityEngine.Object;

[assembly: InternalsVisibleTo("UnityArchitect.LocalNotifications.Tests")]

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    internal static class LocalNotificationTemplateAssetUtility
    {
        public static LocalNotificationTemplate CreateTemplate(
            Object owner = null,
            string suggestedName = "New Notification")
        {
            return CreateTemplate(
                LocalNotificationSchedulePresetKind.Runtime,
                owner,
                suggestedName);
        }

        public static LocalNotificationTemplate CreateTemplate(
            LocalNotificationSchedulePresetKind scheduleKind,
            Object owner = null,
            string suggestedName = "New Notification",
            Func<bool> canAssign = null)
        {
            if (IsEditorBusy() || !CheckAssignmentGuard(canAssign))
            {
                return null;
            }

            string path = EditorUtility.SaveFilePanelInProject(
                "Create Local Notification Template",
                string.IsNullOrWhiteSpace(suggestedName)
                    ? "New Notification"
                    : suggestedName.Trim(),
                "asset",
                "Choose where to save the notification template.",
                ResolveDefaultFolder(owner));

            if (string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            if (IsEditorBusy() || !CheckAssignmentGuard(canAssign))
            {
                return null;
            }

            path = NormalizePath(path);
            if (!IsWritableUserAssetPath(path) ||
                !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path)))
            {
                EditorUtility.DisplayDialog(
                    "Cannot Create Notification Template",
                    "Choose an unused path under the project's Assets " +
                    "folder, outside Assets/UnityArchitect.",
                    "OK");
                return null;
            }

            string assetName = Path.GetFileNameWithoutExtension(path);
            string displayName = GetDisplayName(assetName);
            var template =
                ScriptableObject.CreateInstance<LocalNotificationTemplate>();
            template.name = assetName;

            using (SerializedObject serialized = new SerializedObject(template))
            {
                serialized.FindProperty("notificationId").stringValue =
                    SuggestNotificationId(assetName);
                serialized.FindProperty("defaultTitle").stringValue = displayName;
                serialized.FindProperty("defaultBody").stringValue = displayName;
                InitializeSchedule(
                    serialized.FindProperty("defaultSchedule"),
                    scheduleKind);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            try
            {
                AssetDatabase.CreateAsset(template, path);
            }
            catch
            {
                Object.DestroyImmediate(template);
                throw;
            }

            Undo.RegisterCreatedObjectUndo(
                template,
                "Create Local Notification Template");
            AssetDatabase.SaveAssetIfDirty(template);
            EditorGUIUtility.PingObject(template);
            return template;
        }

        public static void ShowCreateMenu(
            Object owner,
            Action<LocalNotificationTemplate> created = null,
            string suggestedName = "New Notification",
            Func<bool> canAssign = null)
        {
            if (IsEditorBusy())
            {
                return;
            }

            var menu = new GenericMenu();
            AddCreateMenuItem(
                menu,
                "Daily Notification",
                LocalNotificationSchedulePresetKind.Daily,
                owner,
                suggestedName,
                created, canAssign);
            AddCreateMenuItem(
                menu,
                "Delayed Notification",
                LocalNotificationSchedulePresetKind.Delay,
                owner,
                suggestedName,
                created, canAssign);
            AddCreateMenuItem(
                menu,
                "Scheduled Notification",
                LocalNotificationSchedulePresetKind.Scheduled,
                owner,
                suggestedName,
                created, canAssign);
            AddCreateMenuItem(
                menu,
                "Runtime Notification",
                LocalNotificationSchedulePresetKind.Runtime,
                owner,
                suggestedName,
                created, canAssign);
            menu.ShowAsContext();
        }

        public static void CreateAndAssign(
            SerializedProperty templateProperty,
            string suggestedName)
        {
            if (!CanAssign(templateProperty))
            {
                return;
            }

            Object target = templateProperty.serializedObject.targetObject;
            string propertyPath = templateProperty.propertyPath;
            templateProperty.serializedObject.ApplyModifiedProperties();
            EditorUiSelectionSnapshot snapshot = new EditorUiSelectionSnapshot(target);
            ShowCreateMenu(
                target,
                template =>
                {
                    if (!TryAssignCreatedTemplate(target, propertyPath, template, snapshot))
                    {
                        EditorGUIUtility.PingObject(template);
                        EditorUtility.DisplayDialog("Notification Not Assigned",
                            "The target changed. The created template is kept at the chosen path; " +
                            "assign it manually or undo its creation.", "OK");
                    }
                },
                suggestedName,
                () => CanAssignCurrent(target, propertyPath, snapshot));
        }

        private static void AddCreateMenuItem(
            GenericMenu menu,
            string label,
            LocalNotificationSchedulePresetKind kind,
            Object owner,
            string suggestedName,
            Action<LocalNotificationTemplate> created,
            Func<bool> canAssign)
        {
            menu.AddItem(
                new GUIContent(label),
                false,
                () =>
                {
                    LocalNotificationTemplate template = CreateTemplate(
                        kind,
                        owner,
                        suggestedName, canAssign);
                    if (template != null)
                    {
                        created?.Invoke(template);
                    }
                });
        }

        internal static bool CanAssignCurrent(
            Object target, string propertyPath, EditorUiSelectionSnapshot snapshot)
        {
            if (target == null || !snapshot.IsCurrent())
            {
                return false;
            }

            using (SerializedObject serialized = new SerializedObject(target))
            {
                SerializedProperty property = serialized.FindProperty(propertyPath);
                return property != null && property.propertyType == SerializedPropertyType.ObjectReference &&
                    property.objectReferenceValue == null;
            }
        }

        internal static bool TryAssignCreatedTemplate(
            Object target, string propertyPath, LocalNotificationTemplate template,
            EditorUiSelectionSnapshot snapshot)
        {
            if (template == null || !CanAssignCurrent(target, propertyPath, snapshot))
            {
                return false;
            }

            using (SerializedObject serialized = new SerializedObject(target))
            {
                serialized.FindProperty(propertyPath).objectReferenceValue = template;
                serialized.ApplyModifiedProperties();
            }
            EditorUtility.SetDirty(target);
            return true;
        }

        private static bool CheckAssignmentGuard(Func<bool> canAssign)
        {
            if (canAssign == null || canAssign())
            {
                return true;
            }

            EditorUtility.DisplayDialog("Notification Target Changed",
                "The target changed while the creation workflow was open. Reopen Create to try again.", "OK");
            return false;
        }

        private static void InitializeSchedule(
            SerializedProperty schedule,
            LocalNotificationSchedulePresetKind kind)
        {
            if (schedule == null)
            {
                throw new InvalidOperationException(
                    "Local Notification Template is missing its schedule field.");
            }

            schedule.FindPropertyRelative("kind").enumValueIndex = (int)kind;
            schedule.FindPropertyRelative("delayDays").intValue = 0;
            schedule.FindPropertyRelative("delayHours").intValue = 1;
            schedule.FindPropertyRelative("delayMinutes").intValue = 0;
            schedule.FindPropertyRelative("dailyHour").intValue = 9;
            schedule.FindPropertyRelative("dailyMinute").intValue = 0;

            DateTime tomorrow = DateTime.Today.AddDays(1);
            schedule.FindPropertyRelative("scheduledYear").intValue =
                tomorrow.Year;
            schedule.FindPropertyRelative("scheduledMonth").intValue =
                tomorrow.Month;
            schedule.FindPropertyRelative("scheduledDay").intValue =
                tomorrow.Day;
            schedule.FindPropertyRelative("scheduledHour").intValue = 9;
            schedule.FindPropertyRelative("scheduledMinute").intValue = 0;
        }

        internal static string SuggestNotificationId(string value)
        {
            string source = StripNotificationSuffix(value);
            var builder = new StringBuilder(source.Length + 8);

            for (int index = 0; index < source.Length; index++)
            {
                char current = source[index];
                if (!char.IsLetterOrDigit(current))
                {
                    AppendSeparator(builder);
                    continue;
                }

                bool isUpper = char.IsUpper(current);
                if (isUpper && builder.Length > 0)
                {
                    char previousSource = source[index - 1];
                    bool previousLowerOrDigit =
                        char.IsLower(previousSource) ||
                        char.IsDigit(previousSource);
                    bool acronymBoundary =
                        char.IsUpper(previousSource) &&
                        index + 1 < source.Length &&
                        char.IsLower(source[index + 1]);

                    if (previousLowerOrDigit || acronymBoundary)
                    {
                        AppendSeparator(builder);
                    }
                }

                builder.Append(char.ToLowerInvariant(current));
            }

            string result = builder.ToString().Trim('_');
            if (result.Length == 0)
            {
                result = "notification";
            }

            if (result.Length > LocalNotificationTemplate.MaximumIdLength)
            {
                result = result.Substring(
                    0,
                    LocalNotificationTemplate.MaximumIdLength).TrimEnd('_');
            }

            return result;
        }

        private static bool CanAssign(SerializedProperty property)
        {
            return property != null &&
                   property.propertyType ==
                   SerializedPropertyType.ObjectReference &&
                   property.objectReferenceValue == null &&
                   !property.serializedObject.isEditingMultipleObjects &&
                   !IsEditorBusy();
        }

        private static string ResolveDefaultFolder(Object owner)
        {
            string folder;
            if (owner is MonoBehaviour behaviour)
            {
                MonoScript script = MonoScript.FromMonoBehaviour(behaviour);
                if (TryGetUserFolder(
                        AssetDatabase.GetAssetPath(script),
                        out folder))
                {
                    return folder;
                }
            }
            else if (owner is ScriptableObject scriptableObject)
            {
                MonoScript script =
                    MonoScript.FromScriptableObject(scriptableObject);
                if (TryGetUserFolder(
                        AssetDatabase.GetAssetPath(script),
                        out folder))
                {
                    return folder;
                }
            }

            if (TryGetUserFolder(
                    AssetDatabase.GetAssetPath(owner),
                    out folder))
            {
                return folder;
            }

            string selectedPath =
                AssetDatabase.GetAssetPath(Selection.activeObject);
            return TryGetUserFolder(selectedPath, out folder)
                ? folder
                : "Assets";
        }

        private static bool TryGetUserFolder(
            string path,
            out string folder)
        {
            folder = string.Empty;
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            string normalized = NormalizePath(path);
            if (!AssetDatabase.IsValidFolder(normalized))
            {
                normalized = NormalizePath(Path.GetDirectoryName(normalized));
            }

            if (!AssetDatabase.IsValidFolder(normalized) ||
                !IsWritableUserFolder(normalized))
            {
                return false;
            }

            folder = normalized;
            return true;
        }

        private static bool IsWritableUserAssetPath(string path)
        {
            return path.StartsWith("Assets/", StringComparison.Ordinal) &&
                   !path.StartsWith(
                       "Assets/UnityArchitect/",
                       StringComparison.Ordinal);
        }

        private static bool IsWritableUserFolder(string path)
        {
            return string.Equals(path, "Assets", StringComparison.Ordinal) ||
                   (path.StartsWith("Assets/", StringComparison.Ordinal) &&
                    !path.StartsWith(
                        "Assets/UnityArchitect/",
                        StringComparison.Ordinal));
        }

        private static string GetDisplayName(string value)
        {
            string stripped = StripNotificationSuffix(value);
            string displayName = ObjectNames.NicifyVariableName(stripped);
            return string.IsNullOrWhiteSpace(displayName)
                ? "Notification"
                : displayName.Trim();
        }

        private static string StripNotificationSuffix(string value)
        {
            string result = string.IsNullOrWhiteSpace(value)
                ? "Notification"
                : value.Trim();
            string[] suffixes =
            {
                "NotificationTemplate",
                "Notification Template",
                "Notification"
            };

            for (int index = 0; index < suffixes.Length; index++)
            {
                string suffix = suffixes[index];
                if (result.EndsWith(
                        suffix,
                        StringComparison.OrdinalIgnoreCase) &&
                    result.Length > suffix.Length)
                {
                    return result.Substring(
                        0,
                        result.Length - suffix.Length).Trim();
                }
            }

            return result;
        }

        private static void AppendSeparator(StringBuilder builder)
        {
            if (builder.Length > 0 && builder[builder.Length - 1] != '_')
            {
                builder.Append('_');
            }
        }

        private static string NormalizePath(string path)
        {
            return string.IsNullOrWhiteSpace(path)
                ? string.Empty
                : path.Replace('\\', '/').TrimEnd('/');
        }

        private static bool IsEditorBusy()
        {
            return EditorApplication.isPlayingOrWillChangePlaymode ||
                   EditorApplication.isCompiling ||
                   EditorApplication.isUpdating;
        }
    }
}
