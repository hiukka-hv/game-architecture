using System;
using System.Collections.Generic;
using System.IO;
using Game.Settings;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Quality;
using UnityArchitect.Platforms.Unity.Save.Editor;
using UnityArchitect.Systems.Localization;

namespace Game.Editor
{
    internal static class SettingsEditorUtility
    {
        private static bool _defaultsResolved;
        private static bool _localizationResolved;
        private static bool _qualityResolved;
        private static GameSettingsDefaults _defaults;
        private static LocalizationConfig _localization;
        private static QualityConfig _quality;

        static SettingsEditorUtility()
        {
            EditorApplication.projectChanged += InvalidateAssetCache;
        }

        public static GameSettingsDefaults FindDefaults()
        {
            if (!_defaultsResolved)
            {
                _defaults = FindFirstAsset<GameSettingsDefaults>(
                    "t:GameSettingsDefaults");
                _defaultsResolved = true;
            }

            return _defaults;
        }

        public static LocalizationConfig FindLocalization()
        {
            if (!_localizationResolved)
            {
                _localization = FindFirstAsset<LocalizationConfig>(
                    "t:LocalizationConfig");
                _localizationResolved = true;
            }

            return _localization;
        }

        public static QualityConfig FindQuality()
        {
            if (!_qualityResolved)
            {
                _quality = FindFirstAsset<QualityConfig>("t:QualityConfig");
                _qualityResolved = true;
            }

            return _quality;
        }

        private static void InvalidateAssetCache()
        {
            _defaultsResolved = false;
            _localizationResolved = false;
            _qualityResolved = false;
            _defaults = null;
            _localization = null;
            _quality = null;
        }

        public static void Validate(
            GameSettingsDefaults defaults,
            LocalizationConfig localization,
            QualityConfig quality)
        {
            if (defaults == null)
            {
                throw new InvalidOperationException(
                    "GameSettingsDefaults is not assigned.");
            }

            defaults.Validate();
            ValidateLanguage(
                defaults.LanguageCode,
                localization);
            ValidateQuality(
                defaults.QualityPresetId,
                quality);
        }

