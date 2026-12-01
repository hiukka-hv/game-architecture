using System;
using System.IO;
using Game.Settings;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Quality;
using UnityArchitect.Platforms.Unity.Save.Editor;

namespace Game.Editor
{
    public sealed class SettingsManagerWindow : EditorWindow
    {
        [SerializeField]
        private GameSettingsDefaults defaults;
        [SerializeField]
        private LocalizationConfig localization;
        [SerializeField]
        private QualityConfig quality;
        [SerializeField]
        private bool selectionInitialized;
        private SettingsEditorUtility.SelectionSnapshot _snapshot;
        private SerializedObject _serializedDefaults;
        private Vector2 _scrollPosition;
        private string _status = "Ready";

        [MenuItem("Tools/Unity Architect/Settings/Settings Manager")]
        public static void Open()
        {
            Open(null);
        }

        internal static void Open(GameSettingsDefaults defaults)
        {
            SettingsManagerWindow window =
                GetWindow<SettingsManagerWindow>();
            window.titleContent = new GUIContent("Settings Manager");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
            if (defaults != null && window.defaults != defaults)
            {
                window.defaults = defaults;
                window.RecreateSerializedObject();
            }
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Settings Manager");
            minSize = EditorUiMetrics.DefaultManagerMinSize;
            if (!selectionInitialized)
            {
                defaults = SettingsEditorUtility.FindDefaults();
                localization = SettingsEditorUtility.FindLocalization();
                quality = SettingsEditorUtility.FindQuality();
                selectionInitialized = true;
            }
            _snapshot = new SettingsEditorUtility.SelectionSnapshot();
            _snapshot.Changed += Repaint;
            RecreateSerializedObject();
        }

        private void OnDisable()
        {
            _snapshot?.Dispose();
            _snapshot = null;
            _serializedDefaults?.Dispose();
            _serializedDefaults = null;
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorUiLayout.DrawPageHeader(
                "Game Settings Defaults",
                "This tool edits the default asset and portable presets. " +
                "Runtime values and saved values remain separate.");

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            _scrollPosition =
                EditorGUILayout.BeginScrollView(_scrollPosition);

            EditorUiLayout.DrawSectionHeader("Configuration");

            GameSettingsDefaults nextDefaults =
                (GameSettingsDefaults)EditorGUILayout.ObjectField(
                    "Defaults",
                    defaults,
                    typeof(GameSettingsDefaults),
                    false);
            if (nextDefaults != defaults)
            {
                defaults = nextDefaults;
                RecreateSerializedObject();
            }

            EditorGUI.BeginChangeCheck();
            localization =
                (LocalizationConfig)EditorGUILayout.ObjectField(
                    "Localization",
                    localization,
                    typeof(LocalizationConfig),
                    false);

            quality =
                (QualityConfig)EditorGUILayout.ObjectField(
                    "Quality",
                    quality,
                    typeof(QualityConfig),
                    false);

            if (EditorGUI.EndChangeCheck())
            {
                _snapshot.Select(defaults, localization, quality);
            }
            EditorGUILayout.HelpBox(
                "Only a unique config is selected automatically. Choose the configs " +
                "used by this application explicitly when more than one exists.", MessageType.Info);
            if (!SettingsEditorUtility.CanEdit)
            {
                EditorGUILayout.HelpBox(
                    "Settings are read-only during Play Mode, compilation and import.", MessageType.Info);
            }

            if (defaults == null || _serializedDefaults == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign a GameSettingsDefaults asset.",
                    MessageType.Warning);
                EditorGUILayout.EndScrollView();
                EditorUiLayout.DrawStatus(_status);
                return;
            }

            using (new EditorGUI.DisabledScope(!SettingsEditorUtility.CanEdit))
            {
                DrawSettingsFields();
            }
            DrawEffectiveAudio();
            DrawActions();

            EditorGUILayout.EndScrollView();
            EditorUiLayout.DrawStatus(_status);
        }

