using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using UnityArchitect.Core.Async;

namespace UnityArchitect.Systems.Localization
{
    // Locale data is immutable: every lookup reads one LocaleSet snapshot, and adding or replacing a table publishes a
    // new snapshot, so lookups stay lock-free and never mix two tables.
    internal sealed class LocalizationService : ILocalizationService, ILocalizationCatalog
    {
        private readonly object _gate = new object();
        private readonly ILocalizationMissingKeyObserver _missingKeyObserver;
        private readonly HashSet<string> _reportedMissingKeys = new HashSet<string>(StringComparer.Ordinal);
        private readonly Queue<string> _pendingLocales = new Queue<string>();
        private LocaleSet _locales;
        private string _currentLocale;
        private string _fallbackLocale;
        private bool _isPublishingLocales;

        public string CurrentLocale => Volatile.Read(ref _locales).Require(Volatile.Read(ref _currentLocale)).Locale;

        public string FallbackLocale => Volatile.Read(ref _fallbackLocale);

        public IReadOnlyList<string> AvailableLocales => Volatile.Read(ref _locales).Available;

        public event Action<string> LocaleChanged;

        public LocalizationService(
            IReadOnlyList<LocalizationTable> tables,
            string defaultLocale,
            string fallbackLocale,
            ILocalizationMissingKeyObserver missingKeyObserver = null)
        {
            if (tables == null)
            {
                throw new ArgumentNullException(nameof(tables));
            }

            _missingKeyObserver = missingKeyObserver;
            var states = new List<LocaleState>(tables.Count);

            for (int index = 0; index < tables.Count; index++)
            {
                LocalizationTable table = tables[index]
                    ?? throw new InvalidOperationException("Localization table collection contains null.");
                LocaleState state = new LocaleState(table);

                foreach (LocaleState existing in states)
                {
                    if (string.Equals(existing.Locale, state.Locale, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException($"Locale '{state.Locale}' is registered more than once.");
                    }
                }

                states.Add(state);
            }

            if (states.Count == 0)
            {
                throw new InvalidOperationException("At least one localization table is required.");
            }

            _locales = new LocaleSet(states);
            _currentLocale = _locales.Require(defaultLocale, nameof(defaultLocale)).Locale;
            _fallbackLocale = _locales.Require(
                string.IsNullOrWhiteSpace(fallbackLocale) ? _currentLocale : fallbackLocale,
                nameof(fallbackLocale)).Locale;
        }

        public void SetLocale(string locale)
        {
            bool shouldPublish;

            lock (_gate)
            {
                LocaleState resolved = _locales.Require(locale, nameof(locale));

                if (string.Equals(_currentLocale, resolved.Locale, StringComparison.Ordinal))
                {
                    return;
                }

                Volatile.Write(ref _currentLocale, resolved.Locale);
                shouldPublish = EnqueueLocaleLocked(resolved.Locale);
            }

            PublishPendingLocales(shouldPublish);
        }

        public void AddOrReplaceTable(LocalizationTable table)
        {
            if (table == null)
            {
                throw new ArgumentNullException(nameof(table));
            }

            bool shouldPublish = false;

            lock (_gate)
            {
                LocaleSet updated = _locales.With(new LocaleState(table));
                Volatile.Write(ref _locales, updated);

                if (string.Equals(_currentLocale, updated.Require(table.Locale).Locale, StringComparison.Ordinal))
                {
                    shouldPublish = EnqueueLocaleLocked(_currentLocale);
                }
            }

            PublishPendingLocales(shouldPublish);
        }

        public string GetDisplayName(string locale)
        {
            return Volatile.Read(ref _locales).Require(locale, nameof(locale)).DisplayName;
        }

        public bool TryGet(string key, out string value)
        {
            key = RequireKey(key);
            LocaleSet locales = Volatile.Read(ref _locales);
            LocaleState state = locales.Require(Volatile.Read(ref _currentLocale));
            return TryGet(locales, state, key, out value);
        }

        public string Get(string key, string fallback = null)
        {
            key = RequireKey(key);
            LocaleSet locales = Volatile.Read(ref _locales);
            LocaleState state = locales.Require(Volatile.Read(ref _currentLocale));
            return TryGet(locales, state, key, out string value)
                ? value
                : fallback ?? key;
        }

        public string Format(string key, params object[] arguments)
        {
            key = RequireKey(key);
            LocaleSet locales = Volatile.Read(ref _locales);
            LocaleState state = locales.Require(Volatile.Read(ref _currentLocale));
            string value = TryGet(locales, state, key, out string localized)
                ? localized
                : key;

            try
            {
                return string.Format(state.Culture, value, arguments ?? Array.Empty<object>());
            }
            catch (FormatException exception)
            {
                throw new FormatException(
                    $"Localization value for key '{key}' in locale '{state.Locale}' has an invalid composite format.",
                    exception);
            }
        }

        // Order: the current locale, its language ("pt-BR" then "pt"), then the fallback locale.
        private bool TryGet(LocaleSet locales, LocaleState state, string key, out string value)
        {
            if (state.Entries.TryGetValue(key, out value))
            {
                return true;
            }

            LocaleState parent = locales.FindParent(state);
            if (parent != null && parent.Entries.TryGetValue(key, out value))
            {
                return true;
            }

            LocaleState fallback = locales.Require(Volatile.Read(ref _fallbackLocale));
            if (!ReferenceEquals(state, fallback) && fallback.Entries.TryGetValue(key, out value))
            {
                return true;
            }

            ReportMissing(key, state.Locale);
            value = null;
            return false;
        }

        private void ReportMissing(string key, string locale)
        {
            if (_missingKeyObserver == null)
            {
                return;
            }

            lock (_reportedMissingKeys)
            {
                if (!_reportedMissingKeys.Add(key))
                {
                    return;
                }
            }

            try
            {
                _missingKeyObserver.KeyMissing(key, locale);
            }
            catch
            {
                // Diagnostics must never change lookup results.
            }
        }

        private bool EnqueueLocaleLocked(string locale)
        {
            if (LocaleChanged == null)
            {
                return false;
            }

            _pendingLocales.Enqueue(locale);

            if (_isPublishingLocales)
            {
                return false;
            }

            _isPublishingLocales = true;
            return true;
        }

        // Concurrent and re-entrant changes queue behind the active drain so subscribers see them in commit order.
        // A failing subscriber is reported without stopping the others or failing the caller, since the locale has
        // already changed.
        private void PublishPendingLocales(bool shouldPublish)
        {
            if (!shouldPublish)
            {
                return;
            }

            while (true)
            {
                string locale;
                Action<string> handlers;

                lock (_gate)
                {
                    if (_pendingLocales.Count == 0)
                    {
                        _isPublishingLocales = false;
                        break;
                    }

                    locale = _pendingLocales.Dequeue();
                    handlers = LocaleChanged;
                }

                SafeEventInvoker.InvokeSafely(handlers, locale);
            }
        }

        private static string RequireKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Localization key cannot be empty.", nameof(key));
            }

