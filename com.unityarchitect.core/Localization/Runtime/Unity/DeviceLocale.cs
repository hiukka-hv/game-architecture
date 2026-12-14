using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Localization;

namespace UnityArchitect.Platforms.Unity.Localization
{
    /// <summary>
    /// Picks the registered locale closest to the device language, for choosing the first locale before the player
    /// has made a choice. Stateless; call from the main thread because it reads <see cref="Application.systemLanguage"/>.
    /// </summary>
    public static class DeviceLocale
    {
        private static readonly Dictionary<SystemLanguage, string> CultureNames = new Dictionary<SystemLanguage, string>
        {
            { SystemLanguage.English, "en" },
            { SystemLanguage.Vietnamese, "vi" },
            { SystemLanguage.Japanese, "ja" },
            { SystemLanguage.Korean, "ko" },
            { SystemLanguage.Chinese, "zh" },
            { SystemLanguage.ChineseSimplified, "zh-Hans" },
            { SystemLanguage.ChineseTraditional, "zh-Hant" },
            { SystemLanguage.French, "fr" },
            { SystemLanguage.German, "de" },
            { SystemLanguage.Spanish, "es" },
            { SystemLanguage.Portuguese, "pt" },
            { SystemLanguage.Italian, "it" },
            { SystemLanguage.Russian, "ru" },
            { SystemLanguage.Thai, "th" },
            { SystemLanguage.Indonesian, "id" },
            { SystemLanguage.Turkish, "tr" },
            { SystemLanguage.Arabic, "ar" },
            { SystemLanguage.Polish, "pl" },
            { SystemLanguage.Dutch, "nl" },
        };

        /// <summary>The locale in <paramref name="available"/> that best matches the device language, else <paramref name="fallback"/>.</summary>
        public static string Resolve(IReadOnlyList<string> available, string fallback)
        {
            return Resolve(available, Application.systemLanguage, fallback);
        }

        public static string Resolve(IReadOnlyList<string> available, SystemLanguage language, string fallback)
        {
            string cultureName = CultureNames.TryGetValue(language, out string name) ? name : null;
            return LocalizationLocaleMatcher.Resolve(available, cultureName, fallback);
        }
    }
}