        private void DrawSettingsFields()
        {
            _serializedDefaults.Update();

            EditorUiLayout.DrawSectionHeader("Audio");
            EditorGUILayout.Slider(
                _serializedDefaults.FindProperty("masterVolume"),
                0f,
                1f,
                new GUIContent("Master Volume"));
            EditorGUILayout.Slider(
                _serializedDefaults.FindProperty("musicVolume"),
                0f,
                1f,
                new GUIContent("Music Volume"));
            EditorGUILayout.Slider(
                _serializedDefaults.FindProperty("soundVolume"),
                0f,
                1f,
                new GUIContent("Sound Volume"));

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Device, Locale, and Quality");
            EditorGUILayout.PropertyField(
                _serializedDefaults.FindProperty("vibrationEnabled"));
            DrawLanguageField(
                _serializedDefaults.FindProperty("languageCode"));
            DrawQualityField(
                _serializedDefaults.FindProperty("qualityPresetId"));

            if (SettingsEditorUtility.CanEdit && _serializedDefaults.ApplyModifiedProperties())
            {
                _snapshot.Invalidate();
            }
        }

        private void DrawQualityField(SerializedProperty property)
        {
            SettingsEditorUtility.DrawSelector(property, "Quality Preset", _snapshot.Presets,
                _snapshot.QualityError, value => SettingsEditorUtility.ValidateQuality(value, quality));
        }

        private void DrawLanguageField(SerializedProperty property)
        {
            SettingsEditorUtility.DrawSelector(property, "Language Code", _snapshot.Locales,
                _snapshot.LocaleError, value => SettingsEditorUtility.ValidateLanguage(value, localization));
        }

