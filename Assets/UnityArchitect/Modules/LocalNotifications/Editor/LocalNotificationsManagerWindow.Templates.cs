using System;
using System.Collections.Generic;
using System.IO;
using Unity.Notifications;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    public sealed partial class LocalNotificationsManagerWindow : EditorWindow
    {
        private void DrawNotifications()
        {
            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
                {
                    GUILayout.Label(_templateCountContent);
                    GUILayout.FlexibleSpace();
                    DrawCreateTemplateButton();
                    DrawRefreshButton();
                }

                using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
                {
                    DrawTemplateSearch();
                    DrawPingTemplateButton();
                }
            }
            else
            {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(_templateCountContent, TemplateLabelOptions);
                DrawTemplateSearch();
                DrawCreateTemplateButton();
                DrawPingTemplateButton();
                DrawRefreshButton();
            }
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("Notification Authoring");
                EditorGUILayout.LabelField("Create", "Daily, Delayed, Scheduled, or Runtime");
                EditorGUILayout.LabelField("Runtime Loading", "Direct references only (no catalog scan)");
            }

            bool templateChanged = _notificationListGUI.Draw(
                _templates,
                _templateSearch,
                _groupKeys,
                _templateValidationById,
                IsEditorBusy());
            SynchronizeSelectedTemplate();
            if (templateChanged)
            {
                RefreshTemplateValidation();
                Repaint();
            }

            DrawTemplateValidation();
        }

        private void DrawTemplateSearch()
        {
            _toolbarSearchStyle ??=
                GUI.skin.FindStyle("ToolbarSearchTextField") ??
                EditorStyles.toolbarTextField;
            _templateSearch = GUILayout.TextField(_templateSearch ?? string.Empty, _toolbarSearchStyle);
        }

        private void DrawCreateTemplateButton()
        {
            using (new EditorGUI.DisabledScope(IsEditorBusy()))
            {
                if (EditorUiLayout.ToolbarButton(
                        "Add",
                        EditorUiMetrics.CompactActionWidth,
                        "Create a notification template."))
                {
                    CreateTemplate();
                }
            }
        }

        private void DrawPingTemplateButton()
        {
            using (new EditorGUI.DisabledScope(_notificationListGUI.SelectedTemplate == null))
            {
                if (EditorUiLayout.ToolbarButton(
                        "Ping",
                        EditorUiMetrics.CompactActionWidth,
                        "Reveal the selected notification template."))
                {
                    LocalNotificationTemplate selected =
                        _notificationListGUI.SelectedTemplate;
                    Selection.activeObject = selected;
                    EditorGUIUtility.PingObject(selected);
                }
            }
        }

        private void DrawTemplateValidation()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Notification Validation");

            if (_templateValidationMessages.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "All discovered notification templates have valid, unique " +
                    "logical IDs.",
                    MessageType.Info);
                return;
            }

            for (int index = 0;
                 index < _templateValidationMessages.Count;
                 index++)
            {
                EditorGUILayout.HelpBox(_templateValidationMessages[index], MessageType.Error);
            }
        }

        private void SelectTemplate(LocalNotificationTemplate template)
        {
            _selectedTemplate = template;
            _notificationListGUI.Select(template);
            RefreshTemplateValidation();
            Repaint();
        }

        private void SynchronizeSelectedTemplate()
        {
            _selectedTemplate = _notificationListGUI.SelectedTemplate;
        }

        private void CreateTemplate()
        {
            LocalNotificationTemplateAssetUtility.ShowCreateMenu(
                _selectedTemplate != null
                    ? _selectedTemplate
                    : _configuration,
                template =>
                {
                    RefreshNow();
                    SelectTemplate(template);
                    _notificationListGUI.Select(template, true);
                    Selection.activeObject = template;
                });
        }

        private void RefreshTemplateValidation()
        {
            _templateValidationMessages.Clear();
            _templateValidationById.Clear();
            var ownersById = new Dictionary<
                string,
                LocalNotificationTemplate>(StringComparer.Ordinal);
            var groups = new SortedSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < _templates.Length; index++)
            {
                LocalNotificationTemplate template = _templates[index];
                string path = AssetDatabase.GetAssetPath(template);
                if (!string.IsNullOrWhiteSpace(template.Group))
                {
                    groups.Add(template.Group.Trim());
                }

                try
                {
                    template.Validate();
                }
                catch (Exception exception)
                {
                    string message = $"{path}: {exception.Message}";
                    _templateValidationMessages.Add(message);
                    _templateValidationById[template.GetInstanceID()] =
                        exception.Message;
                    continue;
                }

                string id = template.NotificationId;
                if (ownersById.TryGetValue(id, out LocalNotificationTemplate owner))
                {
                    string message =
                        $"Duplicate notification ID '{id}' in " +
                        $"'{AssetDatabase.GetAssetPath(owner)}' and '{path}'. " +
                        "Reference one shared template or assign a unique ID.";
                    _templateValidationMessages.Add(message);
                    _templateValidationById[template.GetInstanceID()] =
                        $"Duplicate notification ID '{id}'.";
                    _templateValidationById[owner.GetInstanceID()] =
                        $"Duplicate notification ID '{id}'.";
                }
                else
                {
                    ownersById.Add(id, template);
                }
            }

            _groupKeys = new string[groups.Count];
            groups.CopyTo(_groupKeys);
        }

        private bool MatchesTemplateSearch(LocalNotificationTemplate template)
        {
            if (template == null ||
                string.IsNullOrWhiteSpace(_templateSearch))
            {
                return template != null;
            }

            string search = _templateSearch.Trim();
            return template.name.IndexOf(
                       search,
                       StringComparison.OrdinalIgnoreCase) >= 0 ||
                   template.NotificationId.IndexOf(
                       search,
                       StringComparison.OrdinalIgnoreCase) >= 0 ||
                   template.DefaultTitle.IndexOf(
                       search,
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
