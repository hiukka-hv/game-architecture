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
    internal static partial class LocalizationFontCoverageUtility
    {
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
            return CanRender(font, value);
        }

        /// <summary>
        /// A dynamic font holds no glyphs until text asks for them (and a package's font asset stays empty),
        /// so it is asked to add the glyph from its source font, as it would at runtime.
        /// </summary>
        internal static bool CanRender(TMP_FontAsset font, string value)
        {
            return font != null &&
                   font.HasCharacters(
                       value,
                       out uint[] missing,
                       true,
                       IsDynamic(font)) &&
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
