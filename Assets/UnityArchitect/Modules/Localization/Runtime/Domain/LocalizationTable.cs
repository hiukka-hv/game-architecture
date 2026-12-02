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

        public LocalizationTable(string locale, IReadOnlyDictionary<string, string> entries)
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
