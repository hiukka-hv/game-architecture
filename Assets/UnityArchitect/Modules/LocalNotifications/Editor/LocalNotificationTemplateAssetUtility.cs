using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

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
            string suggestedName = "New Notification")
        {
            if (IsEditorBusy())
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

            var serialized = new SerializedObject(template);
            serialized.FindProperty("notificationId").stringValue =
                SuggestNotificationId(assetName);
            serialized.FindProperty("defaultTitle").stringValue = displayName;
            serialized.FindProperty("defaultBody").stringValue = displayName;
            InitializeSchedule(
                serialized.FindProperty("defaultSchedule"),
                scheduleKind);
            serialized.ApplyModifiedPropertiesWithoutUndo();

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
            string suggestedName = "New Notification")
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
                created);
            AddCreateMenuItem(
                menu,
                "Delayed Notification",
                LocalNotificationSchedulePresetKind.Delay,
                owner,
                suggestedName,
                created);
            AddCreateMenuItem(
                menu,
                "Scheduled Notification",
                LocalNotificationSchedulePresetKind.Scheduled,
                owner,
                suggestedName,
                created);
            AddCreateMenuItem(
                menu,
                "Runtime Notification",
                LocalNotificationSchedulePresetKind.Runtime,
                owner,
                suggestedName,
                created);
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
            ShowCreateMenu(
                target,
                template => AssignCreatedTemplate(
                    target,
                    propertyPath,
                    template),
                suggestedName);
        }

        private static void AddCreateMenuItem(
            GenericMenu menu,
            string label,
            LocalNotificationSchedulePresetKind kind,
            Object owner,
            string suggestedName,
            Action<LocalNotificationTemplate> created)
        {
            menu.AddItem(
                new GUIContent(label),
                false,
                () =>
                {
                    LocalNotificationTemplate template = CreateTemplate(
                        kind,
                        owner,
                        suggestedName);
                    if (template != null)
                    {
                        created?.Invoke(template);
                    }
                });
        }

        private static void AssignCreatedTemplate(
            Object target,
            string propertyPath,
            LocalNotificationTemplate template)
        {
            if (target == null || template == null)
            {
                return;
            }

            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(propertyPath);
            if (property == null ||
                property.propertyType != SerializedPropertyType.ObjectReference)
            {
                Undo.DestroyObjectImmediate(template);
                throw new InvalidOperationException(
                    $"Serialized field '{propertyPath}' is no longer available.");
            }

            property.objectReferenceValue = template;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
            EditorGUIUtility.PingObject(template);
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
