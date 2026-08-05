using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    [InitializeOnLoad]
    internal static class UINavigationCatalogEditorUtility
    {
        private static readonly Dictionary<Type, PopupOption[]>
            PopupOptionCache = new Dictionary<Type, PopupOption[]>();

        static UINavigationCatalogEditorUtility()
        {
            EditorApplication.projectChanged += InvalidateCache;
        }

        public static PopupOption[] GetPopupOptions(
            Type requiredTargetType)
        {
            Type cacheKey = requiredTargetType
                ?? typeof(UnityUINavigationScreen);

            if (PopupOptionCache.TryGetValue(
                    cacheKey,
                    out PopupOption[] cached))
            {
                return cached;
            }

            if (!typeof(UnityUINavigationScreen).IsAssignableFrom(cacheKey))
            {
                cached = Array.Empty<PopupOption>();
                PopupOptionCache.Add(cacheKey, cached);
                return cached;
            }

            List<PopupOption> options = new List<PopupOption>();
            string[] catalogGuids =
                AssetDatabase.FindAssets("t:UINavigationCatalog");
            Array.Sort(catalogGuids, StringComparer.Ordinal);

            for (int catalogIndex = 0;
                 catalogIndex < catalogGuids.Length;
                 catalogIndex++)
            {
                string catalogPath = AssetDatabase.GUIDToAssetPath(
                    catalogGuids[catalogIndex]);
                UINavigationCatalog catalog =
                    AssetDatabase.LoadAssetAtPath<UINavigationCatalog>(
                        catalogPath);

                if (catalog == null)
                {
                    continue;
                }

                for (int entryIndex = 0;
                     entryIndex < catalog.Entries.Count;
                     entryIndex++)
                {
                    UINavigationCatalogEntry entry =
                        catalog.Entries[entryIndex];

                    if (entry == null ||
                        entry.Layer != UINavigationLayer.Popup ||
                        !TryLoadTarget(
                            entry.ResourceKey,
                            out GameObject prefab,
                            out UnityUINavigationScreen target,
                            out string _) ||
                        target.Layer != UINavigationLayer.Popup)
                    {
                        continue;
                    }

                    if (!cacheKey.IsAssignableFrom(target.GetType()))
                    {
                        continue;
                    }

                    options.Add(
                        new PopupOption(
                            entry.Id,
                            $"{catalog.name}/{entry.DisplayName}",
                            prefab));
                }
            }

            options.Sort(
                (left, right) => string.Compare(
                    left.Label,
                    right.Label,
                    StringComparison.OrdinalIgnoreCase));
            cached = options.ToArray();
            PopupOptionCache.Add(cacheKey, cached);
            return cached;
        }

        public static int SyncAddressablePopups(
            SerializedObject serializedCatalog,
            List<string> warnings)
        {
            if (serializedCatalog == null)
            {
                throw new ArgumentNullException(nameof(serializedCatalog));
            }

            if (warnings == null)
            {
                throw new ArgumentNullException(nameof(warnings));
            }

            SerializedProperty entries =
                serializedCatalog.FindProperty("entries");
            HashSet<string> existingResourceKeys =
                new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < entries.arraySize; index++)
            {
                string resourceKey = entries
                    .GetArrayElementAtIndex(index)
                    .FindPropertyRelative("resourceKey")
                    .stringValue;

                if (!string.IsNullOrWhiteSpace(resourceKey))
                {
                    existingResourceKeys.Add(resourceKey);
                }
            }

            List<AddressablePopup> popups =
                FindAddressablePopups(warnings);
            int added = 0;

            for (int index = 0; index < popups.Count; index++)
            {
                AddressablePopup popup = popups[index];

                if (!existingResourceKeys.Add(popup.ResourceKey))
                {
                    continue;
                }

                int newIndex = entries.arraySize;
                entries.InsertArrayElementAtIndex(newIndex);
                SerializedProperty entry =
                    entries.GetArrayElementAtIndex(newIndex);
                entry.FindPropertyRelative("id").stringValue =
                    Guid.NewGuid().ToString("N");
                entry.FindPropertyRelative("displayName").stringValue =
                    ObjectNames.NicifyVariableName(popup.Prefab.name);
                entry.FindPropertyRelative("resourceKey").stringValue =
                    popup.ResourceKey;
                entry.FindPropertyRelative("loadPolicy").enumValueIndex =
                    (int)UINavigationLoadPolicy.KeepAlive;
                entry.FindPropertyRelative("preload").boolValue = false;
                added++;
            }

            if (added > 0)
            {
                serializedCatalog.ApplyModifiedProperties();
                EditorUtility.SetDirty(serializedCatalog.targetObject);
                AssetDatabase.SaveAssets();
                InvalidateCache();
            }

            return added;
        }

        public static List<string> ValidateCatalog(
            UINavigationCatalog catalog)
        {
            List<string> errors = new List<string>();

            try
            {
                catalog.Validate();
            }
            catch (Exception exception)
            {
                errors.Add(exception.Message);
            }

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;

            if (settings == null)
            {
                errors.Add("AddressableAssetSettings is not configured.");
                return errors;
            }

            for (int index = 0;
                 index < catalog.Entries.Count;
                 index++)
            {
                UINavigationCatalogEntry entry = catalog.Entries[index];

                if (entry == null)
                {
                    continue;
                }

                AddressableAssetEntry addressableEntry =
                    settings.FindAssetEntry(entry.ResourceKey);

                if (addressableEntry == null)
                {
                    errors.Add(
                        $"'{entry.DisplayName}' resource " +
                        $"'{entry.ResourceKey}' is not Addressable.");
                    continue;
                }

                if (!TryLoadTarget(
                        entry.ResourceKey,
                        out GameObject _,
                        out UnityUINavigationScreen target,
                        out string error))
                {
                    errors.Add(
                        $"'{entry.DisplayName}': {error}");
                    continue;
                }

                if (target.Layer != entry.Layer)
                {
                    errors.Add(
                        $"'{entry.DisplayName}' is cataloged as " +
                        $"{entry.Layer}, but its UnityUINavigationScreen " +
                        $"uses {target.Layer}.");
                }
            }

            ValidateProjectWideIds(catalog, errors);
            return errors;
        }

        public static void InvalidateCache()
        {
            PopupOptionCache.Clear();
        }

        public static GameObject LoadPrefab(string resourceKey)
        {
            if (string.IsNullOrWhiteSpace(resourceKey))
            {
                return null;
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(
                AssetDatabase.GUIDToAssetPath(resourceKey));
        }

        private static List<AddressablePopup> FindAddressablePopups(
            List<string> warnings)
        {
            List<AddressablePopup> result =
                new List<AddressablePopup>();
            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;

            if (settings == null)
            {
                warnings.Add(
                    "AddressableAssetSettings is not configured.");
                return result;
            }

            IReadOnlyList<AddressableAssetGroup> groups = settings.groups;

            for (int groupIndex = 0;
                 groupIndex < groups.Count;
                 groupIndex++)
            {
                AddressableAssetGroup group = groups[groupIndex];

                if (group == null)
                {
                    continue;
                }

                foreach (AddressableAssetEntry entry in group.entries)
                {
                    if (entry == null || entry.IsFolder)
                    {
                        continue;
                    }

                    GameObject prefab =
                        AssetDatabase.LoadAssetAtPath<GameObject>(
                            AssetDatabase.GUIDToAssetPath(entry.guid));

                    if (prefab == null)
                    {
                        continue;
                    }

                    UnityUINavigationScreen[] targets =
                        prefab.GetComponentsInChildren<
                            UnityUINavigationScreen>(true);

                    if (targets.Length == 0)
                    {
                        continue;
                    }

                    if (targets.Length != 1)
                    {
                        warnings.Add(
                            $"Skipped '{entry.address}': prefab contains " +
                            $"{targets.Length} UnityUINavigationScreen " +
                            "components; exactly one is required.");
                        continue;
                    }

                    UnityUINavigationScreen target = targets[0];

                    if (target.Layer != UINavigationLayer.Popup)
                    {
                        continue;
                    }

                    result.Add(
                        new AddressablePopup(entry.guid, prefab));
                }
            }

            result.Sort(
                (left, right) => string.Compare(
                    left.Prefab.name,
                    right.Prefab.name,
                    StringComparison.OrdinalIgnoreCase));
            return result;
        }

        private static bool TryLoadTarget(
            string resourceKey,
            out GameObject prefab,
            out UnityUINavigationScreen target,
            out string error)
        {
            string path = AssetDatabase.GUIDToAssetPath(resourceKey);
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            target = null;

            if (prefab == null)
            {
                error = $"resource '{resourceKey}' is not a prefab.";
                return false;
            }

            UnityUINavigationScreen[] targets =
                prefab.GetComponentsInChildren<UnityUINavigationScreen>(true);

            if (targets.Length != 1)
            {
                error =
                    $"prefab must contain exactly one " +
                    $"UnityUINavigationScreen, but found {targets.Length}.";
                return false;
            }

            target = targets[0];
            error = null;
            return true;
        }

        private static void ValidateProjectWideIds(
            UINavigationCatalog current,
            List<string> errors)
        {
            Dictionary<string, UINavigationCatalog> owners =
                new Dictionary<string, UINavigationCatalog>(
                    StringComparer.Ordinal);
            string[] catalogGuids =
                AssetDatabase.FindAssets("t:UINavigationCatalog");

            for (int catalogIndex = 0;
                 catalogIndex < catalogGuids.Length;
                 catalogIndex++)
            {
                UINavigationCatalog catalog =
                    AssetDatabase.LoadAssetAtPath<UINavigationCatalog>(
                        AssetDatabase.GUIDToAssetPath(
                            catalogGuids[catalogIndex]));

                if (catalog == null)
                {
                    continue;
                }

                for (int entryIndex = 0;
                     entryIndex < catalog.Entries.Count;
                     entryIndex++)
                {
                    UINavigationCatalogEntry entry =
                        catalog.Entries[entryIndex];

                    if (entry == null ||
                        string.IsNullOrWhiteSpace(entry.Id))
                    {
                        continue;
                    }

                    string key = $"{(int)entry.Layer}:{entry.Id}";

                    if (owners.TryGetValue(
                            key,
                            out UINavigationCatalog owner) &&
                        (owner == current || catalog == current))
                    {
                        errors.Add(
                            $"ID '{entry.Id}' ({entry.Layer}) is shared by " +
                            $"catalogs '{owner.name}' and '{catalog.name}'.");
                    }
                    else
                    {
                        owners[key] = catalog;
                    }
                }
            }
        }

        internal readonly struct PopupOption
        {
            public string Id { get; }
            public string Label { get; }
            public GameObject Prefab { get; }

            public PopupOption(
                string id,
                string label,
                GameObject prefab)
            {
                Id = id;
                Label = label;
                Prefab = prefab;
            }
        }

        private readonly struct AddressablePopup
        {
            public string ResourceKey { get; }
            public GameObject Prefab { get; }

            public AddressablePopup(
                string resourceKey,
                GameObject prefab)
            {
                ResourceKey = resourceKey;
                Prefab = prefab;
            }
        }
    }
}
