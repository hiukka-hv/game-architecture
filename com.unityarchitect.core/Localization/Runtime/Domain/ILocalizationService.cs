using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Localization
{
    /// <summary>
    /// Looks up localized text for the current locale, with a fallback locale.
    /// </summary>
    public interface ILocalizationService
    {
        /// <summary>Gets the locale used for lookups.</summary>
        string CurrentLocale { get; }

        /// <summary>Gets the locale used when a key is missing from the current one.</summary>
        string FallbackLocale { get; }

        /// <summary>Gets every registered locale.</summary>
        IReadOnlyList<string> AvailableLocales { get; }

        /// <summary>Raised after the current locale changes.</summary>
        event Action<string> LocaleChanged;

        /// <summary>Switches the current locale; throws for an unknown locale.</summary>
        void SetLocale(string locale);

        /// <summary>Returns whether the key has a value in the current or fallback locale.</summary>
        bool TryGet(string key, out string value);

        /// <summary>Returns the value, or the fallback text, or the key itself.</summary>
        string Get(string key, string fallback = null);

        /// <summary>Returns the value formatted with the locale culture.</summary>
        string Format(string key, params object[] arguments);
    }
}
