using System;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityEngine;
using Object = UnityEngine.Object;

[assembly: InternalsVisibleTo("UnityArchitect.LocalNotifications.Tests")]

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    internal static partial class LocalNotificationTemplateAssetUtility
    {
        public static LocalNotificationTemplate CreateTemplate(
            Object owner = null,
            string suggestedName = "New Notification")
        {
            return CreateTemplate(LocalNotificationSchedulePresetKind.Runtime, owner, suggestedName);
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
                InitializeSchedule(serialized.FindProperty("defaultSchedule"), scheduleKind);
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

            Undo.RegisterCreatedObjectUndo(template, "Create Local Notification Template");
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

        public static void CreateAndAssign(SerializedProperty templateProperty, string suggestedName)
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
                    LocalNotificationTemplate template = CreateTemplate(kind, owner, suggestedName, canAssign);
                    if (template != null)
                    {
                        created?.Invoke(template);
                    }
                });
        }

        internal static bool CanAssignCurrent(Object target, string propertyPath, EditorUiSelectionSnapshot snapshot)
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

        private static void InitializeSchedule(SerializedProperty schedule, LocalNotificationSchedulePresetKind kind)
        {
            if (schedule == null)
            {
                throw new InvalidOperationException("Local Notification Template is missing its schedule field.");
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

        private static bool CanAssign(SerializedProperty property)
        {
            return property != null &&
                   property.propertyType ==
                   SerializedPropertyType.ObjectReference &&
                   property.objectReferenceValue == null &&
                   !property.serializedObject.isEditingMultipleObjects &&
                   !IsEditorBusy();
        }

        private static bool IsEditorBusy()
        {
            return EditorUiProperty.IsAuthoringBusy();
        }
    }
}
