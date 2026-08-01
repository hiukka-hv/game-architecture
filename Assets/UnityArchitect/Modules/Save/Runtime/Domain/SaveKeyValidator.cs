using System;

namespace UnityArchitect.Systems.Save
{
    public static class SaveKeyValidator
    {
        public static void Validate(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Save key cannot be null or whitespace.",
                    nameof(key));
            }

            if (!string.Equals(
                    key,
                    key.Trim(),
                    StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Save key cannot contain leading or trailing whitespace.",
                    nameof(key));
            }

            foreach (char character in key)
            {
                if (!char.IsLetterOrDigit(character) &&
                    character != '-' &&
                    character != '_')
                {
                    throw new ArgumentException(
                        "Save key may only contain letters, numbers, " +
                        "hyphens and underscores.",
                        nameof(key));
                }
            }
        }
    }
}
