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

    internal static class LocalizationFontCoverageUtility
    {
        private const int MaxAffectedKeysPerLocale = 12;

        public static LocalizationFontCoverageProfile FindProfile(LocalizationConfig config)
        {
            if (config == null)
            {
                return null;
            }

            string[] guids = AssetDatabase.FindAssets("t:LocalizationFontCoverageProfile");
            Array.Sort(guids, StringComparer.Ordinal);
            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                LocalizationFontCoverageProfile profile =
                    AssetDatabase.LoadAssetAtPath<
                        LocalizationFontCoverageProfile>(path);
                if (profile != null && profile.LocalizationConfig == config)
                {
                    return profile;
                }
            }
            return null;
        }

        public static LocalizationFontCoverageReport Analyze(LocalizationFontCoverageProfile profile)
        {
            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }
            if (profile.LocalizationConfig == null)
            {
                throw new InvalidOperationException("Assign a LocalizationConfig to the font profile.");
            }
            if (profile.PrimaryFont == null)
            {
                throw new InvalidOperationException("Assign the TMP primary font used by localized text.");
            }

            IReadOnlyList<LocalizationTable> tables =
                profile.LocalizationConfig.CreateTables();
            List<LocalizationFontCoverageLocaleResult> localeResults =
                new List<LocalizationFontCoverageLocaleResult>(tables.Count);

            for (int tableIndex = 0; tableIndex < tables.Count; tableIndex++)
            {
                LocalizationTable table = tables[tableIndex];
                SortedSet<int> allCodePoints = new SortedSet<int>();
                SortedSet<int> missingCodePoints = new SortedSet<int>();
                List<string> affectedKeys = new List<string>();

                foreach (KeyValuePair<string, string> entry in table.Entries)
                {
                    bool keyHasMissingGlyph = false;
                    foreach (int codePoint in EnumerateCodePoints(entry.Value))
                    {
                        allCodePoints.Add(codePoint);
                        if (!HasCharacter(profile, codePoint))
                        {
                            missingCodePoints.Add(codePoint);
                            keyHasMissingGlyph = true;
                        }
                    }

                    if (keyHasMissingGlyph &&
                        affectedKeys.Count < MaxAffectedKeysPerLocale)
                    {
                        affectedKeys.Add(entry.Key);
                    }
                }

                foreach (int codePoint in EnumerateCodePoints(profile.ExtraRuntimeCharacters))
                {
                    allCodePoints.Add(codePoint);
                    if (!HasCharacter(profile, codePoint))
                    {
                        missingCodePoints.Add(codePoint);
                    }
                }

                localeResults.Add(
                    new LocalizationFontCoverageLocaleResult(
                        table.Locale,
                        allCodePoints.Count,
                        new List<int>(missingCodePoints),
                        affectedKeys));
            }

            return new LocalizationFontCoverageReport(localeResults, AreFallbacksApplied(profile));
        }

        public static LocalizationFontPopulationResult PopulateDynamicFonts(LocalizationFontCoverageProfile profile)
        {
            RequireUsableProfile(profile);

            SortedSet<int> uniqueCodePoints = CollectUniqueCodePoints(profile);
            var countsBefore = new Dictionary<int, int>();
            List<TMP_FontAsset> dynamicFonts = CollectDynamicFonts(profile, countsBefore);

            if (dynamicFonts.Count == 0 || uniqueCodePoints.Count == 0)
            {
                return new LocalizationFontPopulationResult(uniqueCodePoints.Count, 0, Array.Empty<string>());
            }

            Undo.RegisterCompleteObjectUndo(
                CollectDynamicUndoObjects(dynamicFonts),
                "Populate Localization Dynamic Fonts");
            RequestCharacters(profile, uniqueCodePoints, dynamicFonts);

            var changedNames = new List<string>();
            int totalAdded = CommitAddedCharacters(dynamicFonts, countsBefore, changedNames);

            if (totalAdded > 0)
            {
                AssetDatabase.SaveAssets();
            }

            return new LocalizationFontPopulationResult(uniqueCodePoints.Count, totalAdded, changedNames);
        }

        private static void RequireUsableProfile(LocalizationFontCoverageProfile profile)
        {
            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            if (profile.LocalizationConfig == null)
            {
                throw new InvalidOperationException("Assign a LocalizationConfig before checking fonts.");
            }

            if (profile.PrimaryFont == null)
            {
                throw new InvalidOperationException("Assign the TMP primary font used by localized text.");
            }
        }

        private static List<TMP_FontAsset> CollectDynamicFonts(
            LocalizationFontCoverageProfile profile,
            Dictionary<int, int> countsBefore)
        {
            List<TMP_FontAsset> chain = CollectProfileFontChain(profile);
            var dynamicFonts = new List<TMP_FontAsset>();

            for (int index = 0; index < chain.Count; index++)
            {
                TMP_FontAsset font = chain[index];

                if (!IsDynamic(font))
                {
                    continue;
                }

                dynamicFonts.Add(font);
                countsBefore[font.GetInstanceID()] = font.characterTable?.Count ?? 0;
            }

            return dynamicFonts;
        }

        /// <summary>Asks each dynamic font, in chain order, to add every character the chain cannot yet draw.</summary>
        private static void RequestCharacters(
            LocalizationFontCoverageProfile profile,
            SortedSet<int> uniqueCodePoints,
            List<TMP_FontAsset> dynamicFonts)
        {
            foreach (int codePoint in uniqueCodePoints)
            {
                if (HasCharacter(profile, codePoint))
                {
                    continue;
                }

                string value = char.ConvertFromUtf32(codePoint);

                for (int fontIndex = 0; fontIndex < dynamicFonts.Count; fontIndex++)
                {
                    if (dynamicFonts[fontIndex].HasCharacters(value, out uint[] missing, false, true) &&
                        (missing == null || missing.Length == 0))
                    {
                        break;
                    }
                }
            }
        }

        private static int CommitAddedCharacters(
            List<TMP_FontAsset> dynamicFonts,
            Dictionary<int, int> countsBefore,
            List<string> changedNames)
        {
            int totalAdded = 0;

            for (int index = 0; index < dynamicFonts.Count; index++)
            {
                TMP_FontAsset font = dynamicFonts[index];
                int before = countsBefore[font.GetInstanceID()];
                int after = font.characterTable?.Count ?? 0;

                if (after <= before)
                {
                    continue;
                }

                totalAdded += after - before;
                changedNames.Add(font.name);
                MarkDynamicFontDirty(font);
            }

            return totalAdded;
        }

        public static bool HasDynamicFonts(LocalizationFontCoverageProfile profile)
        {
            List<TMP_FontAsset> chain = CollectProfileFontChain(profile);
            for (int index = 0; index < chain.Count; index++)
            {
                if (IsDynamic(chain[index]))
                {
                    return true;
                }
            }
            return false;
        }

        public static string GetPopulationMode(TMP_FontAsset font)
        {
            if (font == null)
            {
                return "None";
            }

            return IsDynamic(font)
                ? font.atlasPopulationMode == AtlasPopulationMode.DynamicOS
                    ? "Dynamic OS"
                    : "Dynamic"
                : "Static";
        }

        public static bool TryFindMissingForKey(LocalizationFontCoverageProfile profile, string key, out string message)
        {
            message = string.Empty;
            if (profile == null ||
                profile.LocalizationConfig == null ||
                profile.PrimaryFont == null ||
                string.IsNullOrEmpty(key))
            {
                return false;
            }

            SortedSet<int> missing = new SortedSet<int>();
            IReadOnlyList<LocalizationTable> tables =
                profile.LocalizationConfig.CreateTables();
            for (int tableIndex = 0; tableIndex < tables.Count; tableIndex++)
            {
                if (!tables[tableIndex].Entries.TryGetValue(key, out string value))
                {
                    continue;
                }

                foreach (int codePoint in EnumerateCodePoints(value))
                {
                    if (!HasCharacter(profile, codePoint))
                    {
                        missing.Add(codePoint);
                    }
                }
            }

            if (missing.Count == 0)
            {
                return false;
            }

            message =
                $"Font coverage is missing {missing.Count} glyph(s) for " +
                $"'{key}': {FormatCodePoints(missing, 8)}. Open the Fonts " +
                "tab in Localization Manager.";
            return true;
        }

        public static bool AreFallbacksApplied(LocalizationFontCoverageProfile profile)
        {
            if (profile?.PrimaryFont == null)
            {
                return false;
            }

            List<TMP_FontAsset> applied =
                profile.PrimaryFont.fallbackFontAssetTable;
            for (int index = 0; index < profile.FallbackFonts.Count; index++)
            {
                TMP_FontAsset fallback = profile.FallbackFonts[index];
                if (fallback != null &&
                    (applied == null || !applied.Contains(fallback)))
                {
                    return false;
                }
            }
            return true;
        }

        public static void ApplyFallbacks(LocalizationFontCoverageProfile profile)
        {
            if (profile?.PrimaryFont == null)
            {
                throw new InvalidOperationException("Assign a primary TMP font before applying fallbacks.");
            }

            TMP_FontAsset primary = profile.PrimaryFont;
            Undo.RecordObject(primary, "Apply Localization Font Fallbacks");
            List<TMP_FontAsset> applied = primary.fallbackFontAssetTable;
            if (applied == null)
            {
                applied = new List<TMP_FontAsset>();
                primary.fallbackFontAssetTable = applied;
            }

            for (int index = 0; index < profile.FallbackFonts.Count; index++)
            {
                TMP_FontAsset fallback = profile.FallbackFonts[index];
                if (fallback != null &&
                    fallback != primary &&
                    !applied.Contains(fallback))
                {
                    applied.Add(fallback);
                }
            }

            EditorUtility.SetDirty(primary);
            AssetDatabase.SaveAssets();
        }

        public static string BuildCharacterSet(LocalizationFontCoverageProfile profile)
        {
            if (profile?.LocalizationConfig == null)
            {
                throw new InvalidOperationException("Assign a LocalizationConfig before exporting characters.");
            }

            SortedSet<int> codePoints = new SortedSet<int>();
            IReadOnlyList<LocalizationTable> tables =
                profile.LocalizationConfig.CreateTables();
            for (int tableIndex = 0; tableIndex < tables.Count; tableIndex++)
            {
                foreach (KeyValuePair<string, string> entry in
                         tables[tableIndex].Entries)
                {
                    foreach (int codePoint in EnumerateCodePoints(entry.Value))
                    {
                        codePoints.Add(codePoint);
                    }
                }
            }
            foreach (int codePoint in EnumerateCodePoints(profile.ExtraRuntimeCharacters))
            {
                codePoints.Add(codePoint);
            }

            StringBuilder builder = new StringBuilder();
            foreach (int codePoint in codePoints)
            {
                builder.Append(char.ConvertFromUtf32(codePoint));
            }
            return builder.ToString();
        }

        public static TMP_FontAsset CreateDynamicFontAsset(LocalizationFontCoverageProfile profile, string path)
        {
            if (profile?.DynamicSourceFont == null)
            {
                throw new InvalidOperationException("Assign a source Font (.ttf/.otf) first.");
            }
            if (string.IsNullOrEmpty(path))
            {
                throw new ArgumentException("Asset path is required.", nameof(path));
            }

            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(
                profile.DynamicSourceFont,
                90,
                9,
                GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                true);
            if (asset == null)
            {
                throw new InvalidOperationException(
                    "TMP could not create the font asset. Enable Include Font " +
                    "Data on the source font and try again.");
            }

            asset.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(asset, path);
            Texture2D[] atlases = asset.atlasTextures;
            for (int index = 0; index < atlases.Length; index++)
            {
                Texture2D atlas = atlases[index];
                if (atlas != null && !AssetDatabase.Contains(atlas))
                {
                    atlas.name = asset.name + " Atlas " + index;
                    AssetDatabase.AddObjectToAsset(atlas, asset);
                }
            }
            if (asset.material != null &&
                !AssetDatabase.Contains(asset.material))
            {
                asset.material.name = asset.name + " Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
            }
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path);
            return asset;
        }

        public static string FormatCodePoints(IEnumerable<int> codePoints, int maximum)
        {
            List<string> values = new List<string>();
            foreach (int codePoint in codePoints)
            {
                values.Add(
                    $"{char.ConvertFromUtf32(codePoint)} (U+{codePoint:X4})");
                if (values.Count >= maximum)
                {
                    break;
                }
            }
            return string.Join(", ", values);
        }

        private static bool HasCharacter(LocalizationFontCoverageProfile profile, int codePoint)
        {
            string value = char.ConvertFromUtf32(codePoint);
            if (HasCharacter(profile.PrimaryFont, value))
            {
                return true;
            }

            for (int index = 0; index < profile.FallbackFonts.Count; index++)
            {
                if (HasCharacter(profile.FallbackFonts[index], value))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasCharacter(TMP_FontAsset font, string value)
        {
            return font != null &&
                   font.HasCharacters(
                       value,
                       out uint[] missing,
                       true,
                       false) &&
                   (missing == null || missing.Length == 0);
        }

        private static SortedSet<int> CollectUniqueCodePoints(LocalizationFontCoverageProfile profile)
        {
            SortedSet<int> codePoints = new SortedSet<int>();
            IReadOnlyList<LocalizationTable> tables =
                profile.LocalizationConfig.CreateTables();
            for (int tableIndex = 0; tableIndex < tables.Count; tableIndex++)
            {
                foreach (KeyValuePair<string, string> entry in
                         tables[tableIndex].Entries)
                {
                    foreach (int codePoint in EnumerateCodePoints(entry.Value))
                    {
                        codePoints.Add(codePoint);
                    }
                }
            }

            foreach (int codePoint in EnumerateCodePoints(profile.ExtraRuntimeCharacters))
            {
                codePoints.Add(codePoint);
            }
            return codePoints;
        }

        private static List<TMP_FontAsset> CollectProfileFontChain(LocalizationFontCoverageProfile profile)
        {
            List<TMP_FontAsset> result = new List<TMP_FontAsset>();
            HashSet<int> visited = new HashSet<int>();
            if (profile == null)
            {
                return result;
            }

            AddFontAndFallbacks(profile.PrimaryFont, result, visited);
            for (int index = 0; index < profile.FallbackFonts.Count; index++)
            {
                AddFontAndFallbacks(profile.FallbackFonts[index], result, visited);
            }
            return result;
        }

        private static void AddFontAndFallbacks(
            TMP_FontAsset font,
            ICollection<TMP_FontAsset> result,
            ISet<int> visited)
        {
            if (font == null || !visited.Add(font.GetInstanceID()))
            {
                return;
            }

            result.Add(font);
            List<TMP_FontAsset> fallbacks = font.fallbackFontAssetTable;
            if (fallbacks == null)
            {
                return;
            }
            for (int index = 0; index < fallbacks.Count; index++)
            {
                AddFontAndFallbacks(fallbacks[index], result, visited);
            }
        }

        private static bool IsDynamic(TMP_FontAsset font)
        {
            return font != null &&
                   (font.atlasPopulationMode == AtlasPopulationMode.Dynamic ||
                    font.atlasPopulationMode ==
                    AtlasPopulationMode.DynamicOS);
        }

        private static UnityEngine.Object[] CollectDynamicUndoObjects(IReadOnlyList<TMP_FontAsset> fonts)
        {
            List<UnityEngine.Object> objects =
                new List<UnityEngine.Object>();
            HashSet<int> visited = new HashSet<int>();
            for (int index = 0; index < fonts.Count; index++)
            {
                TMP_FontAsset font = fonts[index];
                AddUndoObject(font, objects, visited);
                AddUndoObject(font.material, objects, visited);
                Texture2D[] atlases = font.atlasTextures;
                for (int atlasIndex = 0;
                     atlasIndex < (atlases?.Length ?? 0);
                     atlasIndex++)
                {
                    AddUndoObject(atlases[atlasIndex], objects, visited);
                }
            }
            return objects.ToArray();
        }

        private static void AddUndoObject(
            UnityEngine.Object value,
            ICollection<UnityEngine.Object> objects,
            ISet<int> visited)
        {
            if (value != null && visited.Add(value.GetInstanceID()))
            {
                objects.Add(value);
            }
        }

        private static void MarkDynamicFontDirty(TMP_FontAsset font)
        {
            EditorUtility.SetDirty(font);
            if (font.material != null)
            {
                EditorUtility.SetDirty(font.material);
            }
            Texture2D[] atlases = font.atlasTextures;
            for (int index = 0;
                 index < (atlases?.Length ?? 0);
                 index++)
            {
                if (atlases[index] != null)
                {
                    EditorUtility.SetDirty(atlases[index]);
                }
            }
        }

        private static IEnumerable<int> EnumerateCodePoints(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                yield break;
            }

            for (int index = 0; index < value.Length; index++)
            {
                char current = value[index];
                if (char.IsHighSurrogate(current) &&
                    index + 1 < value.Length &&
                    char.IsLowSurrogate(value[index + 1]))
                {
                    yield return char.ConvertToUtf32(current, value[++index]);
                }
                else if (!char.IsSurrogate(current))
                {
                    yield return current;
                }
            }
        }
    }
}
