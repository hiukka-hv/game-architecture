using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization
{
    /// <summary>
    /// Chooses the TMP font for each locale.
    /// </summary>
    [CreateAssetMenu(
        fileName = "LocalizedFontProfile",
        menuName = "Unity Architect/Localization/Localized Font Profile")]
    public sealed class LocalizedFontProfile : ScriptableObject
    {
        [Serializable]
        private sealed class LocaleFont
        {
            public string locale = string.Empty;
            public TMP_FontAsset font = null;
        }

        [SerializeField]
        private TMP_FontAsset defaultFont;

        [SerializeField]
        private LocaleFont[] localeFonts = Array.Empty<LocaleFont>();

        public TMP_FontAsset DefaultFont => defaultFont;

        public TMP_FontAsset Resolve(string locale)
        {
            string normalized = locale?.Trim() ?? string.Empty;
            for (int index = 0; index < localeFonts.Length; index++)
            {
                LocaleFont entry = localeFonts[index];
                if (entry != null &&
                    string.Equals(
                        entry.locale?.Trim(),
                        normalized,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return entry.font ?? defaultFont;
                }
            }

            return defaultFont;
        }

        public void ValidateConfiguration()
        {
            if (defaultFont == null)
            {
                throw new InvalidOperationException(
                    $"Localized font profile '{name}' has no default font.");
            }

            HashSet<string> locales =
                new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < localeFonts.Length; index++)
            {
                LocaleFont entry = localeFonts[index];
                if (entry == null ||
                    string.IsNullOrWhiteSpace(entry.locale) ||
                    entry.font == null)
                {
                    throw new InvalidOperationException(
                        $"Localized font profile '{name}' has an invalid " +
                        $"locale font at index {index}.");
                }

                if (!locales.Add(entry.locale.Trim()))
                {
                    throw new InvalidOperationException(
                        $"Localized font profile '{name}' contains duplicate " +
                        $"locale '{entry.locale}'.");
                }
            }
        }
    }
}
