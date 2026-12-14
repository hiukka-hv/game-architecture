using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal static partial class UINavigationCatalogEditorUtility
    {
        public static List<string> ValidateCatalog(UINavigationCatalog catalog)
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

                if (!TryResolveAddressableEntry(settings, entry.ResourceKey, out AddressableAssetEntry _))
                {
                    errors.Add(
                        $"'{entry.DisplayName}' resource " +
                        $"'{entry.ResourceKey}' is not Addressable.");
                    continue;
                }

                if (!TryLoadTarget(
                        entry.ResourceKey,
                        out GameObject _,
                        out UnityUINavigationPopup target,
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
                        $"{entry.Layer}, but its UnityUINavigationPopup " +
                        $"uses {target.Layer}.");
                }
            }

            ValidateProjectWideIds(catalog, errors);
            return errors;
        }

        private static void ValidateProjectWideIds(UINavigationCatalog current, List<string> errors)
        {
            Dictionary<string, UINavigationCatalog> owners =
                new Dictionary<string, UINavigationCatalog>(StringComparer.Ordinal);
            Dictionary<string, UINavigationCatalog> resourceOwners =
                new Dictionary<string, UINavigationCatalog>(StringComparer.Ordinal);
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
                        string.IsNullOrWhiteSpace(entry.Route))
                    {
                        continue;
                    }

                    string key = $"{(int)entry.Layer}:{entry.Route}";

                    if (owners.TryGetValue(
                            key,
                            out UINavigationCatalog owner) &&
                        (owner == current || catalog == current))
                    {
                        errors.Add(
                            $"Route '{entry.Route}' ({entry.Layer}) is " +
                            "shared by " +
                            $"catalogs '{owner.name}' and '{catalog.name}'.");
                    }
                    else
                    {
                        owners[key] = catalog;
                    }

                    if (string.IsNullOrWhiteSpace(entry.ResourceKey))
                    {
                        continue;
                    }

                    string resourceKey = entry.ResourceKey;
                    AddressableAssetSettings settings =
                        AddressableAssetSettingsDefaultObject.Settings;
                    if (TryResolveAddressableEntry(settings, resourceKey, out AddressableAssetEntry addressableEntry))
                    {
                        resourceKey = addressableEntry.guid;
                    }

                    if (resourceOwners.TryGetValue(
                            resourceKey,
                            out UINavigationCatalog resourceOwner) &&
                        (resourceOwner == current || catalog == current))
                    {
                        errors.Add(
                            $"Addressable popup '{entry.ResourceKey}' is " +
                            $"shared by catalogs '{resourceOwner.name}' and " +
                            $"'{catalog.name}'. Each prefab must have one " +
                            "catalog owner.");
                    }
                    else
                    {
                        resourceOwners[resourceKey] = catalog;
                    }
                }
            }
        }

        internal static bool TryResolveAddressableEntry(
            AddressableAssetSettings settings,
            string resourceKey,
            out AddressableAssetEntry result)
        {
            result = null;
            if (settings == null || string.IsNullOrWhiteSpace(resourceKey))
            {
                return false;
            }

            result = settings.FindAssetEntry(resourceKey);
            if (result != null)
            {
                return true;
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
                    if (entry != null && string.Equals(entry.address, resourceKey, StringComparison.Ordinal))
                    {
                        result = entry;
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool TryLoadTarget(
            string resourceKey,
            out GameObject prefab,
            out UnityUINavigationPopup target,
            out string error)
        {
            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            TryResolveAddressableEntry(settings, resourceKey, out AddressableAssetEntry entry);
            string path = entry == null
                ? string.Empty
                : AssetDatabase.GUIDToAssetPath(entry.guid);
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            target = null;

            if (prefab == null)
            {
                error = $"resource '{resourceKey}' is not a prefab.";
                return false;
            }

            UnityUINavigationPopup[] targets =
                prefab.GetComponentsInChildren<UnityUINavigationPopup>(true);

            if (targets.Length != 1)
            {
                error =
                    $"prefab must contain exactly one " +
                    $"UnityUINavigationPopup, but found {targets.Length}.";
                return false;
            }

            target = targets[0];
            error = null;
            return true;
        }
    }
}
