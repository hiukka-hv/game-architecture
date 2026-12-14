using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace UnityArchitect.Systems.Localization
{
    /// <summary>
    /// The values of one locale.
    /// </summary>
    public sealed class LocalizationTable
    {
        public string Locale { get; }

        public IReadOnlyDictionary<string, string> Entries { get; }

        /// <summary>The name to show for the locale, or null to derive it from the culture.</summary>
        public string DisplayName { get; }

        public LocalizationTable(string locale, IReadOnlyDictionary<string, string> entries, string displayName = null)
        {
            if (string.IsNullOrWhiteSpace(locale))
            {
                throw new ArgumentException("Locale cannot be empty.", nameof(locale));
            }

            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            Locale = locale.Trim();
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();

            Dictionary<string, string> snapshot =
                new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> entry in entries)
            {
                if (string.IsNullOrWhiteSpace(entry.Key))
                {
                    throw new ArgumentException(
                        $"Locale '{Locale}' contains an empty key.",
                        nameof(entries));
                }

                string key = entry.Key.Trim();
                if (snapshot.ContainsKey(key))
                {
                    throw new ArgumentException(
                        $"Locale '{Locale}' contains duplicate key '{key}'.",
                        nameof(entries));
                }

                snapshot.Add(key, entry.Value ?? string.Empty);
            }

            Entries = new ReadOnlyDictionary<string, string>(snapshot);
        }
    }
}
