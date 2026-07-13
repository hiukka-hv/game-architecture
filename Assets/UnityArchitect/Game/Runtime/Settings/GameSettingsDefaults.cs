using System;
using UnityEngine;

namespace Game.Settings
{
    [CreateAssetMenu(
        fileName = "GameSettingsDefaults",
        menuName = "Unity Architect/Settings/Game Settings Defaults")]
    public sealed class GameSettingsDefaults :
        ScriptableObject
    {
        [Range(0f, 1f)]
        [SerializeField]
        private float masterVolume;

        [Range(0f, 1f)]
        [SerializeField]
        private float musicVolume;

        [Range(0f, 1f)]
        [SerializeField]
        private float soundVolume;

        [SerializeField]
        private bool vibrationEnabled;

        [SerializeField]
        private string languageCode;

        public float MasterVolume =>
            masterVolume;

        public float MusicVolume =>
            musicVolume;

        public float SoundVolume =>
            soundVolume;

        public bool VibrationEnabled =>
            vibrationEnabled;

        public string LanguageCode =>
            languageCode;

        public void Validate()
        {
            ValidateVolume(
                masterVolume,
                nameof(masterVolume));

            ValidateVolume(
                musicVolume,
                nameof(musicVolume));

            ValidateVolume(
                soundVolume,
                nameof(soundVolume));

            if (string.IsNullOrWhiteSpace(
                    languageCode))
            {
                throw new InvalidOperationException(
                    "Default language code is not configured.");
            }
        }

        private static void ValidateVolume(
            float value,
            string fieldName)
        {
            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value < 0f ||
                value > 1f)
            {
                throw new InvalidOperationException(
                    $"Default volume '{fieldName}' must be between 0 and 1.");
            }
        }
    }
}
