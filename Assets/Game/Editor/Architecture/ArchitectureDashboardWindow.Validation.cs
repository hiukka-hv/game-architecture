using System;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Audio.Editor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Scene.Editor;
using UnityArchitect.Platforms.Unity.Save.Editor;

namespace Game.Editor
{
    public sealed partial class ArchitectureDashboardWindow
    {
        private void DrawValidation()
        {
            DrawSection("Project Validation");
            DrawValidationToolbar();

            _onlyValidationIssues = EditorGUILayout.ToggleLeft(
                "Show issues only",
                _onlyValidationIssues);

            EditorGUILayout.Space(8f);

            if (_results.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Run validation to check ScriptableObject configs, scene build settings, and assembly references.",
                    MessageType.None);
                return;
            }

            for (int index = 0; index < _results.Count; index++)
            {
                ArchitectureValidationResult result = _results[index];
                if (_onlyValidationIssues && result.Success)
                {
                    continue;
                }

                DrawValidationResult(result);
            }
        }

        private void DrawValidationToolbar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton("Validate", 72f, "Validate the project architecture."))
                {
                    ValidateProject();
                }

                if (EditorUiLayout.CompactButton("Export", 72f, "Export the architecture manifest."))
                {
                    ExportManifest();
                }

                if (EditorUiLayout.CompactButton("Clear", 72f, "Clear validation results."))
                {
                    _results.Clear();
                }

                GUI.enabled = _results.Count > 0;
                if (EditorUiLayout.CompactButton("Copy", 72f, "Copy the validation report."))
                {
                    CopyValidationReport();
                }
                GUI.enabled = true;
            }
        }

        private static void DrawValidationResult(ArchitectureValidationResult result)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    result.Title,
                    result.Success
                        ? EditorStyles.boldLabel
                        : EditorStyles.whiteBoldLabel);
                EditorGUILayout.LabelField(result.Message, EditorStyles.wordWrappedLabel);

                if (!string.IsNullOrEmpty(result.AssetPath) &&
                    EditorUiLayout.CompactButton("Select Asset", 96f))
                {
                    Selection.activeObject =
                        AssetDatabase.LoadMainAssetAtPath(result.AssetPath);
                }
            }
        }

        private void ValidateProject()
        {
            _results.Clear();
            _results.AddRange(
                ArchitectureProjectAnalyzer.ValidateProject());
        }

        private void CopyValidationReport()
        {
            StringBuilder builder = new StringBuilder(1024);
            builder.AppendLine("Unity Architect Validation");
            builder.AppendLine(DateTime.Now.ToString("O"));

            for (int index = 0; index < _results.Count; index++)
            {
                ArchitectureValidationResult result = _results[index];
                builder.Append(result.Success ? "[OK] " : "[ISSUE] ");
                builder.Append(result.Title);
                builder.Append(": ");
                builder.AppendLine(result.Message);

                if (!string.IsNullOrEmpty(result.AssetPath))
                {
                    builder.AppendLine("  " + result.AssetPath);
                }
            }

            EditorGUIUtility.systemCopyBuffer = builder.ToString();
            ShowNotification(new GUIContent("Validation report copied"));
        }

        private static void DrawSearchField(
            ref string value,
            string placeholder)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                value = EditorGUILayout.TextField(
                    GUIContent.none,
                    value ?? string.Empty,
                    EditorStyles.toolbarSearchField,
                    GUILayout.Height(EditorUiMetrics.ToolbarHeight));

                if (string.IsNullOrEmpty(value))
                {
                    Rect rect = GUILayoutUtility.GetLastRect();
                    rect.x += 18f;
                    EditorGUI.LabelField(
                        rect,
                        placeholder,
                        EditorStyles.miniLabel);
                }

                if (GUILayout.Button(
                        "Clear",
                        EditorStyles.toolbarButton,
                        GUILayout.Width(52f),
                        GUILayout.Height(EditorUiMetrics.ToolbarHeight)))
                {
                    value = string.Empty;
                    GUI.FocusControl(null);
                }
            }

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
        }

        private static bool MatchesSearch(
            string query,
            params string[] values)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                return true;
            }

            string trimmed = query.Trim();
            for (int index = 0; index < values.Length; index++)
            {
                if (!string.IsNullOrEmpty(values[index]) &&
                    values[index].IndexOf(
                        trimmed,
                        StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
