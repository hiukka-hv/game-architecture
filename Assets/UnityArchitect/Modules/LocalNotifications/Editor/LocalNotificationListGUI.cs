using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    internal sealed class LocalNotificationListGUI
    {
        private readonly Dictionary<int, SerializedObject> _serializedById =
            new Dictionary<int, SerializedObject>();
        private readonly HashSet<int> _expanded = new HashSet<int>();
        private readonly HashSet<int> _editingNewGroup = new HashSet<int>();

        public LocalNotificationTemplate SelectedTemplate { get; private set; }

        public void SetTemplates(LocalNotificationTemplate[] templates)
        {
            _serializedById.Clear();
            if (templates == null)
            {
                SelectedTemplate = null;
                return;
            }

            bool selectedStillExists = false;
            for (int index = 0; index < templates.Length; index++)
            {
                LocalNotificationTemplate template = templates[index];
                if (template == null)
                {
                    continue;
                }

                _serializedById[template.GetInstanceID()] =
                    new SerializedObject(template);
                selectedStillExists |= template == SelectedTemplate;
            }

            if (!selectedStillExists)
            {
                SelectedTemplate = null;
            }
        }

        public void Select(
            LocalNotificationTemplate template,
            bool expand = false)
        {
            SelectedTemplate = template;
            if (template != null && expand)
            {
                _expanded.Add(template.GetInstanceID());
            }
        }

        public bool Draw(
            LocalNotificationTemplate[] templates,
            string search,
            string[] groupKeys,
            IReadOnlyDictionary<int, string> validationById,
            bool editorBusy)
        {
            bool changed = false;
            bool found = false;

            for (int index = 0; index < templates.Length; index++)
            {
                LocalNotificationTemplate template = templates[index];
                if (!MatchesSearch(template, search))
                {
                    continue;
                }

                found = true;
                changed |= DrawRow(
                    template,
                    groupKeys,
                    validationById,
                    editorBusy);
            }

            if (!found)
            {
                EditorGUILayout.HelpBox(
                    templates.Length == 0
                        ? "Create a notification template to define reusable " +
                          "content and scheduling."
                        : "No notification matches the search.",
                    MessageType.Info);
            }

            return changed;
        }

        private bool DrawRow(
            LocalNotificationTemplate template,
            string[] groupKeys,
            IReadOnlyDictionary<int, string> validationById,
            bool editorBusy)
        {
            int instanceId = template.GetInstanceID();
            bool expanded = _expanded.Contains(instanceId);
            validationById.TryGetValue(instanceId, out string error);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool nextExpanded = EditorGUILayout.Foldout(
                        expanded,
                        template.name,
                        true,
                        EditorStyles.foldout);
                    if (nextExpanded != expanded)
                    {
                        expanded = nextExpanded;
                        if (expanded)
                        {
                            _expanded.Add(instanceId);
                            SelectedTemplate = template;
                        }
                        else
                        {
                            _expanded.Remove(instanceId);
                        }
                    }

                    GUILayout.Label(
                        GetScheduleSummary(template),
                        EditorStyles.miniLabel,
                        GUILayout.Width(145f));
                    GUILayout.Label(
                        string.IsNullOrWhiteSpace(template.NotificationId)
                            ? "<missing id>"
                            : template.NotificationId,
                        EditorStyles.miniLabel,
                        GUILayout.Width(150f));
                    GUILayout.Label(
                        string.IsNullOrEmpty(error) ? "Valid" : "Error",
                        string.IsNullOrEmpty(error)
                            ? EditorStyles.miniLabel
                            : EditorStyles.miniBoldLabel,
                        GUILayout.Width(40f));

                    if (GUILayout.Button("Ping", GUILayout.Width(42f)))
                    {
                        SelectedTemplate = template;
                        Selection.activeObject = template;
                        EditorGUIUtility.PingObject(template);
                    }
                }

                if (!expanded)
                {
                    return false;
                }

                if (!_serializedById.TryGetValue(
                        instanceId,
                        out SerializedObject serialized))
                {
                    serialized = new SerializedObject(template);
                    _serializedById[instanceId] = serialized;
                }

                serialized.Update();
                using (new EditorGUI.DisabledScope(editorBusy))
                {
                    DrawContent(serialized);
                    DrawSchedule(serialized);
                    DrawDelivery(serialized, groupKeys, instanceId);
                }

                bool changed = serialized.ApplyModifiedProperties();
                if (changed)
                {
                    EditorUtility.SetDirty(template);
                    GUI.changed = true;
                }

                if (!string.IsNullOrEmpty(error))
                {
                    EditorGUILayout.HelpBox(error, MessageType.Error);
                }

                return changed;
            }
        }

        internal static void DrawContent(SerializedObject serialized)
        {
            EditorGUILayout.LabelField("Content", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(
                serialized.FindProperty("notificationId"),
                new GUIContent(
                    "Notification ID",
                    "Stable logical ID used by Game code and cancellation."));
            EditorGUILayout.PropertyField(
                serialized.FindProperty("defaultTitle"),
                new GUIContent("Default Title"));
            EditorGUILayout.PropertyField(
                serialized.FindProperty("defaultBody"),
                new GUIContent("Default Body"));
        }

        internal static void DrawSchedule(SerializedObject serialized)
        {
            EditorGUILayout.Space(3f);
            EditorGUILayout.LabelField("Schedule", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(
                serialized.FindProperty("defaultSchedule"),
                new GUIContent("Default Schedule"));
        }

        private void DrawDelivery(
            SerializedObject serialized,
            string[] groupKeys,
            int instanceId)
        {
            EditorGUILayout.Space(3f);
            EditorGUILayout.LabelField("Delivery", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serialized.FindProperty("badge"));
            EditorGUILayout.PropertyField(
                serialized.FindProperty("showInForeground"));
            DrawGroup(
                serialized.FindProperty("group"),
                groupKeys,
                instanceId);
        }

        private void DrawGroup(
            SerializedProperty group,
            string[] groupKeys,
            int instanceId)
        {
            string current = group.stringValue ?? string.Empty;
            bool editingNew = _editingNewGroup.Contains(instanceId);
            int existingIndex = Array.IndexOf(groupKeys, current);
            int optionCount = groupKeys.Length + 2;
            var options = new string[optionCount];
            options[0] = "None";
            Array.Copy(groupKeys, 0, options, 1, groupKeys.Length);
            options[optionCount - 1] = "New Group...";

            int selected = string.IsNullOrEmpty(current) && !editingNew
                ? 0
                : existingIndex >= 0 && !editingNew
                    ? existingIndex + 1
                    : optionCount - 1;
            int next = EditorGUILayout.Popup(
                new GUIContent(
                    "Group (Optional)",
                    "Notifications with the same stable key are grouped by " +
                    "the operating system."),
                selected,
                options);

            if (next != selected)
            {
                if (next == 0)
                {
                    group.stringValue = string.Empty;
                    _editingNewGroup.Remove(instanceId);
                }
                else if (next == optionCount - 1)
                {
                    _editingNewGroup.Add(instanceId);
                }
                else
                {
                    group.stringValue = groupKeys[next - 1];
                    _editingNewGroup.Remove(instanceId);
                }
            }

            if (_editingNewGroup.Contains(instanceId) ||
                (!string.IsNullOrEmpty(current) && existingIndex < 0))
            {
                group.stringValue = EditorGUILayout.TextField(
                    new GUIContent("Group Key", "Example: daily_rewards"),
                    group.stringValue ?? string.Empty);
            }
        }

        private static string GetScheduleSummary(
            LocalNotificationTemplate template)
        {
            try
            {
                return template.DefaultSchedule.GetSummary();
            }
            catch (Exception)
            {
                return "Invalid schedule";
            }
        }

        private static bool MatchesSearch(
            LocalNotificationTemplate template,
            string search)
        {
            if (template == null)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(search))
            {
                return true;
            }

            string query = search.Trim();
            return Contains(template.name, query) ||
                   Contains(template.NotificationId, query) ||
                   Contains(template.DefaultTitle, query) ||
                   Contains(template.Group, query);
        }

        private static bool Contains(string value, string query)
        {
            return !string.IsNullOrEmpty(value) &&
                   value.IndexOf(
                       query,
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
