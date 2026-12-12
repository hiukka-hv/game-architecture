using System;
using System.Collections.Generic;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Systems.Localization;

namespace Game.Bootstrap
{
    /// <summary>Adds the entries of extension configs to the shell's tables. Stateless.</summary>
    internal static class LocalizationTableMerge
    {
        public static IReadOnlyList<LocalizationTable> Merge(
            IReadOnlyList<LocalizationTable> shell, IReadOnlyList<LocalizationConfig> extensions)
        {
            if (extensions.Count == 0)
            {
                return shell;
            }

            var merged = new List<LocalizationTable>(shell);
            foreach (LocalizationConfig extension in extensions)
            {
                foreach (LocalizationTable table in extension.CreateTables())
                {
                    int index = merged.FindIndex(candidate =>
                        string.Equals(candidate.Locale, table.Locale, StringComparison.OrdinalIgnoreCase));
                    if (index < 0)
                    {
                        merged.Add(table);
                    }
                    else
                    {
                        merged[index] = Append(merged[index], table, extension.name);
                    }
                }
            }

            return merged;
        }

        private static LocalizationTable Append(LocalizationTable target, LocalizationTable addition, string source)
        {
            var entries = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> entry in target.Entries)
            {
                entries.Add(entry.Key, entry.Value);
            }

            foreach (KeyValuePair<string, string> entry in addition.Entries)
            {
                if (!entries.TryAdd(entry.Key, entry.Value))
                {
                    throw new InvalidOperationException(
                        $"Localization config '{source}' repeats key '{entry.Key}' for locale '{target.Locale}'.");
                }
            }

            return new LocalizationTable(target.Locale, entries, target.DisplayName);
        }
    }
}
