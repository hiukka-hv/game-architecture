using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Localization;

namespace UnityArchitect.Platforms.Unity.Localization
{
    /// <summary>
    /// Project settings for localization: locales, entries, default and fallback locale.
    /// </summary>
    [CreateAssetMenu(
        fileName = "LocalizationConfig",
        menuName = "Unity Architect/Localization/Localization Config")]
    public sealed class LocalizationConfig : ScriptableObject
    {
        [Tooltip("Adds text to the project's main config. Editor tools keep treating the other config as the main one.")]
        [SerializeField]
        private bool extendsAnotherConfig;

        [SerializeField]
        private string defaultLocale = "en";

        [SerializeField]
        private string fallbackLocale = "en";

        [SerializeField]
        private LocaleTable[] tables = Array.Empty<LocaleTable>();

        public bool IsExtension => extendsAnotherConfig;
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

                result.Add(new LocalizationTable(table.locale.Trim(), entries, table.displayName));
            }

            return result;
        }

        public void Validate()
        {
            if (tables == null || tables.Length == 0)
            {
                throw new InvalidOperationException("Localization requires at least one locale table.");
            }

            var locales = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var allKeys = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> fallbackKeys = null;

            for (int tableIndex = 0; tableIndex < tables.Length; tableIndex++)
            {
                LocaleTable table = tables[tableIndex];
                HashSet<string> keys = ValidateTable(table, tableIndex, locales, allKeys);

                if (string.Equals(table.locale.Trim(), fallbackLocale?.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    fallbackKeys = keys;
                }
            }

            RequireRegistered(locales, defaultLocale, "Default");
            RequireRegistered(locales, fallbackLocale, "Fallback");
            RequireFallbackCoverage(allKeys, fallbackKeys);
        }

        private static HashSet<string> ValidateTable(
            LocaleTable table,
            int tableIndex,
            HashSet<string> locales,
            HashSet<string> allKeys)
        {
            if (table == null)
            {
                throw new InvalidOperationException($"Localization table {tableIndex} is null.");
            }

            if (string.IsNullOrWhiteSpace(table.locale) || !locales.Add(table.locale.Trim()))
            {
                throw new InvalidOperationException(
                    $"Localization table {tableIndex} has an empty or duplicate locale.");
            }

            var keys = new HashSet<string>(StringComparer.Ordinal);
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

            return keys;
        }

        private static void RequireRegistered(HashSet<string> locales, string locale, string role)
        {
            if (!locales.Contains(locale?.Trim() ?? string.Empty))
            {
                throw new InvalidOperationException($"{role} locale '{locale}' is not registered.");
            }
        }

        private void RequireFallbackCoverage(HashSet<string> allKeys, HashSet<string> fallbackKeys)
        {
            foreach (string key in allKeys)
            {
                if (fallbackKeys == null || !fallbackKeys.Contains(key))
                {
                    throw new InvalidOperationException(
                        $"Fallback locale '{fallbackLocale}' is missing key '{key}'. " +
                        "Every catalog key must have a fallback value.");
                }
            }
        }

        [Serializable]
        private sealed class LocaleTable
        {
            public string locale = "en";
            public string displayName = string.Empty;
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
