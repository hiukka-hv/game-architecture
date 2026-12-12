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
    public sealed partial class SettingsManagerWindow : EditorWindow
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
            using (EditorUiPage.Page())
            {
                DrawWindow();
            }
        }

        private void DrawWindow()
        {
            EditorUiLayout.DrawPageHeader(
                "Game Settings Defaults",
                "This tool edits the default asset and portable presets. " +
                "Runtime values and saved values remain separate.");

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            _scrollPosition =
                EditorGUILayout.BeginScrollView(_scrollPosition);

            DrawConfigurationSelectors();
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

        private void DrawConfigurationSelectors()
        {
            using (EditorUiPage.Card("Configuration"))
            {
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
                EditorUiPage.Hint(
                    "Only a unique config is selected automatically. Choose the configs " +
                    "used by this application explicitly when more than one exists.");
                if (!SettingsEditorUtility.CanEdit)
                {
                    EditorUiPage.Hint(
                        "Settings are read-only during Play Mode, compilation and import.");
                }
            }
        }

        private void DrawSettingsFields()
        {
            _serializedDefaults.Update();

            using (EditorUiPage.Card("Audio"))
            {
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
            }

            using (EditorUiPage.Card("Device, Locale, and Quality"))
            {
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
            using (EditorUiPage.Card("Effective Audio"))
            {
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
        }

        private void DrawActions()
        {
            using (EditorUiPage.Card("Actions"))
            {
                float actionWidth = 0f;
                actionWidth = AccumulateActionWidth(actionWidth, "Validate", EditorUiMetrics.StandardActionWidth);
                actionWidth = AccumulateActionWidth(actionWidth, "Export…", EditorUiMetrics.StandardActionWidth);
                actionWidth = AccumulateActionWidth(actionWidth, "Import…", EditorUiMetrics.StandardActionWidth);
                actionWidth = AccumulateActionWidth(actionWidth, "Reset…", 104f);
                actionWidth = AccumulateActionWidth(actionWidth, "Save Manager", 104f);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (EditorUiLayout.CompactButton("Validate", actionWidth, "Validate the settings composition."))
                    {
                        ValidateComposition();
                    }

                    if (EditorUiLayout.CompactButton("Export…", actionWidth, "Export the current settings preset."))
                    {
                        ExportPreset();
                    }

                    using (new EditorGUI.DisabledScope(!SettingsEditorUtility.CanEdit))
                    {
                        if (EditorUiLayout.CompactButton("Import…", actionWidth, "Import a settings preset."))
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
                    if (EditorUiLayout.CompactButton("Save Manager", actionWidth, "Open Save Manager."))
                    {
                        SaveManagerWindow.Open();
                    }
                }
            }
        }

        private static float AccumulateActionWidth(float current, string label, float minimum)
        {
            return EditorUiLayout.AccumulateButtonGroupWidth(current, label, EditorUiStyles.CompactButton, minimum);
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

        private void RecreateSerializedObject()
        {
            _serializedDefaults?.Dispose();
            _serializedDefaults = defaults == null
                ? null
                : new SerializedObject(defaults);
            _snapshot?.Select(defaults, localization, quality);
        }
    }
}
