using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Localization;

namespace Game.Debugging
{
    internal sealed class LocalizationDebugPageProvider :
        IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private string _key = "debug.greeting";

        public string Id => "localization";
        public string DisplayName => "Localization";
        public int Order => 25;

        public LocalizationDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Locale")
                .Value("Current", GetCurrentLocale)
                .Value("Fallback", GetFallbackLocale)
                .Value("Available", GetAvailableLocales)
                .Button("Previous Locale", SelectPreviousLocaleAsync)
                .Button("Next Locale", SelectNextLocaleAsync)
                .Button("Use Fallback Locale", SelectFallbackLocaleAsync)
                .Header("Lookup")
                .TextField(
                    "Key",
                    () => _key,
                    value => _key = value.Trim(),
                    "debug.greeting")
                .Value("Found", GetFoundState)
                .Value("Resolved Value", GetLocalizedValue)
                .Value("Format Preview ({0}=3)", GetFormatPreview)
                .Build();
        }

        private string GetCurrentLocale()
        {
            return GetLocalization()?.CurrentLocale ?? "Unavailable";
        }

        private string GetFallbackLocale()
        {
            return GetLocalization()?.FallbackLocale ?? "Unavailable";
        }

        private string GetAvailableLocales()
        {
            ILocalizationService localization = GetLocalization();
            return localization == null
                ? "Unavailable"
                : string.Join(", ", localization.AvailableLocales);
        }

        private string GetFoundState()
        {
            ILocalizationService localization = GetLocalization();
            if (localization == null)
            {
                return "Unavailable";
            }

            return string.IsNullOrWhiteSpace(_key)
                ? "Key is empty"
                : localization.TryGet(_key, out _).ToString();
        }

        private string GetLocalizedValue()
        {
            ILocalizationService localization = GetLocalization();
            if (localization == null)
            {
                return "Unavailable";
            }

            return string.IsNullOrWhiteSpace(_key)
                ? "Key is empty"
                : localization.Get(_key);
        }

        private string GetFormatPreview()
        {
            ILocalizationService localization = GetLocalization();
            if (localization == null)
            {
                return "Unavailable";
            }

            if (string.IsNullOrWhiteSpace(_key))
            {
                return "Key is empty";
            }

            try
            {
                return localization.Format(_key, 3);
            }
            catch (FormatException exception)
            {
                return exception.Message;
            }
        }

        private Task SelectPreviousLocaleAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            SelectRelativeLocale(-1);
            return Task.CompletedTask;
        }

        private Task SelectNextLocaleAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            SelectRelativeLocale(1);
            return Task.CompletedTask;
        }

        private Task SelectFallbackLocaleAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ILocalizationService localization =
                _services.Get<ILocalizationService>();
            localization.SetLocale(localization.FallbackLocale);
            return Task.CompletedTask;
        }

        private void SelectRelativeLocale(int offset)
        {
            ILocalizationService localization =
                _services.Get<ILocalizationService>();
            int current = 0;

            for (int index = 0;
                 index < localization.AvailableLocales.Count;
                 index++)
            {
                if (!string.Equals(
                        localization.AvailableLocales[index],
                        localization.CurrentLocale,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                current = index;
                break;
            }

            int count = localization.AvailableLocales.Count;
            int next = (current + offset + count) % count;
            localization.SetLocale(localization.AvailableLocales[next]);
        }

        private ILocalizationService GetLocalization()
        {
            return _services.TryGet<ILocalizationService>();
        }
    }
}