        public static void ValidateLanguage(
            string languageCode,
            LocalizationConfig localization)
        {
            if (localization == null)
            {
                throw new InvalidOperationException(
                    "LocalizationConfig is not assigned.");
            }

            IReadOnlyList<LocalizationTable> tables =
                localization.CreateTables();
            for (int index = 0; index < tables.Count; index++)
            {
                if (string.Equals(
                        tables[index].Locale,
                        languageCode,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            throw new InvalidOperationException(
                $"Default settings language '{languageCode}' " +
                "is not registered in LocalizationConfig.");
        }

        public static string[] GetLocales(LocalizationConfig localization)
        {
            if (localization == null)
            {
                return Array.Empty<string>();
            }

            IReadOnlyList<LocalizationTable> tables =
                localization.CreateTables();
            string[] result = new string[tables.Count];
            for (int index = 0; index < tables.Count; index++)
            {
                result[index] = tables[index].Locale;
            }

            return result;
        }

        public static void ValidateQuality(
            string presetId,
            QualityConfig quality)
        {
            if (quality == null)
            {
                throw new InvalidOperationException(
                    "QualityConfig is not assigned.");
            }

            quality.Validate();
            string normalized =
                GameSettingsValueValidator.NormalizeQualityPresetId(
                    presetId);

            for (int index = 0; index < quality.Presets.Count; index++)
            {
                string available =
                    GameSettingsValueValidator.NormalizeQualityPresetId(
                        quality.Presets[index].Id);

                if (string.Equals(
                        available,
                        normalized,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            throw new InvalidOperationException(
                $"Default quality preset '{normalized}' is not registered " +
                "in QualityConfig.");
        }

        public static string[] GetQualityPresetIds(QualityConfig quality)
        {
            if (quality == null)
            {
                return Array.Empty<string>();
            }

            quality.Validate();
            string[] result = new string[quality.Presets.Count];

            for (int index = 0; index < quality.Presets.Count; index++)
            {
                result[index] =
                    GameSettingsValueValidator.NormalizeQualityPresetId(
                        quality.Presets[index].Id);
            }

            return result;
        }

        public static void ApplyData(
            GameSettingsDefaults defaults,
            GameSettingsData data,
            string undoName)
        {
            if (defaults == null)
            {
                throw new ArgumentNullException(nameof(defaults));
            }

            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            float master =
                GameSettingsValueValidator.NormalizeVolume(data.MasterVolume);
            float music =
                GameSettingsValueValidator.NormalizeVolume(data.MusicVolume);
            float sound =
                GameSettingsValueValidator.NormalizeVolume(data.SoundVolume);
            string language =
                GameSettingsValueValidator.NormalizeLanguageCode(
                    data.LanguageCode);
            string quality =
                GameSettingsValueValidator.NormalizeQualityPresetId(
                    data.QualityPresetId);

            Undo.RecordObject(defaults, undoName);
            SerializedObject serialized = new SerializedObject(defaults);
            serialized.FindProperty("masterVolume").floatValue = master;
            serialized.FindProperty("musicVolume").floatValue = music;
            serialized.FindProperty("soundVolume").floatValue = sound;
            serialized.FindProperty("vibrationEnabled").boolValue =
                data.VibrationEnabled;
            serialized.FindProperty("languageCode").stringValue = language;
            serialized.FindProperty("qualityPresetId").stringValue = quality;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(defaults);
        }

        private static TAsset FindFirstAsset<TAsset>(string filter)
            where TAsset : UnityEngine.Object
        {
            string[] guids = AssetDatabase.FindAssets(filter);
            if (guids.Length == 0)
            {
                return null;
            }

            Array.Sort(guids, StringComparer.Ordinal);
            return AssetDatabase.LoadAssetAtPath<TAsset>(
                AssetDatabase.GUIDToAssetPath(guids[0]));
        }
    }

    public sealed class SettingsManagerWindow : EditorWindow
    {
        private GameSettingsDefaults _defaults;
        private LocalizationConfig _localization;
        private QualityConfig _quality;
        private SerializedObject _serializedDefaults;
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
            window.minSize = new Vector2(600f, 430f);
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
            minSize = new Vector2(600f, 430f);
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
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(
                "Game Settings Defaults",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "This tool edits the default asset and portable presets. " +
                "Runtime values and saved values remain separate.",
                MessageType.Info);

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
                return;
            }

            DrawSettingsFields();
            DrawEffectiveAudio();
            DrawActions();

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(_status, EditorStyles.miniLabel);
        }

        private void DrawSettingsFields()
        {
            _serializedDefaults.Update();

            EditorGUILayout.LabelField("Audio", EditorStyles.boldLabel);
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

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(
                "Device, Locale, and Quality",
                EditorStyles.boldLabel);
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
            EditorGUILayout.Space(8f);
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
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Validate", GUILayout.Height(30f)))
                {
                    ValidateComposition();
                }

                if (GUILayout.Button("Export Preset…", GUILayout.Height(30f)))
                {
                    ExportPreset();
                }

                GUI.enabled = !EditorApplication.isPlayingOrWillChangePlaymode;
                if (GUILayout.Button("Import Preset…", GUILayout.Height(30f)))
                {
                    ImportPreset();
                }

                GUI.enabled = true;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.enabled = !EditorApplication.isPlayingOrWillChangePlaymode;
                if (GUILayout.Button(
                        "Reset Recommended…",
                        GUILayout.Height(30f)))
                {
                    ResetRecommended();
                }

                GUI.enabled = true;
                if (GUILayout.Button("Open Save Manager", GUILayout.Height(30f)))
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

    [CustomEditor(typeof(GameSettingsDefaults))]
    internal sealed class GameSettingsDefaultsInspector :
        UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawDefaultInspector();
            serializedObject.ApplyModifiedProperties();

            GameSettingsDefaults defaults =
                (GameSettingsDefaults)target;
            EditorGUILayout.Space(8f);

            try
            {
                SettingsEditorUtility.Validate(
                    defaults,
                    SettingsEditorUtility.FindLocalization(),
                    SettingsEditorUtility.FindQuality());
                EditorGUILayout.HelpBox(
                    "Defaults, localization, and quality are valid.",
                    MessageType.Info);
            }
            catch (Exception exception)
            {
                EditorGUILayout.HelpBox(
                    exception.Message,
                    MessageType.Error);
            }

            if (GUILayout.Button("Open Settings Manager", GUILayout.Height(32f)))
            {
                SettingsManagerWindow.Open(defaults);
            }
        }
    }
}
