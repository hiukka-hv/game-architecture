using System;

namespace UnityArchitect.Systems.Quality
{
    public static class QualityPresetIdValidator
    {
        public const int MaximumLength = 64;

        public static string Normalize(string presetId)
        {
            if (string.IsNullOrWhiteSpace(presetId))
            {
                throw new ArgumentException(
                    "Quality preset id cannot be empty.",
                    nameof(presetId));
            }

            string result = presetId.Trim();
            if (result.Length > MaximumLength)
            {
                throw new ArgumentException(
                    $"Quality preset id cannot exceed {MaximumLength} " +
                    "characters.",
                    nameof(presetId));
            }

            for (int index = 0; index < result.Length; index++)
            {
                char character = result[index];
                if (!char.IsLetterOrDigit(character) &&
                    character != '-' &&
                    character != '_')
                {
                    throw new ArgumentException(
                        "Quality preset id may only contain letters, " +
                        "numbers, hyphens and underscores.",
                        nameof(presetId));
                }
            }

            return result;
        }
    }
}
