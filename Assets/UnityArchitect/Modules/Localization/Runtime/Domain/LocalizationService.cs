using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace UnityArchitect.Systems.Localization
{
    internal sealed class LocalizationService : ILocalizationService
    {
        private readonly object _gate = new object();
        private readonly Dictionary<string, LocaleState> _locales;
        private readonly LocaleState _fallbackState;
        private readonly IReadOnlyList<string> _availableLocales;
        private readonly Queue<string> _pendingLocales =
            new Queue<string>();

        private LocaleState _currentState;
        private bool _isPublishingLocales;

        public string CurrentLocale =>
            Volatile.Read(ref _currentState).Locale;

        public string FallbackLocale => _fallbackState.Locale;

        public IReadOnlyList<string> AvailableLocales =>
            _availableLocales;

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

            _locales = new Dictionary<string, LocaleState>(
                StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < tables.Count; index++)
            {
                LocalizationTable table = tables[index]
                    ?? throw new InvalidOperationException(
                        "Localization table collection contains null.");

                LocaleState state = new LocaleState(
                    table.Locale,
                    table.Entries,
                    ResolveCulture(table.Locale));

                if (_locales.ContainsKey(state.Locale))
                {
                    throw new InvalidOperationException(
                        $"Locale '{state.Locale}' is registered more " +
                        "than once.");
                }

                _locales.Add(state.Locale, state);
            }

            if (_locales.Count == 0)
            {
                throw new InvalidOperationException(
                    "At least one localization table is required.");
            }

            _currentState = RequireKnownLocale(
                defaultLocale,
                nameof(defaultLocale));
            _fallbackState = RequireKnownLocale(
                string.IsNullOrWhiteSpace(fallbackLocale)
                    ? _currentState.Locale
                    : fallbackLocale,
                nameof(fallbackLocale));

            string[] availableLocales = new string[_locales.Count];
            _locales.Keys.CopyTo(availableLocales, 0);
            Array.Sort(
                availableLocales,
                StringComparer.OrdinalIgnoreCase);
            _availableLocales = Array.AsReadOnly(availableLocales);
        }

        public void SetLocale(string locale)
        {
            LocaleState resolved = RequireKnownLocale(
                locale,
                nameof(locale));
            bool shouldPublish;

            lock (_gate)
            {
                LocaleState current =
                    Volatile.Read(ref _currentState);

                if (ReferenceEquals(current, resolved))
                {
                    return;
                }

                Volatile.Write(ref _currentState, resolved);
                shouldPublish = EnqueueLocaleLocked(resolved.Locale);
            }

            PublishPendingLocales(shouldPublish);
        }

        public bool TryGet(string key, out string value)
        {
            key = RequireKey(key);
            LocaleState state = Volatile.Read(ref _currentState);
            return TryGet(state, key, out value);
        }

        public string Get(string key, string fallback = null)
        {
            key = RequireKey(key);
            LocaleState state = Volatile.Read(ref _currentState);

            return TryGet(state, key, out string value)
                ? value
                : fallback ?? key;
        }

        public string Format(string key, params object[] arguments)
        {
            key = RequireKey(key);
            LocaleState state = Volatile.Read(ref _currentState);
            string value = TryGet(state, key, out string localized)
                ? localized
                : key;

            try
            {
                return string.Format(
                    state.Culture,
                    value,
                    arguments ?? Array.Empty<object>());
            }
            catch (FormatException exception)
            {
                throw new FormatException(
                    $"Localization value for key '{key}' in locale " +
                    $"'{state.Locale}' has an invalid composite format.",
                    exception);
            }
        }

        private bool TryGet(
            LocaleState state,
            string key,
            out string value)
        {
            if (state.Entries.TryGetValue(key, out value))
            {
                return true;
            }

            if (!ReferenceEquals(state, _fallbackState) &&
                _fallbackState.Entries.TryGetValue(key, out value))
            {
                return true;
            }

            value = null;
            return false;
        }

        private LocaleState RequireKnownLocale(
            string locale,
            string parameterName)
        {
            if (string.IsNullOrWhiteSpace(locale) ||
                !_locales.TryGetValue(
                    locale.Trim(),
                    out LocaleState state))
            {
                throw new ArgumentException(
                    $"Locale '{locale}' is not registered.",
                    parameterName);
            }

            return state;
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

        private void PublishPendingLocales(bool shouldPublish)
        {
            if (!shouldPublish)
            {
                return;
            }

            ExceptionDispatchInfo firstFailure = null;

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

                if (handlers == null)
                {
                    continue;
                }

                Delegate[] invocationList =
                    handlers.GetInvocationList();

                for (int index = 0;
                     index < invocationList.Length;
                     index++)
                {
                    try
                    {
                        ((Action<string>)invocationList[index])
                            .Invoke(locale);
                    }
                    catch (Exception exception)
                    {
                        if (firstFailure == null)
                        {
                            firstFailure =
                                ExceptionDispatchInfo.Capture(exception);
                        }
                    }
                }
            }

            firstFailure?.Throw();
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

        private sealed class LocaleState
        {
            public string Locale { get; }
            public IReadOnlyDictionary<string, string> Entries { get; }
            public CultureInfo Culture { get; }

            public LocaleState(
                string locale,
                IReadOnlyDictionary<string, string> entries,
                CultureInfo culture)
            {
                Locale = locale;
                Entries = entries;
                Culture = culture;
            }
        }
    }
}
