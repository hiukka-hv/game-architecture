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
            if (catalog.Count == 0)
            {
                issues.Add($"Level catalog '{catalog.name}' has no levels.");
                return;
            }

            var serialized = new SerializedObject(catalog);
            int loopFrom = serialized.FindProperty("loopFrom").intValue;
            if (loopFrom > catalog.Count)
            {
                issues.Add($"Loop From {loopFrom} is past the last level ({catalog.Count}).");
            }

            Dictionary<string, AddressableAssetEntry> entries = AddressableEntries();
            var seen = new HashSet<string>(StringComparer.Ordinal);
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
                    issues.Add($"Level {number}: '{address}' is not an Addressable address.");
                    continue;
                }

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(entry.AssetPath);
                if (prefab == null)
                {
                    issues.Add($"Level {number}: '{address}' is not a prefab.");
                    continue;
                }

                foreach (Type type in required.Where(type => prefab.GetComponentInChildren(type, true) == null))
                {
                    issues.Add($"Level {number}: '{prefab.name}' has no {type.Name}.");
                }
            }
        }

        private static Dictionary<string, AddressableAssetEntry> AddressableEntries()
        {
            var entries = new Dictionary<string, AddressableAssetEntry>(StringComparer.Ordinal);
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                return entries;
            }

            foreach (AddressableAssetEntry entry in settings.groups.Where(group => group != null)
                .SelectMany(group => group.entries))
            {
                entries[entry.address] = entry;
            }

            return entries;
        }
    }
}
