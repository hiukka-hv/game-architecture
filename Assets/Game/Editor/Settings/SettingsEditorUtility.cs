using System;
using System.Collections.Generic;
using Game.Settings;
using UnityEditor;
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
}