        private void DrawEffectiveAudio()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Effective Audio");
            try
            {
                GameSettingsData data = defaults.CreateData();
                EditorGUILayout.HelpBox(
                    $"Effective music: {data.MasterVolume * data.MusicVolume:0.00} · " +
                    $"Effective SFX: {data.MasterVolume * data.SoundVolume:0.00}",
                    MessageType.None);
            }
            catch (Exception exception)
            {
                EditorGUILayout.HelpBox(
                    exception.Message,
                    MessageType.Error);
            }
        }

        private void DrawActions()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Actions");

            float actionWidth = 0f;
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Validate",
                EditorUiStyles.CompactButton,
                EditorUiMetrics.StandardActionWidth);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Export…",
                EditorUiStyles.CompactButton,
                EditorUiMetrics.StandardActionWidth);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Import…",
                EditorUiStyles.CompactButton,
                EditorUiMetrics.StandardActionWidth);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Reset…",
                EditorUiStyles.CompactButton,
                104f);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Save Manager",
                EditorUiStyles.CompactButton,
                104f);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Validate",
                        actionWidth,
                        "Validate the settings composition."))
                {
                    ValidateComposition();
                }

                if (EditorUiLayout.CompactButton(
                        "Export…",
                        actionWidth,
                        "Export the current settings preset."))
                {
                    ExportPreset();
                }

                using (new EditorGUI.DisabledScope(!SettingsEditorUtility.CanEdit))
                {
                    if (EditorUiLayout.CompactButton(
                            "Import…", actionWidth, "Import a settings preset."))
                    {
                        ImportPreset();
                    }
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!SettingsEditorUtility.CanEdit))
                {
                    if (EditorUiLayout.CompactButton(
                            "Reset…", actionWidth, "Reset settings to the recommended values."))
                    {
                        ResetRecommended();
                    }
                }
                if (EditorUiLayout.CompactButton(
                        "Save Manager",
                        actionWidth,
                        "Open Save Manager."))
                {
                    SaveManagerWindow.Open();
                }
            }

        }

        private void ValidateComposition()
        {
            try
            {
                SettingsEditorUtility.Validate(
                    defaults,
                    localization,
                    quality);
                _status =
                    "Settings defaults, localization, and quality are valid.";
            }
            catch (Exception exception)
            {
                _status = exception.Message;
            }
        }

        private void ExportPreset()
        {
            if (!SettingsEditorUtility.CanEdit)
            {
                _status = "Preset export is read-only during Play Mode, compilation or import.";
                return;
            }

            string path = EditorUtility.SaveFilePanel(
                "Export Settings Preset",
                string.Empty,
                defaults.name,
                "json");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            if (!SettingsEditorUtility.CanEdit)
            {
                _status = "Preset export was interrupted by Play Mode, compilation or import.";
                return;
            }

            try
            {
                SettingsPreset preset = new SettingsPreset
                {
                    FormatVersion = 1,
                    Settings = defaults.CreateData()
                };
                WriteAllTextAtomically(
                    path,
                    JsonUtility.ToJson(preset, true));
                _status = "Settings preset exported.";
            }
            catch (Exception exception)
            {
                _status = "Preset export failed: " + exception.Message;
            }
        }

        private void ImportPreset()
        {
            if (!SettingsEditorUtility.CanEdit)
            {
                return;
            }
            string path = EditorUtility.OpenFilePanel(
                "Import Settings Preset",
                string.Empty,
                "json");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            if (!SettingsEditorUtility.CanEdit)
            {
                _status = "Preset import was interrupted by Play Mode, compilation or import.";
                return;
            }

            try
            {
                SettingsPreset preset =
                    JsonUtility.FromJson<SettingsPreset>(
                        File.ReadAllText(path));
                if (preset == null ||
                    preset.FormatVersion != 1 ||
                    preset.Settings == null)
                {
                    throw new InvalidDataException(
                        "Settings preset format is invalid or unsupported.");
                }

                preset.Settings.MasterVolume =
                    GameSettingsValueValidator.NormalizeVolume(
                        preset.Settings.MasterVolume);
                preset.Settings.MusicVolume =
                    GameSettingsValueValidator.NormalizeVolume(
                        preset.Settings.MusicVolume);
                preset.Settings.SoundVolume =
                    GameSettingsValueValidator.NormalizeVolume(
                        preset.Settings.SoundVolume);
                string language =
                    GameSettingsValueValidator.NormalizeLanguageCode(
                        preset.Settings.LanguageCode);
                string qualityPreset =
                    GameSettingsValueValidator.NormalizeQualityPresetId(
                        preset.Settings.QualityPresetId);
                preset.Settings.LanguageCode = language;
                preset.Settings.QualityPresetId = qualityPreset;
                SettingsEditorUtility.ValidateLanguage(
                    language,
                    localization);
                SettingsEditorUtility.ValidateQuality(
                    qualityPreset,
                    quality);

                if (!SettingsEditorUtility.CanEdit)
                {
                    throw new InvalidOperationException(
                        "Preset import was interrupted by Play Mode, compilation or import.");
                }

                SettingsEditorUtility.ApplyData(
                    defaults,
                    preset.Settings,
                    "Import Settings Preset");
                RecreateSerializedObject();
                SettingsEditorUtility.Validate(
                    defaults,
                    localization,
                    quality);
                _status = "Settings preset imported.";
            }
            catch (Exception exception)
            {
                _status = exception.Message;
            }
        }

        private void ResetRecommended()
        {
            if (!SettingsEditorUtility.CanEdit || !EditorUtility.DisplayDialog(
                    "Reset Settings Defaults",
                    "Reset volumes to 1, enable vibration, and use the " +
                    "localization default locale, and default quality preset?",
                    "Reset",
                    "Cancel"))
            {
                return;
            }

            if (!SettingsEditorUtility.CanEdit || defaults == null ||
                localization == null || quality == null)
            {
                _status = "Assign defaults, localization and quality before resetting.";
                return;
            }

            GameSettingsData data = new GameSettingsData
            {
                MasterVolume = 1f,
                MusicVolume = 1f,
                SoundVolume = 1f,
                VibrationEnabled = true,
                QualityPresetId = quality.DefaultPresetId,
                LanguageCode = localization.DefaultLocale
            };
            try
            {
                SettingsEditorUtility.ValidateLanguage(data.LanguageCode, localization);
                SettingsEditorUtility.ValidateQuality(data.QualityPresetId, quality);
                SettingsEditorUtility.ApplyData(defaults, data, "Reset Settings Defaults");
                RecreateSerializedObject();
                _status = "Settings defaults reset.";
            }
            catch (Exception exception)
            {
                _status = exception.Message;
            }
        }

        private void RecreateSerializedObject()
        {
            _serializedDefaults?.Dispose();
            _serializedDefaults = defaults == null
                ? null
                : new SerializedObject(defaults);
            _snapshot?.Select(defaults, localization, quality);
        }

        private static void WriteAllTextAtomically(
            string path,
            string content)
        {
            string temporaryPath =
                path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(temporaryPath, content);
                if (File.Exists(path))
                {
                    File.Replace(
                        temporaryPath,
                        path,
                        path + ".bak",
                        true);
                    if (File.Exists(path + ".bak"))
                    {
                        File.Delete(path + ".bak");
                    }
                }
                else
                {
                    File.Move(temporaryPath, path);
                }
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
        }

        [Serializable]
        private sealed class SettingsPreset
        {
            public int FormatVersion;
            public GameSettingsData Settings;
        }
    }
}
