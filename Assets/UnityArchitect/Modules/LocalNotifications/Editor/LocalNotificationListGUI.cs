using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    internal sealed class LocalNotificationListGUI
    {
        private const float RowActionWidth = 48f;
        private static readonly GUILayoutOption[] EmptyOptions =
            Array.Empty<GUILayoutOption>();
        private static readonly GUIContent EditContent = new GUIContent(
            "Edit",
            "Open this notification's authoring details.");
        private static readonly GUIContent CloseContent = new GUIContent(
            "Close",
            "Collapse this notification's authoring details.");
        private static readonly GUIContent NotificationIdContent =
            new GUIContent(
                "Notification ID",
                "Stable logical ID used by Game code and cancellation.");
        private static readonly GUIContent DefaultTitleContent =
            new GUIContent("Default Title");
        private static readonly GUIContent DefaultBodyContent =
            new GUIContent("Default Body");
        private static readonly GUIContent DefaultScheduleContent =
            new GUIContent("Default Schedule");
        private static readonly GUIContent GroupContent = new GUIContent(
            "Group (Optional)",
            "Notifications with the same stable key are grouped by the " +
            "operating system.");
        private static readonly GUIContent GroupKeyContent = new GUIContent(
            "Group Key",
            "Example: daily_rewards");
        private readonly Dictionary<int, SerializedObject> _serializedById =
            new Dictionary<int, SerializedObject>();
        private readonly HashSet<int> _editingNewGroup = new HashSet<int>();
        private readonly Dictionary<int, RowSnapshot> _rowById =
            new Dictionary<int, RowSnapshot>();
        private readonly EditorUiList.SearchFilter<LocalNotificationTemplate>
            _searchFilter =
                new EditorUiList.SearchFilter<LocalNotificationTemplate>(
                    MatchesSearch);
        private readonly GUIContent _badgeContent = new GUIContent();
        private string[] _groupOptions = { "None", "New Group…" };
        private string[] _groupKeysSource = Array.Empty<string>();
        private int _templateVersion;
        private int _expandedTemplateId;

        public LocalNotificationTemplate SelectedTemplate { get; private set; }

        public void SetTemplates(LocalNotificationTemplate[] templates)
        {
            foreach (SerializedObject serialized in _serializedById.Values)
            {
                serialized?.Dispose();
            }
            _serializedById.Clear();
            _rowById.Clear();
            _templateVersion++;
            _searchFilter.Invalidate();
            if (templates == null)
            {
                SelectedTemplate = null;
                return;
            }

            bool selectedStillExists = false;
            bool expandedStillExists = _expandedTemplateId == 0;
            for (int index = 0; index < templates.Length; index++)
            {
                LocalNotificationTemplate template = templates[index];
                if (template == null)
                {
                    continue;
                }

                _serializedById[template.GetInstanceID()] =
                    new SerializedObject(template);
                _rowById[template.GetInstanceID()] =
                    BuildRowSnapshot(template);
                selectedStillExists |= template == SelectedTemplate;
                expandedStillExists |=
                    template.GetInstanceID() == _expandedTemplateId;
            }

            if (!selectedStillExists)
            {
                SelectedTemplate = null;
            }
            if (!expandedStillExists)
            {
                _expandedTemplateId = 0;
                _editingNewGroup.Clear();
            }
        }

        public void Dispose()
        {
            foreach (SerializedObject serialized in _serializedById.Values)
            {
                serialized?.Dispose();
            }
            _serializedById.Clear();
            _rowById.Clear();
            _editingNewGroup.Clear();
            SelectedTemplate = null;
            _expandedTemplateId = 0;
        }

        public void Select(
            LocalNotificationTemplate template,
            bool expand = false)
        {
            SelectedTemplate = template;
            if (template != null && expand)
            {
                SetExpandedTemplate(template.GetInstanceID());
            }
            else if (template == null ||
                     _expandedTemplateId != template.GetInstanceID())
            {
                SetExpandedTemplate(0);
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
            LocalNotificationTemplate[] source =
                templates ?? Array.Empty<LocalNotificationTemplate>();
            EnsureGroupOptions(groupKeys);
            IReadOnlyList<int> visibleIndices =
                _searchFilter.GetVisibleIndices(
                    source,
                    search,
                    _templateVersion);

            for (int visibleIndex = 0;
                 visibleIndex < visibleIndices.Count;
                 visibleIndex++)
            {
                LocalNotificationTemplate template =
                    source[visibleIndices[visibleIndex]];
                DrawRow(
                    template,
                    validationById);
            }

            if (visibleIndices.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    source.Length == 0
                        ? "Create a notification template to define reusable " +
                          "content and scheduling."
                        : "No notification matches the search.",
                    MessageType.Info);
            }

            LocalNotificationTemplate expandedTemplate =
                FindExpandedTemplate(source);
            if (expandedTemplate != null)
            {
                changed |= DrawExpandedDetails(
                    expandedTemplate,
                    validationById,
                    editorBusy);
            }

            return changed;
        }

        private void DrawRow(
            LocalNotificationTemplate template,
            IReadOnlyDictionary<int, string> validationById)
        {
            int instanceId = template.GetInstanceID();
            bool expanded = _expandedTemplateId == instanceId;
            validationById.TryGetValue(instanceId, out string error);
            if (!_rowById.TryGetValue(instanceId, out RowSnapshot row))
            {
                row = BuildRowSnapshot(template);
                _rowById[instanceId] = row;
            }
            EditorUiProperty.UpdateContent(
                _badgeContent,
                string.IsNullOrEmpty(error) ? "Valid" : "Error",
                error);

            float rowHeight = EditorUiList.GetRowHeight(true);
            Rect rowBounds = GUILayoutUtility.GetRect(
                0f,
                float.MaxValue,
                rowHeight,
                rowHeight,
                EmptyOptions);
            float actionWidth = Mathf.Min(RowActionWidth, rowBounds.width);
            Rect actionRect = new Rect(
                rowBounds.x,
                rowBounds.y +
                Mathf.Max(
                    0f,
                    (rowBounds.height - EditorUiMetrics.ControlHeight) * 0.5f),
                actionWidth,
                Mathf.Min(EditorUiMetrics.ControlHeight, rowBounds.height));
            float contentX = Mathf.Min(
                rowBounds.xMax,
                actionRect.xMax + EditorUiMetrics.InnerSpacing);
            Rect contentRect = new Rect(
                contentX,
                rowBounds.y,
                Mathf.Max(0f, rowBounds.xMax - contentX),
                rowBounds.height);

            if (GUI.Button(
                    actionRect,
                    expanded ? CloseContent : EditContent,
                    EditorStyles.miniButton))
            {
                expanded = !expanded;
                SelectedTemplate = template;
                if (expanded)
                {
                    SetExpandedTemplate(instanceId);
                }
                else
                {
                    SetExpandedTemplate(0);
                }
            }

            if (EditorUiList.DrawSelectableRow(
                    contentRect,
                    row.Primary,
                    row.Secondary,
                    _badgeContent,
                    SelectedTemplate == template,
                    true))
            {
                SelectedTemplate = template;
                if (_expandedTemplateId != instanceId)
                {
                    SetExpandedTemplate(0);
                }
            }

        }

        private bool DrawExpandedDetails(
            LocalNotificationTemplate template,
            IReadOnlyDictionary<int, string> validationById,
            bool editorBusy)
        {
            int instanceId = template.GetInstanceID();
            validationById.TryGetValue(instanceId, out string error);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorUiLayout.DrawSectionHeader("Notification Details");
                    if (EditorUiLayout.CompactButton("Ping", 0f))
                    {
                        SelectedTemplate = template;
                        Selection.activeObject = template;
                        EditorGUIUtility.PingObject(template);
                    }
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
                    DrawDelivery(serialized, instanceId);
                }

                bool changed = serialized.ApplyModifiedProperties();
                if (changed)
                {
                    EditorUtility.SetDirty(template);
                    _rowById[instanceId] = BuildRowSnapshot(template);
                    _templateVersion++;
                    _searchFilter.Invalidate();
                    GUI.changed = true;
                }

                if (!string.IsNullOrEmpty(error))
                {
                    EditorGUILayout.HelpBox(error, MessageType.Error);
                }

                return changed;
            }
        }

        private LocalNotificationTemplate FindExpandedTemplate(
            LocalNotificationTemplate[] templates)
        {
            if (_expandedTemplateId == 0)
            {
                return null;
            }

            for (int index = 0; index < templates.Length; index++)
            {
                LocalNotificationTemplate template = templates[index];
                if (template != null &&
                    template.GetInstanceID() == _expandedTemplateId)
                {
                    return template;
                }
            }

            SetExpandedTemplate(0);
            return null;
        }

        private void SetExpandedTemplate(int instanceId)
        {
            if (_expandedTemplateId == instanceId)
            {
                return;
            }

            _expandedTemplateId = instanceId;
            _editingNewGroup.Clear();
        }

        internal static void DrawContent(SerializedObject serialized)
        {
            EditorGUILayout.LabelField("Content", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(
                serialized.FindProperty("notificationId"),
                NotificationIdContent);
            EditorGUILayout.PropertyField(
                serialized.FindProperty("defaultTitle"),
                DefaultTitleContent);
            EditorGUILayout.PropertyField(
                serialized.FindProperty("defaultBody"),
                DefaultBodyContent);
        }

        internal static void DrawSchedule(SerializedObject serialized)
        {
            EditorGUILayout.Space(3f);
            EditorGUILayout.LabelField("Schedule", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(
                serialized.FindProperty("defaultSchedule"),
                DefaultScheduleContent);
        }

        private void DrawDelivery(
            SerializedObject serialized,
            int instanceId)
        {
            EditorGUILayout.Space(3f);
            EditorGUILayout.LabelField("Delivery", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serialized.FindProperty("badge"));
            EditorGUILayout.PropertyField(
                serialized.FindProperty("showInForeground"));
            DrawGroup(
                serialized.FindProperty("group"),
                instanceId);
        }

        private void DrawGroup(
            SerializedProperty group,
            int instanceId)
        {
            string current = group.stringValue ?? string.Empty;
            bool editingNew = _editingNewGroup.Contains(instanceId);
            int existingIndex = Array.IndexOf(_groupKeysSource, current);
            int optionCount = _groupOptions.Length;

            int selected = string.IsNullOrEmpty(current) && !editingNew
                ? 0
                : existingIndex >= 0 && !editingNew
                    ? existingIndex + 1
                    : optionCount - 1;
            int next = EditorGUILayout.Popup(
                GroupContent,
                selected,
                _groupOptions);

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
                    group.stringValue = _groupKeysSource[next - 1];
                    _editingNewGroup.Remove(instanceId);
                }
            }

            if (_editingNewGroup.Contains(instanceId) ||
                (!string.IsNullOrEmpty(current) && existingIndex < 0))
            {
                group.stringValue = EditorGUILayout.TextField(
                    GroupKeyContent,
                    group.stringValue ?? string.Empty);
            }
        }

        private static RowSnapshot BuildRowSnapshot(
            LocalNotificationTemplate template)
        {
            string scheduleSummary;
            try
            {
                scheduleSummary = template.DefaultSchedule.GetSummary();
            }
            catch (Exception)
            {
                scheduleSummary = "Invalid schedule";
            }

            string notificationId =
                string.IsNullOrWhiteSpace(template.NotificationId)
                    ? "Missing ID"
                    : template.NotificationId;
            string secondary = string.IsNullOrWhiteSpace(scheduleSummary)
                ? notificationId
                : notificationId + " · " + scheduleSummary;
            return new RowSnapshot(
                new GUIContent(
                    template.name,
                    AssetDatabase.GetAssetPath(template)),
                new GUIContent(secondary, secondary));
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

        private void EnsureGroupOptions(string[] groupKeys)
        {
            string[] resolved = groupKeys ?? Array.Empty<string>();
            if (ReferenceEquals(_groupKeysSource, resolved))
            {
                return;
            }

            _groupKeysSource = resolved;
            _groupOptions = new string[resolved.Length + 2];
            _groupOptions[0] = "None";
            Array.Copy(resolved, 0, _groupOptions, 1, resolved.Length);
            _groupOptions[_groupOptions.Length - 1] = "New Group…";
        }

        private sealed class RowSnapshot
        {
            public RowSnapshot(GUIContent primary, GUIContent secondary)
            {
                Primary = primary;
                Secondary = secondary;
            }

            public GUIContent Primary { get; }
            public GUIContent Secondary { get; }
        }
    }
}
