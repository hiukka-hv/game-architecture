using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    [CustomEditor(typeof(LocalNotificationTemplate))]
    public sealed class LocalNotificationTemplateEditor : UnityEditor.Editor
    {
        private string[] _groupKeys = Array.Empty<string>();
        private bool _refreshScheduled;
        private bool _editingCustomGroup;

        private void OnEnable()
        {
            EditorApplication.projectChanged += ScheduleGroupRefresh;
            RefreshGroupKeys();
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= ScheduleGroupRefresh;
            EditorApplication.delayCall -= RefreshGroupKeys;
            _refreshScheduled = false;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            bool busy =
                EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating;

            EditorUiLayout.DrawSectionHeader("Notification Template");
            EditorGUILayout.HelpBox(
                "This asset owns reusable content and an optional default " +
                "schedule. Game code may still supply dynamic content, " +
                "payload and schedule per occurrence.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(busy))
            {
                LocalNotificationListGUI.DrawContent(serializedObject);
                LocalNotificationListGUI.DrawSchedule(serializedObject);
                EditorGUILayout.Space(3f);
                EditorUiLayout.DrawSectionHeader("Delivery");
                EditorGUILayout.PropertyField(
                    serializedObject.FindProperty("badge"));
                EditorGUILayout.PropertyField(
                    serializedObject.FindProperty("showInForeground"));
                DrawGroup(serializedObject.FindProperty("group"));
            }

            if (serializedObject.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(target);
                ScheduleGroupRefresh();
            }

            EditorGUILayout.Space(6f);
            EditorUiLayout.DrawSectionHeader("Template Actions");
            if (EditorUiLayout.PrimaryButton(
                    "Open Local Notifications Manager"))
            {
                LocalNotificationsManagerWindow.Open(
                    (LocalNotificationTemplate)target);
            }
        }

        private void DrawGroup(SerializedProperty group)
        {
            string current = group.stringValue ?? string.Empty;
            int existingIndex = Array.IndexOf(_groupKeys, current);
            var options = new string[_groupKeys.Length + 2];
            options[0] = "None";
            Array.Copy(_groupKeys, 0, options, 1, _groupKeys.Length);
            options[options.Length - 1] = "New Group...";
            int selected = string.IsNullOrEmpty(current) && !_editingCustomGroup
                ? 0
                : existingIndex >= 0 && !_editingCustomGroup
                    ? existingIndex + 1
                    : options.Length - 1;
            int next = EditorGUILayout.Popup(
                new GUIContent(
                    "Group (Optional)",
                    "The same stable key groups notifications on Android and " +
                    "iOS. Blank means no group."),
                selected,
                options);

            if (next != selected)
            {
                if (next == 0)
                {
                    group.stringValue = string.Empty;
                    _editingCustomGroup = false;
                }
                else if (next == options.Length - 1)
                {
                    _editingCustomGroup = true;
                }
                else
                {
                    group.stringValue = _groupKeys[next - 1];
                    _editingCustomGroup = false;
                }
            }

            if (_editingCustomGroup ||
                (!string.IsNullOrEmpty(current) && existingIndex < 0))
            {
                group.stringValue = EditorGUILayout.TextField(
                    new GUIContent("Group Key", "Example: daily_rewards"),
                    group.stringValue ?? string.Empty);
            }
        }

        private void ScheduleGroupRefresh()
        {
            if (_refreshScheduled)
            {
                return;
            }

            _refreshScheduled = true;
            EditorApplication.delayCall += RefreshGroupKeys;
        }

        private void RefreshGroupKeys()
        {
            EditorApplication.delayCall -= RefreshGroupKeys;
            _refreshScheduled = false;
            string[] guids = AssetDatabase.FindAssets(
                "t:LocalNotificationTemplate");
            var groups = new SortedSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < guids.Length; index++)
            {
                LocalNotificationTemplate template =
                    AssetDatabase.LoadAssetAtPath<LocalNotificationTemplate>(
                        AssetDatabase.GUIDToAssetPath(guids[index]));
                if (template != null &&
                    !string.IsNullOrWhiteSpace(template.Group))
                {
                    groups.Add(template.Group.Trim());
                }
            }

            _groupKeys = new string[groups.Count];
            groups.CopyTo(_groupKeys);
            Repaint();
        }
    }
}
