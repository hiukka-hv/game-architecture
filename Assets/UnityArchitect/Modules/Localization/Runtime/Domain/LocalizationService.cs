using System;
using System.Collections.Generic;
using System.Globalization;

namespace UnityArchitect.Systems.Localization
{
    internal sealed class LocalizationService : ILocalizationService
    {
        private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _tables;
        private readonly string _fallbackLocale;
        private readonly IReadOnlyList<string> _availableLocales;

        public string CurrentLocale { get; private set; }
        public string FallbackLocale => _fallbackLocale;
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

                _tables.Add(table.Locale, table.Entries);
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

            string[] availableLocales = new string[_tables.Count];
            _tables.Keys.CopyTo(availableLocales, 0);
            Array.Sort(availableLocales, StringComparer.OrdinalIgnoreCase);
            _availableLocales = Array.AsReadOnly(availableLocales);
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

            try
            {
                return string.Format(
                    culture,
                    value,
                    arguments ?? Array.Empty<object>());
            }
            catch (FormatException exception)
            {
                throw new FormatException(
                    $"Localization value for key '{key}' in locale " +
                    $"'{CurrentLocale}' has an invalid composite format.",
                    exception);
            }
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
