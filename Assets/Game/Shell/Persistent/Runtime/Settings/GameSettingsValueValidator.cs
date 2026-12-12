using System;
using UnityArchitect.Systems.Quality;

namespace Game.Settings
{
    public static class GameSettingsValueValidator
    {
        public static float NormalizeVolume(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    value,
                    "Volume must be a finite value.");
            }

            return Math.Max(0f, Math.Min(1f, value));
        }

        public static string NormalizeLanguageCode(string languageCode)
        {
            if (string.IsNullOrWhiteSpace(languageCode))
            {
                throw new ArgumentException(
                    "Language code cannot be empty.",
                    nameof(languageCode));
            }

            string result = languageCode.Trim();
            if (result.Length > 64)
            {
                throw new ArgumentException(
                    "Language code cannot exceed 64 characters.",
                    nameof(languageCode));
            }

            for (int index = 0; index < result.Length; index++)
            {
                char character = result[index];
                if (!char.IsLetterOrDigit(character) &&
                    character != '-' &&
                    character != '_')
                {
                    throw new ArgumentException(
                        "Language code may only contain letters, numbers, " +
                        "hyphens and underscores.",
                        nameof(languageCode));
                }
            }

            if (!char.IsLetterOrDigit(result[0]) ||
                !char.IsLetterOrDigit(result[result.Length - 1]))
            {
                throw new ArgumentException(
                    "Language code must start and end with a letter or number.",
                    nameof(languageCode));
            }

            return result;
        }

        public static string NormalizeQualityPresetId(string presetId)
        {
            return QualityPresetIdValidator.Normalize(presetId);
        }

        public static float NormalizeLoadedVolume(
            float value,
            float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value)
                ? NormalizeVolume(fallback)
                : NormalizeVolume(value);
        }

        public static string NormalizeLoadedLanguageCode(
            string value,
            string fallback)
        {
            try
            {
                return NormalizeLanguageCode(value);
            }
            catch (ArgumentException)
            {
                return NormalizeLanguageCode(fallback);
            }
        }

        public static string NormalizeLoadedQualityPresetId(
            string value,
            string fallback)
        {
            try
            {
                return NormalizeQualityPresetId(value);
            }
            catch (ArgumentException)
            {
                return NormalizeQualityPresetId(fallback);
            }
        }
    }
}