            return key.Trim();
        }

        private sealed class LocaleSet
        {
            private readonly Dictionary<string, LocaleState> _byLocale;

            public IReadOnlyList<string> Available { get; }

            public LocaleSet(IReadOnlyList<LocaleState> states)
            {
                _byLocale = new Dictionary<string, LocaleState>(StringComparer.OrdinalIgnoreCase);
                string[] available = new string[states.Count];

                for (int index = 0; index < states.Count; index++)
                {
                    _byLocale.Add(states[index].Locale, states[index]);
                    available[index] = states[index].Locale;
                }

                Available = Array.AsReadOnly(available);
            }

            public LocaleState Require(string locale, string parameterName = null)
            {
                if (string.IsNullOrWhiteSpace(locale) || !_byLocale.TryGetValue(locale.Trim(), out LocaleState state))
                {
                    throw new ArgumentException($"Locale '{locale}' is not registered.", parameterName);
                }

                return state;
            }

            public LocaleState FindParent(LocaleState state)
            {
                string parent = state.Culture.Parent.Name;
                return !string.IsNullOrEmpty(parent) && _byLocale.TryGetValue(parent, out LocaleState found)
                    ? found
                    : null;
            }

            // Replaces the table of an existing locale in place, or appends a new locale.
            public LocaleSet With(LocaleState replacement)
            {
                var states = new List<LocaleState>(Available.Count + 1);
                bool replaced = false;

                foreach (string locale in Available)
                {
                    LocaleState existing = _byLocale[locale];

                    if (string.Equals(existing.Locale, replacement.Locale, StringComparison.OrdinalIgnoreCase))
                    {
                        states.Add(replacement);
                        replaced = true;
                    }
                    else
                    {
                        states.Add(existing);
                    }
                }

                if (!replaced)
                {
                    states.Add(replacement);
                }

                return new LocaleSet(states);
            }
        }

        private sealed class LocaleState
        {
            public string Locale { get; }

            public IReadOnlyDictionary<string, string> Entries { get; }

            public CultureInfo Culture { get; }

            public string DisplayName { get; }

            public LocaleState(LocalizationTable table)
            {
                Locale = table.Locale;
                Entries = table.Entries;
                Culture = ResolveCulture(table.Locale);
                DisplayName = table.DisplayName ?? NativeName(Culture, table.Locale);
            }

            private static CultureInfo ResolveCulture(string locale)
            {
                try
                {
                    return CultureInfo.GetCultureInfo(locale);
                }
                catch (CultureNotFoundException)
                {
                    return CultureInfo.InvariantCulture;
                }
            }

            private static string NativeName(CultureInfo culture, string locale)
            {
                if (ReferenceEquals(culture, CultureInfo.InvariantCulture) || string.IsNullOrEmpty(culture.NativeName))
                {
                    return locale;
                }

                string name = culture.NativeName;
                return char.ToUpper(name[0], culture) + name.Substring(1);
            }
        }
    }
}
