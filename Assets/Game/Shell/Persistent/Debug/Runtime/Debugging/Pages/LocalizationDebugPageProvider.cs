using System;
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

        public LocalizationDebugPageProvider(
            DebugServiceAccessor services)
        {
            _services = services
                ?? throw new ArgumentNullException(nameof(services));
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Locale")
                .Value("Current", GetCurrentLocale)
                .Value("Fallback", GetFallbackLocale)
                .Value("Available", GetAvailableLocales)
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

        private ILocalizationService GetLocalization()
        {
            return _services.TryGetApplication<ILocalizationService>();
        }
    }
}
