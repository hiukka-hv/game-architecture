using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal sealed class LocalizationEditorDocument
    {
        public string DefaultLocale = "en";
        public string FallbackLocale = "en";
        public readonly List<LocalizationEditorLocale> Locales =
            new List<LocalizationEditorLocale>();
        private List<string> _cachedKeys;
        private HashSet<string> _cachedKeySet;

        public int Revision { get; private set; }

        public LocalizationEditorDocument Clone()
        {
            LocalizationEditorDocument clone =
                new LocalizationEditorDocument
                {
                    DefaultLocale = DefaultLocale,
                    FallbackLocale = FallbackLocale
                };

            for (int index = 0; index < Locales.Count; index++)
            {
                clone.Locales.Add(Locales[index].Clone());
            }

            return clone;
        }

        public bool ContentEquals(LocalizationEditorDocument other)
        {
            if (other == null ||
                !string.Equals(
                    DefaultLocale,
                    other.DefaultLocale,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    FallbackLocale,
                    other.FallbackLocale,
                    StringComparison.Ordinal) ||
                Locales.Count != other.Locales.Count)
            {
                return false;
            }

            for (int localeIndex = 0;
                 localeIndex < Locales.Count;
                 localeIndex++)
            {
                LocalizationEditorLocale locale = Locales[localeIndex];
                LocalizationEditorLocale otherLocale =
                    other.Locales[localeIndex];
                if (!string.Equals(
                        locale.Locale,
                        otherLocale.Locale,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        locale.DisplayName ?? string.Empty,
                        otherLocale.DisplayName ?? string.Empty,
                        StringComparison.Ordinal) ||
                    locale.Entries.Count != otherLocale.Entries.Count)
                {
                    return false;
                }

                for (int entryIndex = 0;
                     entryIndex < locale.Entries.Count;
                     entryIndex++)
                {
                    LocalizationEditorEntry entry =
                        locale.Entries[entryIndex];
                    LocalizationEditorEntry otherEntry =
                        otherLocale.Entries[entryIndex];
                    if (!string.Equals(
                            entry.Key,
                            otherEntry.Key,
                            StringComparison.Ordinal) ||
                        !string.Equals(
                            entry.Value ?? string.Empty,
                            otherEntry.Value ?? string.Empty,
                            StringComparison.Ordinal))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public LocalizationEditorLocale FindLocale(string locale)
        {
            for (int index = 0; index < Locales.Count; index++)
            {
                if (string.Equals(Locales[index].Locale, locale, StringComparison.OrdinalIgnoreCase))
                {
                    return Locales[index];
                }
            }

            return null;
        }

        public string[] GetLocaleNames()
        {
            string[] result = new string[Locales.Count];
            for (int index = 0; index < Locales.Count; index++)
            {
                result[index] = Locales[index].Locale;
            }

            return result;
        }

        public List<string> GetAllKeys()
        {
            if (_cachedKeys != null)
            {
                return _cachedKeys;
            }

            HashSet<string> keys =
                new HashSet<string>(StringComparer.Ordinal);

            for (int localeIndex = 0;
                 localeIndex < Locales.Count;
                 localeIndex++)
            {
                LocalizationEditorLocale locale = Locales[localeIndex];
                for (int entryIndex = 0;
                     entryIndex < locale.Entries.Count;
                     entryIndex++)
                {
                    keys.Add(locale.Entries[entryIndex].Key);
                }
            }

            List<string> result = new List<string>(keys);
            result.Sort(StringComparer.Ordinal);
            _cachedKeys = result;
            _cachedKeySet = keys;
            return _cachedKeys;
        }

        public bool ContainsKey(string key)
        {
            if (_cachedKeySet == null)
            {
                GetAllKeys();
            }

            return _cachedKeySet.Contains(key ?? string.Empty);
        }

        public void Touch()
        {
            Revision++;
            _cachedKeys = null;
            _cachedKeySet = null;
        }
    }

    internal sealed class LocalizationEditorLocale
    {
        public string Locale;
        public string DisplayName = string.Empty;
        public readonly List<LocalizationEditorEntry> Entries =
            new List<LocalizationEditorEntry>();

        public LocalizationEditorLocale Clone()
        {
            LocalizationEditorLocale clone =
                new LocalizationEditorLocale { Locale = Locale, DisplayName = DisplayName };

            for (int index = 0; index < Entries.Count; index++)
            {
                clone.Entries.Add(Entries[index].Clone());
            }

            return clone;
        }

        public LocalizationEditorEntry FindEntry(string key)
        {
            for (int index = 0; index < Entries.Count; index++)
            {
                if (string.Equals(Entries[index].Key, key, StringComparison.Ordinal))
                {
                    return Entries[index];
                }
            }

            return null;
        }
    }

    internal sealed class LocalizationEditorEntry
    {
        public string Key;
        public string Value;

        public LocalizationEditorEntry Clone()
        {
            return new LocalizationEditorEntry
            {
                Key = Key,
                Value = Value
            };
        }
    }
}
