using System;
using System.Text;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Editor
{
    public static class SaveKeyGenerator
    {
        public static string Generate(string assetName)
        {
            if (string.IsNullOrWhiteSpace(assetName))
            {
                throw new ArgumentException(
                    "An asset name is required to generate a save key.",
                    nameof(assetName));
            }

            string trimmedName = assetName.Trim();
            var result = new StringBuilder(trimmedName.Length + 8);
            bool previousWasSeparator = false;

            for (int index = 0; index < trimmedName.Length; index++)
            {
                char character = trimmedName[index];
                if (!char.IsLetterOrDigit(character))
                {
                    AppendSeparator(result);
                    previousWasSeparator = true;
                    continue;
                }

                bool startsWord =
                    char.IsUpper(character) &&
                    index > 0 &&
                    !previousWasSeparator &&
                    (char.IsLower(trimmedName[index - 1]) ||
                     char.IsDigit(trimmedName[index - 1]) ||
                     (char.IsUpper(trimmedName[index - 1]) &&
                      index + 1 < trimmedName.Length &&
                      char.IsLower(trimmedName[index + 1])));
                if (startsWord)
                {
                    AppendSeparator(result);
                }

                result.Append(char.ToLowerInvariant(character));
                previousWasSeparator = false;
            }

            while (result.Length > 0 && result[result.Length - 1] == '-')
            {
                result.Length--;
            }

            string key = result.ToString();
            SaveKeyValidator.Validate(key);
            return key;
        }

        private static void AppendSeparator(StringBuilder builder)
        {
            if (builder.Length > 0 && builder[builder.Length - 1] != '-')
            {
                builder.Append('-');
            }
        }
    }
}
