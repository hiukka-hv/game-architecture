using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Localization;

namespace UnityArchitect.Platforms.Unity.Localization
{
    [CreateAssetMenu(
        fileName = "LocalizationConfig",
        menuName = "Unity Architect/Localization/Localization Config")]
    public sealed class LocalizationConfig : ScriptableObject
    {
        [SerializeField]
        private string defaultLocale = "en";

        [SerializeField]
        private string fallbackLocale = "en";

        [SerializeField]
        private LocaleTable[] tables = Array.Empty<LocaleTable>();

        public string DefaultLocale => defaultLocale;
        public string FallbackLocale => fallbackLocale;

        public IReadOnlyList<LocalizationTable> CreateTables()
        {
            Validate();
            List<LocalizationTable> result =
                new List<LocalizationTable>(tables.Length);

            for (int tableIndex = 0; tableIndex < tables.Length; tableIndex++)
            {
                LocaleTable table = tables[tableIndex];

                if (table == null)
                {
                    throw new InvalidOperationException(
                        $"Localization table {tableIndex} is null.");
                }

                Dictionary<string, string> entries =
                    new Dictionary<string, string>(StringComparer.Ordinal);
                LocaleEntry[] sourceEntries =
                    table.entries ?? Array.Empty<LocaleEntry>();

                for (int entryIndex = 0; entryIndex < sourceEntries.Length; entryIndex++)
                {
                    LocaleEntry entry = sourceEntries[entryIndex];

                    if (entry == null)
                    {
                        throw new InvalidOperationException(
                            $"Locale '{table.locale}' contains a null entry at index {entryIndex}.");
                    }

                    entries.Add(entry.key.Trim(), entry.value ?? string.Empty);
                }

                result.Add(new LocalizationTable(table.locale.Trim(), entries));
            }

            return result;
        }

        public void Validate()
        {
            if (tables == null || tables.Length == 0)
            {
                throw new InvalidOperationException(
                    "Localization requires at least one locale table.");
            }

            HashSet<string> locales =
                new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> allKeys =
                new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> fallbackKeys = null;

            for (int tableIndex = 0; tableIndex < tables.Length; tableIndex++)
            {
                LocaleTable table = tables[tableIndex];

                if (table == null)
                {
                    throw new InvalidOperationException(
                        $"Localization table {tableIndex} is null.");
                }

                if (string.IsNullOrWhiteSpace(table.locale) ||
                    !locales.Add(table.locale.Trim()))
                {
                    throw new InvalidOperationException(
                        $"Localization table {tableIndex} has an empty or duplicate locale.");
                }

                HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
                LocaleEntry[] entries = table.entries ?? Array.Empty<LocaleEntry>();

                for (int entryIndex = 0; entryIndex < entries.Length; entryIndex++)
                {
                    LocaleEntry entry = entries[entryIndex];

                    if (entry == null)
                    {
                        throw new InvalidOperationException(
                            $"Locale '{table.locale}' contains a null entry at index {entryIndex}.");
                    }

                    string key = entry.key;

                    if (string.IsNullOrWhiteSpace(key) || !keys.Add(key.Trim()))
                    {
                        throw new InvalidOperationException(
                            $"Locale '{table.locale}' contains an empty or duplicate key at index {entryIndex}.");
                    }

                    allKeys.Add(key.Trim());
                }

                if (string.Equals(
                        table.locale.Trim(),
                        fallbackLocale?.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                {
                    fallbackKeys = keys;
                }
            }

            if (!locales.Contains(defaultLocale?.Trim() ?? string.Empty))
            {
                throw new InvalidOperationException(
                    $"Default locale '{defaultLocale}' is not registered.");
            }

            if (!locales.Contains(fallbackLocale?.Trim() ?? string.Empty))
            {
                throw new InvalidOperationException(
                    $"Fallback locale '{fallbackLocale}' is not registered.");
            }

            foreach (string key in allKeys)
            {
                if (fallbackKeys == null || !fallbackKeys.Contains(key))
                {
                    throw new InvalidOperationException(
                        $"Fallback locale '{fallbackLocale}' is missing key " +
                        $"'{key}'. Every catalog key must have a fallback value.");
                }
            }
        }

        [Serializable]
        private sealed class LocaleTable
        {
            public string locale = "en";
            public LocaleEntry[] entries = Array.Empty<LocaleEntry>();
        }

        [Serializable]
        private sealed class LocaleEntry
        {
            public string key = string.Empty;
            [TextArea] public string value = string.Empty;
        }
    }
}
