using System;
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
        private void DrawToolsTab()
        {
            _toolsScroll = EditorGUILayout.BeginScrollView(_toolsScroll);
            DrawTranslationSettings();
            DrawCsvTools();
            EditorGUILayout.EndScrollView();
        }

        private void DrawTranslationSettings()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawTranslationHeader();
                EditorGUILayout.LabelField(
                    "Only missing or empty values are translated. Results remain a preview until applied.",
                    EditorStyles.wordWrappedMiniLabel);

                if (_localeNames.Length == 0)
                {
                    EditorGUILayout.HelpBox(
                        "Add at least one language before configuring translation.",
                        MessageType.Warning);
                    return;
                }

                DrawTranslationSourceRow();
                _showGoogleCredentials = EditorGUILayout.Foldout(_showGoogleCredentials, "Credentials", true);

                if (_showGoogleCredentials)
                {
                    DrawCredentials();
                }
            }
        }

        private void DrawTranslationHeader()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Google Cloud Translation", EditorUiStyles.SectionTitle);
                GUILayout.FlexibleSpace();
                EditorGUILayout.LabelField(GetCredentialStatus(), EditorStyles.miniLabel, GUILayout.Width(138f));

                if (EditorUiLayout.CompactButton("Setup", 52f))
                {
                    Application.OpenURL(GoogleCloudTranslationSetupUrl);
                }
            }
        }

        private void DrawTranslationSourceRow()
        {
            int sourceIndex = Mathf.Max(0, FindLocaleIndex(_translationSource));

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                sourceIndex = EditorGUILayout.Popup("Source Language", sourceIndex, _localeNames);

                if (EditorGUI.EndChangeCheck())
                {
                    CancelActiveTranslation("Source language changed.");
                    _translationSource = _localeNames[sourceIndex];
                    RebuildLocaleValueRows();
                    RefreshTranslationEstimate();
                }

                EditorGUILayout.LabelField(_translationEstimateContent, EditorStyles.miniLabel, TranslationEstimateOptions);
            }
        }

        private void DrawCredentials()
        {
            using (new EditorGUI.IndentLevelScope())
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    string nextKey = EditorGUILayout.PasswordField("Session API Key", _sessionApiKey ?? string.Empty);

                    if (!string.Equals(nextKey, _sessionApiKey, StringComparison.Ordinal))
                    {
                        CancelActiveTranslation("Translation credentials changed.");
                        _sessionApiKey = nextKey;
                        SessionState.SetString(ApiKeySessionKey, _sessionApiKey);
                    }

                    using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(_sessionApiKey)))
                    {
                        if (EditorUiLayout.CompactButton("Clear", 52f))
                        {
                            CancelActiveTranslation("Translation credentials changed.");
                            _sessionApiKey = string.Empty;
                            SessionState.EraseString(ApiKeySessionKey);
                        }
                    }
                }

                EditorGUILayout.LabelField(
                    EnvironmentApiKeyLabelContent,
                    _environmentApiKeyStatusContent,
                    EditorStyles.miniLabel);
            }
        }

        private void DrawCsvTools()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("CSV");
                _csvPolicy = (LocalizationCsvImportPolicy)EditorGUILayout.EnumPopup("Import Policy", _csvPolicy);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (EditorUiLayout.CompactButton(
                            "Export",
                            EditorUiMetrics.StandardActionWidth,
                            "Export localization data as CSV."))
                    {
                        ExportCsv();
                    }

                    if (EditorUiLayout.CompactButton(
                            "Preview",
                            EditorUiMetrics.StandardActionWidth,
                            "Preview a CSV import before applying it."))
                    {
                        PreviewCsvImport();
                    }
                }

                DrawCsvPreview();
            }
        }

        private string GetCredentialStatus()
        {
            if (!string.IsNullOrEmpty(_sessionApiKey))
            {
                return "Ready · Session";
            }

            return !string.IsNullOrEmpty(_environmentApiKey)
                ? "Ready · Environment"
                : "Not configured";
        }
    }
}
