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
        private GameSettingsDefaults _defaults;
        private LocalizationConfig _localization;
        private QualityConfig _quality;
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
            window._defaults = defaults != null
                ? defaults
                : SettingsEditorUtility.FindDefaults();
            window._localization =
                SettingsEditorUtility.FindLocalization();
            window._quality = SettingsEditorUtility.FindQuality();
            window.RecreateSerializedObject();
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Settings Manager");
            minSize = EditorUiMetrics.DefaultManagerMinSize;
            _defaults = _defaults != null
                ? _defaults
                : SettingsEditorUtility.FindDefaults();
            _localization = _localization != null
                ? _localization
                : SettingsEditorUtility.FindLocalization();
            _quality = _quality != null
                ? _quality
                : SettingsEditorUtility.FindQuality();
            RecreateSerializedObject();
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
                    _defaults,
                    typeof(GameSettingsDefaults),
                    false);
            if (nextDefaults != _defaults)
            {
                _defaults = nextDefaults;
                RecreateSerializedObject();
            }

            _localization =
                (LocalizationConfig)EditorGUILayout.ObjectField(
                    "Localization",
                    _localization,
                    typeof(LocalizationConfig),
                    false);

            _quality =
                (QualityConfig)EditorGUILayout.ObjectField(
                    "Quality",
                    _quality,
                    typeof(QualityConfig),
                    false);

            if (_serializedDefaults == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign a GameSettingsDefaults asset.",
                    MessageType.Warning);
                EditorGUILayout.EndScrollView();
                EditorUiLayout.DrawStatus(_status);
                return;
            }

            DrawSettingsFields();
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

            _serializedDefaults.ApplyModifiedProperties();
        }

        private void DrawQualityField(SerializedProperty qualityPreset)
        {
            try
            {
                string[] presetIds =
                    SettingsEditorUtility.GetQualityPresetIds(_quality);
                if (presetIds.Length == 0)
                {
                    EditorGUILayout.PropertyField(qualityPreset);
                    return;
                }

                int selected = -1;
                for (int index = 0; index < presetIds.Length; index++)
                {
                    if (string.Equals(
                            presetIds[index],
                            qualityPreset.stringValue,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        selected = index;
                        break;
                    }
                }

                if (selected < 0)
                {
                    EditorGUILayout.PropertyField(qualityPreset);
                    EditorGUILayout.HelpBox(
                        $"Quality preset '{qualityPreset.stringValue}' is " +
                        "not registered.",
                        MessageType.Error);
                    return;
                }

                selected = EditorGUILayout.Popup(
                    "Quality Preset",
                    selected,
                    presetIds);
                qualityPreset.stringValue = presetIds[selected];
            }
            catch (Exception exception)
            {
                EditorGUILayout.PropertyField(qualityPreset);
                EditorGUILayout.HelpBox(
                    exception.Message,
                    MessageType.Error);
            }
        }

        private void DrawLanguageField(SerializedProperty language)
        {
            try
            {
                string[] locales =
                    SettingsEditorUtility.GetLocales(_localization);
                if (locales.Length == 0)
                {
                    EditorGUILayout.PropertyField(language);
                    return;
                }

                int selected = -1;
                for (int index = 0; index < locales.Length; index++)
                {
                    if (string.Equals(
                            locales[index],
                            language.stringValue,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        selected = index;
                        break;
                    }
                }

                if (selected < 0)
                {
                    EditorGUILayout.PropertyField(language);
                    EditorGUILayout.HelpBox(
                        $"Locale '{language.stringValue}' is not registered.",
                        MessageType.Error);
                    return;
                }

                selected = EditorGUILayout.Popup(
                    "Language Code",
                    selected,
                    locales);
                language.stringValue = locales[selected];
            }
            catch (Exception exception)
            {
                EditorGUILayout.PropertyField(language);
                EditorGUILayout.HelpBox(
                    exception.Message,
                    MessageType.Error);
            }
        }

        private void DrawEffectiveAudio()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Effective Audio");
            try
            {
                GameSettingsData data = _defaults.CreateData();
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

                GUI.enabled = !EditorApplication.isPlayingOrWillChangePlaymode;
                if (EditorUiLayout.CompactButton(
                        "Import…",
                        actionWidth,
                        "Import a settings preset."))
                {
                    ImportPreset();
                }

                GUI.enabled = true;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.enabled = !EditorApplication.isPlayingOrWillChangePlaymode;
                if (EditorUiLayout.CompactButton(
                        "Reset…",
                        actionWidth,
                        "Reset settings to the recommended values."))
                {
                    ResetRecommended();
                }

                GUI.enabled = true;
                if (EditorUiLayout.CompactButton(
                        "Save Manager",
                        actionWidth,
                        "Open Save Manager."))
                {
                    SaveManagerWindow.Open();
                }
            }

            GUI.enabled = true;
        }

        private void ValidateComposition()
        {
            try
            {
                SettingsEditorUtility.Validate(
                    _defaults,
                    _localization,
                    _quality);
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
            string path = EditorUtility.SaveFilePanel(
                "Export Settings Preset",
                string.Empty,
                _defaults.name,
                "json");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            SettingsPreset preset = new SettingsPreset
            {
                FormatVersion = 1,
                Settings = _defaults.CreateData()
            };
            File.WriteAllText(path, JsonUtility.ToJson(preset, true));
            _status = "Settings preset exported.";
        }

        private void ImportPreset()
        {
            string path = EditorUtility.OpenFilePanel(
                "Import Settings Preset",
                string.Empty,
                "json");
            if (string.IsNullOrEmpty(path))
            {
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

                string language =
                    GameSettingsValueValidator.NormalizeLanguageCode(
                        preset.Settings.LanguageCode);
                SettingsEditorUtility.ValidateLanguage(
                    language,
                    _localization);
                SettingsEditorUtility.ValidateQuality(
                    preset.Settings.QualityPresetId,
                    _quality);

                SettingsEditorUtility.ApplyData(
                    _defaults,
                    preset.Settings,
                    "Import Settings Preset");
                RecreateSerializedObject();
                SettingsEditorUtility.Validate(
                    _defaults,
                    _localization,
                    _quality);
                _status = "Settings preset imported.";
            }
            catch (Exception exception)
            {
                _status = exception.Message;
            }
        }

        private void ResetRecommended()
        {
            if (!EditorUtility.DisplayDialog(
                    "Reset Settings Defaults",
                    "Reset volumes to 1, enable vibration, and use the " +
                    "localization default locale, and default quality preset?",
                    "Reset",
                    "Cancel"))
            {
                return;
            }

            GameSettingsData data = new GameSettingsData
            {
                MasterVolume = 1f,
                MusicVolume = 1f,
                SoundVolume = 1f,
                VibrationEnabled = true,
                QualityPresetId = _quality != null
                    ? _quality.DefaultPresetId
                    : _defaults.QualityPresetId,
                LanguageCode = _localization != null
                    ? _localization.DefaultLocale
                    : "en"
            };
            SettingsEditorUtility.ApplyData(
                _defaults,
                data,
                "Reset Settings Defaults");
            RecreateSerializedObject();
            _status = "Settings defaults reset.";
        }

        private void RecreateSerializedObject()
        {
            _serializedDefaults = _defaults == null
                ? null
                : new SerializedObject(_defaults);
        }

        [Serializable]
        private sealed class SettingsPreset
        {
            public int FormatVersion;
            public GameSettingsData Settings;
        }
    }
}
