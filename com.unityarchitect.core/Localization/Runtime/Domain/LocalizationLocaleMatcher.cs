using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Localization
{
    /// <summary>
    /// Chooses the best registered locale for a requested culture name such as "pt-BR" from the device.
    /// </summary>
    public static class LocalizationLocaleMatcher
    {
        /// <summary>
        /// Returns the exact match, else the same language with another or no region ("pt-BR" matches "pt" or "pt-PT"),
        /// else <paramref name="fallback"/>. Matching ignores case.
        /// </summary>
        public static string Resolve(IReadOnlyList<string> available, string requested, string fallback)
        {
            if (available == null)
            {
                throw new ArgumentNullException(nameof(available));
            }

            if (string.IsNullOrWhiteSpace(requested))
            {
                return fallback;
            }

            requested = requested.Trim();
            for (int index = 0; index < available.Count; index++)
            {
                if (string.Equals(available[index], requested, StringComparison.OrdinalIgnoreCase))
                {
                    return available[index];
                }
            }

            string language = Language(requested);
            for (int index = 0; index < available.Count; index++)
            {
                if (string.Equals(available[index], language, StringComparison.OrdinalIgnoreCase))
                {
                    return available[index];
                }
            }

            for (int index = 0; index < available.Count; index++)
            {
                if (string.Equals(Language(available[index]), language, StringComparison.OrdinalIgnoreCase))
                {
                    return available[index];
                }
            }

            return fallback;
        }

        private static string Language(string locale)
        {
            int separator = locale.IndexOfAny(new[] { '-', '_' });
            return separator < 0 ? locale : locale.Substring(0, separator);
        }
    }
}
