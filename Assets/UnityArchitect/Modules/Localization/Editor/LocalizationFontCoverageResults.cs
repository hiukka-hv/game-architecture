using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityArchitect.Systems.Localization;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal sealed class LocalizationFontCoverageLocaleResult
    {
        public string Locale { get; }
        public int CharacterCount { get; }
        public IReadOnlyList<int> MissingCodePoints { get; }
        public IReadOnlyList<string> AffectedKeys { get; }

        public bool IsReady => MissingCodePoints.Count == 0;

        public LocalizationFontCoverageLocaleResult(
            string locale,
            int characterCount,
            IReadOnlyList<int> missingCodePoints,
            IReadOnlyList<string> affectedKeys)
        {
            Locale = locale;
            CharacterCount = characterCount;
            MissingCodePoints = missingCodePoints;
            AffectedKeys = affectedKeys;
        }
    }

    internal sealed class LocalizationFontCoverageReport
    {
        public IReadOnlyList<LocalizationFontCoverageLocaleResult> Locales
        {
            get;
        }

        public bool FallbacksApplied { get; }

        public bool IsReady
        {
            get
            {
                if (!FallbacksApplied)
                {
                    return false;
                }

                for (int index = 0; index < Locales.Count; index++)
                {
                    if (!Locales[index].IsReady)
                    {
                        return false;
                    }
                }
                return true;
            }
        }

        public LocalizationFontCoverageReport(
            IReadOnlyList<LocalizationFontCoverageLocaleResult> locales,
            bool fallbacksApplied)
        {
            Locales = locales;
            FallbacksApplied = fallbacksApplied;
        }
    }

    internal sealed class LocalizationFontPopulationResult
    {
        public int UniqueCharacterCount { get; }
        public int AddedGlyphCount { get; }
        public IReadOnlyList<string> ChangedFontNames { get; }

        public LocalizationFontPopulationResult(
            int uniqueCharacterCount,
            int addedGlyphCount,
            IReadOnlyList<string> changedFontNames)
        {
            UniqueCharacterCount = uniqueCharacterCount;
            AddedGlyphCount = addedGlyphCount;
            ChangedFontNames = changedFontNames;
        }
    }
}
