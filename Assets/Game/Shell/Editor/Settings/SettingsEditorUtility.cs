using System;
using System.Collections.Generic;
using Game.Settings;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Quality;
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
                _defaults = FindUniqueAsset<GameSettingsDefaults>(
                    "t:GameSettingsDefaults");
                _defaultsResolved = true;
            }

            return _defaults;
        }

        public static LocalizationConfig FindLocalization()
        {
            if (!_localizationResolved)
            {
                _localization = FindMainLocalization();
                _localizationResolved = true;
            }

            return _localization;
        }

        private static LocalizationConfig FindMainLocalization()
        {
            LocalizationConfig main = null;
            foreach (string guid in AssetDatabase.FindAssets("t:LocalizationConfig"))
            {
                LocalizationConfig config =
                    AssetDatabase.LoadAssetAtPath<LocalizationConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (config == null || config.IsExtension)
                {
                    continue;
                }

                if (main != null)
                {
                    return null;
                }

                main = config;
            }

            return main;
        }

        public static QualityConfig FindQuality()
        {
            if (!_qualityResolved)
            {
                _quality = FindUniqueAsset<QualityConfig>("t:QualityConfig");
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
            if (!CanEdit)
            {
                throw new InvalidOperationException("Settings authoring is currently read-only.");
            }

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
            using SerializedObject serialized = new SerializedObject(defaults);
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

        internal static TAsset FindUniqueAsset<TAsset>(string filter)
            where TAsset : UnityEngine.Object
        {
            string[] guids = AssetDatabase.FindAssets(filter);
            if (guids.Length != 1)
            {
                return null;
            }

            return AssetDatabase.LoadAssetAtPath<TAsset>(
                AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        internal static bool CanEdit =>
            !EditorUiProperty.IsAuthoringBusy();

        internal static void DrawSelector(
            SerializedProperty property,
            string label,
            string[] options,
            string error,
            Action<string> validate)
        {
            string stored = property.stringValue;
            int selected = Array.FindIndex(options, value =>
                string.Equals(value, stored, StringComparison.Ordinal));
            using (new EditorGUI.DisabledScope(!CanEdit || options.Length <= 1))
            {
                EditorGUI.BeginChangeCheck();
                int next = EditorGUILayout.Popup(label, Math.Max(0, selected), options);
                if (EditorGUI.EndChangeCheck() && next > 0)
                {
                    try
                    {
                        ApplySelection(property, options[next], validate);
                    }
                    catch (Exception exception)
                    {
                        UnityEngine.Debug.LogWarning(exception.Message);
                    }
                }
            }

            if (selected <= 0)
            {
                EditorGUILayout.HelpBox(
                    string.IsNullOrEmpty(stored)
                        ? $"{label} is empty. Select a value from the assigned config."
                        : $"Stored {label}: '{stored}'. Select a valid value to repair it.",
                    MessageType.Warning);
            }
            if (!string.IsNullOrEmpty(error))
            {
                EditorGUILayout.HelpBox(error, MessageType.Warning);
            }
        }

        internal static void ApplySelection(
            SerializedProperty property,
            string value,
            Action<string> validate)
        {
            if (!CanEdit)
            {
                throw new InvalidOperationException("Settings authoring is currently read-only.");
            }
            validate(value);
            property.stringValue = value;
        }

        // The owning window/Inspector disposes this event-driven snapshot.
        internal sealed class SelectionSnapshot : IDisposable
        {
            private GameSettingsDefaults _defaults;
            private LocalizationConfig _localization;
            private QualityConfig _quality;
            private int _defaultsVersion;
            private int _localizationVersion;
            private int _qualityVersion;
            private bool _pending;
            private bool _disposed;

            internal string[] Locales { get; private set; } = new[] { "Select a locale…" };
            internal string[] Presets { get; private set; } = new[] { "Select a quality preset…" };
            internal string LocaleError { get; private set; }
            internal string QualityError { get; private set; }
            internal string ValidationError { get; private set; }
            internal event Action Changed;

            internal SelectionSnapshot()
            {
                EditorApplication.projectChanged += Invalidate;
                EditorApplication.update += CheckDirty;
                Undo.undoRedoPerformed += Invalidate;
            }

            internal void Select(
                GameSettingsDefaults defaults,
                LocalizationConfig localization,
                QualityConfig quality)
            {
                Locales = new[] { "Loading locales…" };
                Presets = new[] { "Loading quality presets…" };
                LocaleError = null;
                QualityError = null;
                ValidationError = "Configuration validation is pending.";
                _defaults = defaults;
                _localization = localization;
                _quality = quality;
                Invalidate();
            }

            internal void Invalidate()
            {
                if (_pending || _disposed)
                {
                    return;
                }
                _pending = true;
                EditorApplication.delayCall += Refresh;
            }

            internal void Refresh()
            {
                EditorApplication.delayCall -= Refresh;
                _pending = false;
                if (_disposed)
                {
                    return;
                }
                Locales = ReadOptions(() => GetLocales(_localization),
                    "Select a locale…", "Assign a LocalizationConfig with valid locale tables.",
                    out string localeError);
                Presets = ReadOptions(() => GetQualityPresetIds(_quality),
                    "Select a quality preset…", "Assign a QualityConfig with valid presets.",
                    out string qualityError);
                LocaleError = localeError;
                QualityError = qualityError;
                try
                {
                    Validate(_defaults, _localization, _quality);
                    ValidationError = null;
                }
                catch (Exception exception)
                {
                    ValidationError = exception.Message;
                }
                _defaultsVersion = Version(_defaults);
                _localizationVersion = Version(_localization);
                _qualityVersion = Version(_quality);
                Changed?.Invoke();
            }

            public void Dispose()
            {
                _disposed = true;
                EditorApplication.projectChanged -= Invalidate;
                EditorApplication.update -= CheckDirty;
                EditorApplication.delayCall -= Refresh;
                Undo.undoRedoPerformed -= Invalidate;
                Changed = null;
            }

            private void CheckDirty()
            {
                if (_defaultsVersion != Version(_defaults) ||
                    _localizationVersion != Version(_localization) ||
                    _qualityVersion != Version(_quality))
                {
                    Invalidate();
                }
            }

            private static int Version(UnityEngine.Object asset)
            {
                return asset == null ? 0 : EditorUtility.GetDirtyCount(asset);
            }

            private static string[] ReadOptions(
                Func<string[]> read,
                string prompt,
                string emptyMessage,
                out string error)
            {
                try
                {
                    string[] values = read();
                    string[] result = new string[values.Length + 1];
                    result[0] = prompt;
                    Array.Copy(values, 0, result, 1, values.Length);
                    error = values.Length == 0 ? emptyMessage : null;
                    return result;
                }
                catch (Exception exception)
                {
                    error = exception.Message;
                    return new[] { prompt };
                }
            }
        }
    }
}
