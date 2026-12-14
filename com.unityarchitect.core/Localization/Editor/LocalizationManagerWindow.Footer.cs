using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    public sealed partial class LocalizationManagerWindow : EditorWindow
    {
        private void DrawFooter()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            UpdateStatusContent();
            if (EditorGUIUtility.currentViewWidth < 480f)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(_statusContent, EditorUiStyles.Status);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        DrawFooterActions();
                    }
                }
                return;
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(_statusContent, EditorUiStyles.Status);
                GUILayout.FlexibleSpace();
                DrawFooterActions();
            }
        }

        private void DrawFooterActions()
        {
            using (new EditorGUI.DisabledScope(_document == null || IsEditorBusy()))
            {
                if (EditorUiLayout.CompactButton(
                        "Validate",
                        EditorUiMetrics.StandardActionWidth,
                        "Validate the localization document."))
                {
                    Execute(
                        () =>
                        {
                            LocalizationConfigEditorUtility
                                .ValidateDocument(_document);
                            _status = "Localization document is valid.";
                        },
                        false);
                }

                using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
                {
                    if (EditorUiLayout.CompactButton(
                            "Save",
                            EditorUiMetrics.StandardActionWidth,
                            "Save localization changes."))
                    {
                        TrySaveDocument();
                    }
                }
            }
        }

        private void UpdateStatusContent()
        {
            if (string.Equals(
                    _statusContentSource,
                    _status,
                    StringComparison.Ordinal) &&
                _statusContentWasDirty == hasUnsavedChanges)
            {
                return;
            }

            _statusContentSource = _status;
            _statusContentWasDirty = hasUnsavedChanges;
            string visibleStatus = _status;
            if (!string.IsNullOrEmpty(_status) &&
                _status.StartsWith(
                    LoadedStatusPrefix,
                    StringComparison.Ordinal))
            {
                string path = _status.Substring(LoadedStatusPrefix.Length);
                string assetName = Path.GetFileNameWithoutExtension(path);
                if (!string.IsNullOrEmpty(assetName))
                {
                    visibleStatus = LoadedStatusPrefix + assetName;
                }
            }

            _statusContent.text = hasUnsavedChanges
                ? "* " + visibleStatus
                : visibleStatus;
            _statusContent.tooltip = _status;
        }

        private static void DrawIssues(IReadOnlyList<string> issues)
        {
            for (int index = 0; index < issues.Count; index++)
            {
                EditorGUILayout.HelpBox(issues[index], MessageType.Error);
            }
        }
    }
}
