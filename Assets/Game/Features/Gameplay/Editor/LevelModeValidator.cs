using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace Game.Gameplay.Editor
{
    /// <summary>
    /// Finds authoring mistakes in a mode definition before Play Mode: catalog addresses that are blank, repeated or
    /// not Addressable, a loop start past the last level, and level prefabs without the components the mode
    /// requires. Stateless; editor main thread only.
    /// </summary>
    public static class LevelModeValidator
    {
        public static IReadOnlyList<string> Check(LevelModeDefinition definition)
        {
            var issues = new List<string>();
            if (definition == null)
            {
                return issues;
            }

            LevelCatalog catalog = definition.Levels;
            if (catalog != null)
            {
                CheckCatalog(catalog, definition.Mode?.RequiredLevelComponents ?? Array.Empty<Type>(), issues);
            }

            return issues;
        }

        private static void CheckCatalog(LevelCatalog catalog, IReadOnlyList<Type> required, List<string> issues)
        {
            var serialized = new SerializedObject(catalog);
            if (catalog.UsesAddressFormat && !CheckFormat(catalog, serialized, issues))
            {
                return;
            }

            if (catalog.Count == 0)
            {
                issues.Add($"Level catalog '{catalog.name}' has no levels.");
                return;
            }

            int loopFrom = serialized.FindProperty("loopFrom").intValue;
            if (loopFrom > catalog.Count)
            {
                issues.Add($"Loop From {loopFrom} is past the last level ({catalog.Count}).");
            }

            CheckLoopOrder(catalog, issues);

            Dictionary<string, AddressableAssetEntry> entries = AddressableEntries(out HashSet<string> shared);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var notAddressable = new List<int>();
            var missing = new Dictionary<Type, List<int>>();
            for (int number = 1; number <= catalog.Count; number++)
            {
                string address = catalog.AddressOf(number);
                if (string.IsNullOrWhiteSpace(address))
                {
                    issues.Add($"Level {number} has no address.");
                    continue;
                }

                if (!seen.Add(address))
                {
                    issues.Add($"Level {number} repeats '{address}'.");
                }

                if (!entries.TryGetValue(address, out AddressableAssetEntry entry))
                {
                    notAddressable.Add(number);
                    continue;
                }

                if (shared.Contains(address))
                {
                    issues.Add($"Level {number}: more than one asset has the address '{address}'; rename one file.");
                }

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(entry.AssetPath);
                if (prefab == null)
                {
                    issues.Add($"Level {number}: '{address}' is not a prefab.");
                    continue;
                }

                foreach (Type type in required.Where(type => prefab.GetComponentInChildren(type, true) == null))
                {
                    if (!missing.TryGetValue(type, out List<int> numbers))
                    {
                        missing[type] = numbers = new List<int>();
                    }

                    numbers.Add(number);
                }
            }

            if (notAddressable.Count > 0)
            {
                issues.Add($"{Levels(notAddressable)}: no Addressable asset at " +
                    $"'{catalog.AddressOf(notAddressable[0])}'{(notAddressable.Count > 1 ? " and the others" : "")}.");
            }

            foreach (KeyValuePair<Type, List<int>> entry in missing)
            {
                issues.Add($"{Levels(entry.Value)}: the prefab has no {entry.Key.Name}.");
            }
        }

        private static void CheckLoopOrder(LevelCatalog catalog, List<string> issues)
        {
            if (catalog.LoopOrder != LevelLoopOrder.Shuffle || !catalog.Loops)
            {
                return;
            }

            if (catalog.LoopRounds.Count == 0)
            {
                issues.Add("The loop shuffles but has no loop order; press Generate Loop Order on the catalog.");
                return;
            }

            bool outOfRange = catalog.LoopRounds.Any(round =>
                round.levels == null || round.levels.Length == 0 ||
                round.levels.Any(level => level < 1 || level > catalog.Count));
            if (outOfRange)
            {
                issues.Add($"The loop order names levels outside 1..{catalog.Count}; generate it again.");
            }
        }

        // "Level 4", or consecutive numbers as ranges: "Levels 21-30, 35".
        public static string Levels(IReadOnlyList<int> numbers)
        {
            var parts = new List<string>();
            for (int start = 0; start < numbers.Count;)
            {
                int end = start;
                while (end + 1 < numbers.Count && numbers[end + 1] == numbers[end] + 1)
                {
                    end++;
                }

                parts.Add(end == start ? numbers[start].ToString() : $"{numbers[start]}-{numbers[end]}");
                start = end + 1;
            }

            return (numbers.Count == 1 ? "Level " : "Levels ") + string.Join(", ", parts);
        }

        // A format must name each level differently, and every override must point at one level in range.
        private static bool CheckFormat(LevelCatalog catalog, SerializedObject serialized, List<string> issues)
        {
            string first;
            try
            {
                first = LevelCatalog.FormatAddress(catalog.AddressFormat, 1);
            }
            catch (FormatException)
            {
                issues.Add($"Address format '{catalog.AddressFormat}' is malformed; use {{0}} for the level number.");
                return false;
            }

            if (first == LevelCatalog.FormatAddress(catalog.AddressFormat, 2))
            {
                issues.Add($"Address format '{catalog.AddressFormat}' has no {{0}}, so every level gets one address.");
                return false;
            }

            SerializedProperty overrides = serialized.FindProperty("overrides");
            var levels = new HashSet<int>();
            for (int index = 0; index < overrides.arraySize; index++)
            {
                int level = overrides.GetArrayElementAtIndex(index).FindPropertyRelative("level").intValue;
                if (level < 1 || level > catalog.Count)
                {
                    issues.Add($"Override {index + 1} names level {level}, outside 1..{catalog.Count}.");
                }
                else if (!levels.Add(level))
                {
                    issues.Add($"Level {level} is overridden more than once.");
                }
            }

            return true;
        }

        // Every Addressable entry by address; addresses that more than one asset uses go to shared.
        private static Dictionary<string, AddressableAssetEntry> AddressableEntries(out HashSet<string> shared)
        {
            var entries = new Dictionary<string, AddressableAssetEntry>(StringComparer.Ordinal);
            shared = new HashSet<string>(StringComparer.Ordinal);
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                return entries;
            }

            foreach (AddressableAssetEntry entry in settings.groups.Where(group => group != null)
                .SelectMany(group => group.entries))
            {
                if (entries.ContainsKey(entry.address))
                {
                    shared.Add(entry.address);
                }

                entries[entry.address] = entry;
            }

            return entries;
        }
    }
}
