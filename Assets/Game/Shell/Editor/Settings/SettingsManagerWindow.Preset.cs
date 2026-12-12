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
    public sealed partial class SettingsManagerWindow
    {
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
                SettingsPreset preset = ReadPreset(path);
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

        /// <summary>Reads a preset file, normalizes its values and checks them against the selected configs.</summary>
        private SettingsPreset ReadPreset(string path)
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

            GameSettingsData settings = preset.Settings;
            settings.MasterVolume = GameSettingsValueValidator.NormalizeVolume(settings.MasterVolume);
            settings.MusicVolume = GameSettingsValueValidator.NormalizeVolume(settings.MusicVolume);
            settings.SoundVolume = GameSettingsValueValidator.NormalizeVolume(settings.SoundVolume);
            settings.LanguageCode = GameSettingsValueValidator.NormalizeLanguageCode(settings.LanguageCode);
            settings.QualityPresetId = GameSettingsValueValidator.NormalizeQualityPresetId(settings.QualityPresetId);
            SettingsEditorUtility.ValidateLanguage(settings.LanguageCode, localization);
            SettingsEditorUtility.ValidateQuality(settings.QualityPresetId, quality);
            return preset;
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
    }
}
