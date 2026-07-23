using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Localization
{
    public interface ILocalizationService
    {
        string CurrentLocale { get; }

        string FallbackLocale { get; }

        IReadOnlyList<string> AvailableLocales { get; }

        event Action<string> LocaleChanged;

        void SetLocale(string locale);

        bool TryGet(string key, out string value);

        string Get(string key, string fallback = null);

        string Format(string key, params object[] arguments);
    }
}
