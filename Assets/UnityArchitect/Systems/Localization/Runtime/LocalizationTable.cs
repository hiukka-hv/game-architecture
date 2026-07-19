using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Localization
{
    public sealed class LocalizationTable
    {
        public string Locale { get; }

        public IReadOnlyDictionary<string, string> Entries { get; }

        public LocalizationTable(
            string locale,
            IReadOnlyDictionary<string, string> entries)
        {
            if (string.IsNullOrWhiteSpace(locale))
            {
                throw new ArgumentException(
                    "Locale cannot be empty.",
                    nameof(locale));
            }

            Locale = locale.Trim();
            Entries = entries
                ?? throw new ArgumentNullException(nameof(entries));
        }
    }
}
