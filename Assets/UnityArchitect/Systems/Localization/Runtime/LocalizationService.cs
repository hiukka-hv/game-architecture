using System;
using System.Collections.Generic;
using System.Globalization;

namespace UnityArchitect.Systems.Localization
{
    internal sealed class LocalizationService : ILocalizationService
    {
        private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _tables;
        private readonly string _fallbackLocale;
        private readonly string[] _availableLocales;

        public string CurrentLocale { get; private set; }
        public IReadOnlyList<string> AvailableLocales => _availableLocales;

        public event Action<string> LocaleChanged;

        public LocalizationService(
            IReadOnlyList<LocalizationTable> tables,
            string defaultLocale,
            string fallbackLocale)
        {
            if (tables == null)
            {
                throw new ArgumentNullException(nameof(tables));
            }

            _tables = new Dictionary<string, IReadOnlyDictionary<string, string>>(
                StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < tables.Count; index++)
            {
                LocalizationTable table = tables[index]
                    ?? throw new InvalidOperationException(
                        "Localization table collection contains null.");

                if (_tables.ContainsKey(table.Locale))
                {
                    throw new InvalidOperationException(
                        $"Locale '{table.Locale}' is registered more than once.");
                }

                _tables.Add(table.Locale, CopyEntries(table));
            }

            if (_tables.Count == 0)
            {
                throw new InvalidOperationException(
                    "At least one localization table is required.");
            }

            CurrentLocale = RequireKnownLocale(defaultLocale, nameof(defaultLocale));
            _fallbackLocale = RequireKnownLocale(
                string.IsNullOrWhiteSpace(fallbackLocale)
                    ? CurrentLocale
                    : fallbackLocale,
                nameof(fallbackLocale));

            _availableLocales = new string[_tables.Count];
            _tables.Keys.CopyTo(_availableLocales, 0);
            Array.Sort(_availableLocales, StringComparer.OrdinalIgnoreCase);
        }

        public void SetLocale(string locale)
        {
            string resolved = RequireKnownLocale(locale, nameof(locale));

            if (string.Equals(
                    CurrentLocale,
                    resolved,
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            CurrentLocale = resolved;
            LocaleChanged?.Invoke(resolved);
        }

        public bool TryGet(string key, out string value)
        {
            key = RequireKey(key);

            if (_tables[CurrentLocale].TryGetValue(key, out value))
            {
                return true;
            }

            if (!string.Equals(
                    CurrentLocale,
                    _fallbackLocale,
                    StringComparison.OrdinalIgnoreCase) &&
                _tables[_fallbackLocale].TryGetValue(key, out value))
            {
                return true;
            }

            value = null;
            return false;
        }

        public string Get(string key, string fallback = null)
        {
            return TryGet(key, out string value)
                ? value
                : fallback ?? key;
        }

        public string Format(string key, params object[] arguments)
        {
            string value = Get(key);
            CultureInfo culture;

            try
            {
                culture = CultureInfo.GetCultureInfo(CurrentLocale);
            }
            catch (CultureNotFoundException)
            {
                culture = CultureInfo.InvariantCulture;
            }

            return string.Format(
                culture,
                value,
                arguments ?? Array.Empty<object>());
        }

        private string RequireKnownLocale(
            string locale,
            string parameterName)
        {
            if (string.IsNullOrWhiteSpace(locale) ||
                !_tables.ContainsKey(locale.Trim()))
            {
                throw new ArgumentException(
                    $"Locale '{locale}' is not registered.",
                    parameterName);
            }

            foreach (string registered in _tables.Keys)
            {
                if (string.Equals(
                        registered,
                        locale.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                {
                    return registered;
                }
            }

            throw new InvalidOperationException("Locale lookup failed unexpectedly.");
        }

        private static IReadOnlyDictionary<string, string> CopyEntries(
            LocalizationTable table)
        {
            Dictionary<string, string> result =
                new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (KeyValuePair<string, string> entry in table.Entries)
            {
                string key = RequireKey(entry.Key);

                if (result.ContainsKey(key))
                {
                    throw new InvalidOperationException(
                        $"Locale '{table.Locale}' contains duplicate key '{key}'.");
                }

                result.Add(key, entry.Value ?? string.Empty);
            }

            return result;
        }

        private static string RequireKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Localization key cannot be empty.",
                    nameof(key));
            }

            return key.Trim();
        }
    }
}
