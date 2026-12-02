using System;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    public sealed partial class LocalizationManagerWindow : EditorWindow
    {
        private void DrawFontsTab()
        {
            _fontScroll = EditorGUILayout.BeginScrollView(_fontScroll);
            EditorGUILayout.HelpBox(
                "Check every real localized string against the project's TMP primary and fallback fonts. Font " +
                "files remain owned by the consuming game; Localization never downloads or bundles a font.",
                MessageType.Info);

            DrawCoverageProfile();

            if (_fontProfile == null)
            {
                EditorGUILayout.HelpBox("Create or select one profile for this LocalizationConfig.", MessageType.Info);
            }
            else
            {
                DrawFontProfile();
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawCoverageProfile()
        {
            EditorUiLayout.DrawSectionHeader("Coverage Profile");

            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    DrawCoverageProfileSelection(true);
                }
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    DrawCoverageProfileSelection(false);
                }
            }
        }

        private void DrawFontProfile()
        {
            if (_fontProfile.LocalizationConfig != _config)
            {
                EditorGUILayout.HelpBox("The selected profile belongs to a different LocalizationConfig.", MessageType.Error);
            }

            DrawFontProfileProperties();
            DrawFontChainSummary();
            DrawFontDefaultActions();
            DrawCheckAllLanguages();
            DrawFontExportActions();

            if (!string.IsNullOrEmpty(_fontPopulationStatus))
            {
                EditorGUILayout.HelpBox(_fontPopulationStatus, MessageType.Info);
            }

            DrawFontCoverageReport();
        }

        private void DrawFontProfileProperties()
        {
            SerializedObject profileObject = GetFontProfileObject();
            profileObject.Update();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(profileObject.FindProperty("primaryFont"), PrimaryFontContent);
            EditorGUILayout.PropertyField(profileObject.FindProperty("fallbackFonts"), FallbackFontsContent, true);
            EditorGUILayout.PropertyField(profileObject.FindProperty("dynamicSourceFont"), DynamicSourceFontContent);
            EditorGUILayout.PropertyField(
                profileObject.FindProperty("extraRuntimeCharacters"),
                ExtraRuntimeCharactersContent);
            EditorGUILayout.PropertyField(profileObject.FindProperty("validateOnBuild"), ValidateOnBuildContent);

            if (EditorGUI.EndChangeCheck() && profileObject.ApplyModifiedProperties())
            {
                _fontReport = null;
                _fontPopulationStatus = string.Empty;
            }
        }

        private void DrawFontDefaultActions()
        {
            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                DrawUseTmpDefaultAction(true);
                DrawApplyFallbacksAction(true);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawUseTmpDefaultAction(false);
                DrawApplyFallbacksAction(false);
            }
        }

        private void DrawCheckAllLanguages()
        {
            using (new EditorGUI.DisabledScope(_fontProfile.PrimaryFont == null))
            {
                if (EditorUiLayout.PrimaryButton("Check All Languages"))
                {
                    ExecuteFontAction(CheckAllLanguages);
                }
            }
        }

        private void CheckAllLanguages()
        {
            LocalizationFontPopulationResult population = LocalizationFontCoverageUtility.PopulateDynamicFonts(_fontProfile);
            _fontReport = LocalizationFontCoverageUtility.Analyze(_fontProfile);
            _fontPopulationStatus = BuildFontPopulationStatus(population);
            _status = _fontReport.IsReady ? "Font coverage is ready." : "Font coverage needs attention.";
        }

        private void DrawFontExportActions()
        {
            if (EditorGUIUtility.currentViewWidth < 480f)
            {
                DrawExportCharacterSetAction(true);
                DrawCreateDynamicFontAction(true);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawExportCharacterSetAction(false);
                DrawCreateDynamicFontAction(false);
            }
        }

        private void DrawCoverageProfileSelection(bool expand)
        {
            LocalizationFontCoverageProfile selected =
                (LocalizationFontCoverageProfile)EditorGUILayout.ObjectField(
                    "Coverage Profile",
                    _fontProfile,
                    typeof(LocalizationFontCoverageProfile),
                    false);
            if (selected != _fontProfile)
            {
                SetFontProfile(selected);
                _fontReport = null;
                _fontPopulationStatus = string.Empty;
            }

            bool clicked = expand
                ? GUILayout.Button("Create Profile", FullWidthActionOptions)
                : EditorUiLayout.CompactButton("Create", 68f);
            if (clicked)
            {
                CreateFontProfile();
            }
        }

        private SerializedObject GetFontProfileObject()
        {
            if (_fontProfile == null)
            {
                _fontProfileObject = null;
                return null;
            }

            if (_fontProfileObject == null ||
                _fontProfileObject.targetObject != _fontProfile)
            {
                _fontProfileObject?.Dispose();
                _fontProfileObject = new SerializedObject(_fontProfile);
            }
            return _fontProfileObject;
        }

        private void SetFontProfile(LocalizationFontCoverageProfile profile)
        {
            _fontProfileObject?.Dispose();
            _fontProfileObject = null;
            _fontProfile = profile;
            if (_fontProfile != null)
            {
                _fontProfileObject = new SerializedObject(_fontProfile);
            }
        }

        private void DrawUseTmpDefaultAction(bool expand)
        {
            using (new EditorGUI.DisabledScope(TMP_Settings.instance == null || TMP_Settings.defaultFontAsset == null))
            {
                bool clicked = expand
                    ? GUILayout.Button(UseTmpDefaultActionContent, FullWidthActionOptions)
                    : EditorUiLayout.CompactButton(UseTmpDefaultActionContent, 96f);
                if (clicked)
                {
                    using (SerializedObject profileObject =
                           new SerializedObject(_fontProfile))
                    {
                        profileObject.Update();
                        profileObject.FindProperty("primaryFont")
                            .objectReferenceValue = TMP_Settings.defaultFontAsset;
                        profileObject.ApplyModifiedProperties();
                    }
                    _fontReport = null;
                }
            }
        }

        private void DrawApplyFallbacksAction(bool expand)
        {
            using (new EditorGUI.DisabledScope(_fontProfile.PrimaryFont == null))
            {
                bool clicked = expand
                    ? GUILayout.Button(ApplyFallbacksActionContent, FullWidthActionOptions)
                    : EditorUiLayout.CompactButton(ApplyFallbacksActionContent, 96f);
                if (clicked)
                {
                    ExecuteFontAction(
                        () =>
                        {
                            LocalizationFontCoverageUtility.ApplyFallbacks(_fontProfile);
                            _fontReport =
                                LocalizationFontCoverageUtility.Analyze(_fontProfile);
                            _status = "TMP fallback chain applied.";
                        });
                }
            }
        }

        private void DrawExportCharacterSetAction(bool expand)
        {
            using (new EditorGUI.DisabledScope(_fontProfile.LocalizationConfig == null))
            {
                bool clicked = expand
                    ? GUILayout.Button(ExportCharacterSetActionContent, FullWidthActionOptions)
                    : EditorUiLayout.CompactButton(ExportCharacterSetActionContent, 96f);
                if (clicked)
                {
                    ExportFontCharacterSet();
                }
            }
        }

        private void DrawCreateDynamicFontAction(bool expand)
        {
            using (new EditorGUI.DisabledScope(_fontProfile.DynamicSourceFont == null))
            {
                bool clicked = expand
                    ? GUILayout.Button(CreateDynamicFontActionContent, FullWidthActionOptions)
                    : EditorUiLayout.CompactButton(CreateDynamicFontActionContent, 96f);
                if (clicked)
                {
                    CreateDynamicFontAsset();
                }
            }
        }

        private void CreateFontProfile()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Localization Font Coverage Profile",
                "LocalizationFontCoverageProfile",
                "asset",
                "Choose where to save the Editor-only font coverage profile.");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            ExecuteFontAction(
                () =>
                {
                    LocalizationFontCoverageProfile profile =
                        CreateInstance<LocalizationFontCoverageProfile>();
                    AssetDatabase.CreateAsset(profile, path);
                    using (SerializedObject profileObject =
                           new SerializedObject(profile))
                    {
                        profileObject.FindProperty("localizationConfig")
                            .objectReferenceValue = _config;
                        if (TMP_Settings.instance != null)
                        {
                            profileObject.FindProperty("primaryFont")
                                .objectReferenceValue =
                                TMP_Settings.defaultFontAsset;
                        }
                        profileObject.ApplyModifiedPropertiesWithoutUndo();
                    }
                    AssetDatabase.SaveAssets();
                    SetFontProfile(profile);
                    _fontReport = null;
                    _fontPopulationStatus = string.Empty;
                    Selection.activeObject = profile;
                    _status = $"Created {path}";
                });
        }

        private void CreateDynamicFontAsset()
        {
            string sourceName = _fontProfile.DynamicSourceFont != null
                ? _fontProfile.DynamicSourceFont.name
                : "Localization";
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Dynamic TMP Font Asset",
                sourceName + " SDF Dynamic",
                "asset",
                "Choose where to save the development font asset.");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            ExecuteFontAction(
                () =>
                {
                    TMP_FontAsset created =
                        LocalizationFontCoverageUtility
                            .CreateDynamicFontAsset(_fontProfile, path);
                    using (SerializedObject profileObject =
                           new SerializedObject(_fontProfile))
                    {
                        SerializedProperty fallbacks =
                            profileObject.FindProperty("fallbackFonts");
                        bool exists = false;
                        for (int index = 0;
                             index < fallbacks.arraySize;
                             index++)
                        {
                            if (fallbacks.GetArrayElementAtIndex(index)
                                    .objectReferenceValue == created)
                            {
                                exists = true;
                                break;
                            }
                        }
                        if (!exists)
                        {
                            int index = fallbacks.arraySize;
                            fallbacks.InsertArrayElementAtIndex(index);
                            fallbacks.GetArrayElementAtIndex(index)
                                .objectReferenceValue = created;
                            profileObject.ApplyModifiedProperties();
                        }
                    }
                    _fontReport = null;
                    _fontPopulationStatus = string.Empty;
                    Selection.activeObject = created;
                    _status = $"Created {path} and added it to the profile.";
                });
        }

        private void ExportFontCharacterSet()
        {
            string path = EditorUtility.SaveFilePanel(
                "Export Localization Character Set",
                Application.dataPath,
                "LocalizationCharacterSet",
                "txt");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            ExecuteFontAction(
                () =>
                {
                    File.WriteAllText(
                        path,
                        LocalizationFontCoverageUtility.BuildCharacterSet(_fontProfile),
                        new UTF8Encoding(false));
                    _status = $"Exported character set to {path}";
                });
        }

        private void DrawFontCoverageReport()
        {
            EnsureFontCoverageRows();
            if (_fontReport == null)
            {
                return;
            }

            EditorGUILayout.Space(5f);
            if (!_fontReport.FallbacksApplied)
            {
                EditorGUILayout.HelpBox(
                    "The profile fallback list has not been fully applied " +
                    "to the primary TMP font. Coverage below describes the " +
                    "planned chain, not the current runtime chain.",
                    MessageType.Warning);
            }

            EditorUiLayout.DrawSectionHeader("Language Coverage");
            for (int index = 0; index < _fontCoverageRows.Count; index++)
            {
                FontCoverageRowSnapshot row = _fontCoverageRows[index];
                if (EditorUiList.SelectableRow(
                        row.Primary,
                        row.Secondary,
                        row.Badge,
                        index == _selectedFontCoverageIndex))
                {
                    _selectedFontCoverageIndex = index;
                }
            }

            if (_selectedFontCoverageIndex < 0 ||
                _selectedFontCoverageIndex >= _fontCoverageRows.Count)
            {
                return;
            }

            FontCoverageRowSnapshot selected =
                _fontCoverageRows[_selectedFontCoverageIndex];
            if (selected.IsReady)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("Missing Glyph Details");
                EditorGUILayout.SelectableLabel(
                    selected.MissingCodePoints.text,
                    EditorStyles.wordWrappedMiniLabel,
                    ReportDetailOptions);
                if (!string.IsNullOrEmpty(selected.AffectedKeys.text))
                {
                    EditorGUILayout.LabelField(selected.AffectedKeys, EditorStyles.wordWrappedMiniLabel);
                }
                EditorGUILayout.LabelField(selected.Guidance, EditorStyles.wordWrappedMiniLabel);
            }
        }

        private void EnsureFontCoverageRows()
        {
            if (ReferenceEquals(_cachedFontReport, _fontReport))
            {
                return;
            }

            _cachedFontReport = _fontReport;
            _fontCoverageRows.Clear();
            _selectedFontCoverageIndex = -1;
            if (_fontReport == null)
            {
                return;
            }

            bool hasDynamicFonts =
                LocalizationFontCoverageUtility.HasDynamicFonts(_fontProfile);
            for (int index = 0;
                 index < _fontReport.Locales.Count;
                 index++)
            {
                LocalizationFontCoverageLocaleResult locale =
                    _fontReport.Locales[index];
                _fontCoverageRows.Add(new FontCoverageRowSnapshot( locale, hasDynamicFonts));
            }

            if (_fontCoverageRows.Count > 0)
            {
                _selectedFontCoverageIndex = 0;
            }
        }

        private void DrawFontChainSummary()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Configured Font Chain", EditorStyles.boldLabel);
                DrawFontModeRow("Primary", _fontProfile.PrimaryFont);
                for (int index = 0;
                     index < _fontProfile.FallbackFonts.Count;
                     index++)
                {
                    DrawFontModeRow(
                        $"Fallback {index + 1}",
                        _fontProfile.FallbackFonts[index]);
                }
            }
        }

        private static void DrawFontModeRow(string role, TMP_FontAsset font)
        {
            string name = font != null ? font.name : "None";
            string mode =
                LocalizationFontCoverageUtility.GetPopulationMode(font);
            EditorGUILayout.LabelField(
                role,
                $"{name} · {mode}",
                EditorStyles.miniLabel);
        }

        private static string BuildFontPopulationStatus(LocalizationFontPopulationResult result)
        {
            if (result.AddedGlyphCount > 0)
            {
                return
                    $"Checked {result.UniqueCharacterCount} unique " +
                    $"characters and added {result.AddedGlyphCount} glyphs " +
                    "to Dynamic font assets: " +
                    string.Join(", ", result.ChangedFontNames) + ".";
            }

            return
                $"Checked {result.UniqueCharacterCount} unique characters. " +
                "No duplicate glyphs were added; Dynamic fonts were already " +
                "up to date or the configured chain is Static.";
        }

        private void ExecuteFontAction(Action action)
        {
            try
            {
                action();
                Repaint();
            }
            catch (Exception exception)
            {
                _status = exception.Message;
                Debug.LogException(exception);
            }
        }

        private sealed class FontCoverageRowSnapshot
        {
            public FontCoverageRowSnapshot(LocalizationFontCoverageLocaleResult locale, bool hasDynamicFonts)
            {
                IsReady = locale.IsReady;
                string missingSummary = IsReady
                    ? "All required glyphs are available."
                    : $"{locale.MissingCodePoints.Count} glyphs are missing.";
                Primary = new GUIContent(locale.Locale, missingSummary);
                Secondary = new GUIContent(
                    $"{locale.CharacterCount} characters",
                    missingSummary);
                Badge = new GUIContent(IsReady ? "Ready" : "Missing", missingSummary);
                MissingCodePoints = new GUIContent(
                    IsReady
                        ? string.Empty
                        : LocalizationFontCoverageUtility.FormatCodePoints(
                            locale.MissingCodePoints,
                            20));
                AffectedKeys = new GUIContent(
                    locale.AffectedKeys.Count == 0
                        ? string.Empty
                        : "Affected keys: " +
                          string.Join(", ", locale.AffectedKeys));
                Guidance = new GUIContent(
                    hasDynamicFonts
                        ? "Dynamic fonts could not source the remaining " +
                          "glyphs. Verify that the source font supports " +
                          "these Unicode values."
                        : "The configured chain is Static. Regenerate a " +
                          "static atlas from the exported character set, " +
                          "or add a Dynamic font.");
            }

            public bool IsReady { get; }
            public GUIContent Primary { get; }
            public GUIContent Secondary { get; }
            public GUIContent Badge { get; }
            public GUIContent MissingCodePoints { get; }
            public GUIContent AffectedKeys { get; }
            public GUIContent Guidance { get; }
        }
    }
}
