using System;
using System.Collections.Generic;
using System.Text;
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
        internal static PopupOption[] GetCatalogPopupOptions(UINavigationCatalog[] catalogs)
        {
            List<PopupOption> options = new List<PopupOption>();
            foreach (UINavigationCatalog catalog in catalogs)
            {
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
                            out UnityUINavigationPopup target,
                            out string _))
                    {
                        continue;
                    }

                    options.Add(
                        new PopupOption(
                            entry.Route,
                            entry.Route,
                            $"{catalog.name}  ·  " +
                            AssetDatabase.GetAssetPath(prefab),
                            prefab,
                            target,
                            catalog,
                            entryIndex,
                            entry.ResourceKey));
                }
            }

            options.Sort((left, right) => string.Compare( left.Label, right.Label, StringComparison.OrdinalIgnoreCase));
            return options.ToArray();
        }

        public static PopupOption[] GetPopupOwners(UnityUINavigationPopup target)
        {
            if (target == null)
            {
                return Array.Empty<PopupOption>();
            }

            int targetId = target.GetInstanceID();
            if (PopupOwnerCache.TryGetValue(targetId, out PopupOption[] cachedOwners))
            {
                return cachedOwners;
            }

            GameObject prefab = GetPrefabAssetRoot(target);

            if (prefab == null)
            {
                return Array.Empty<PopupOption>();
            }

            UnityUINavigationPopup assetTarget =
                prefab.GetComponentInChildren<UnityUINavigationPopup>(true);

            if (assetTarget == null)
            {
                return Array.Empty<PopupOption>();
            }

            if (!TryGetCachedPopupOptions(assetTarget.GetType(), out PopupOption[] options))
            {
                return Array.Empty<PopupOption>();
            }

            List<PopupOption> owners = new List<PopupOption>();

            for (int index = 0; index < options.Length; index++)
            {
                if (options[index].Target == assetTarget ||
                    options[index].Prefab == prefab)
                {
                    owners.Add(options[index]);
                }
            }

            cachedOwners = owners.ToArray();
            PopupOwnerCache[targetId] = cachedOwners;
            return cachedOwners;
        }

        public static int AddSelectedPopups(UINavigationCatalog catalog, List<string> warnings)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            if (warnings == null)
            {
                throw new ArgumentNullException(nameof(warnings));
            }

            List<GameObject> popups =
                FindSelectedPopupPrefabs(warnings);
            int added = 0;

            for (int index = 0; index < popups.Count; index++)
            {
                GameObject popup = popups[index];

                try
                {
                    UINavigationPopupRegistrationResult result =
                        UINavigationPopupRegistrationService.Execute(
                            new UINavigationPopupRegistrationRequest(
                                catalog,
                                popup,
                                AddressableAssetSettingsDefaultObject.Settings
                                    ?.DefaultGroup,
                                UINavigationPopupRegistrationService
                                    .BuildDefaultAddress(popup),
                                BuildDefaultPopupRoute(popup.name),
                                UINavigationLoadPolicy.KeepAlive,
                                UINavigationPreloadMode.None));

                    if (result.Added)
                    {
                        added++;
                    }
                }
                catch (InvalidOperationException exception)
                {
                    warnings.Add(
                        $"Skipped '{popup.name}': " +
                        exception.Message);
                }
            }

            return added;
        }

        public static string AppendPopupEntry(
            SerializedObject serializedCatalog,
            string route,
            string resourceKey,
            string displayName,
            UINavigationLoadPolicy loadPolicy,
            UINavigationPreloadMode preloadMode)
        {
            if (serializedCatalog == null)
            {
                throw new ArgumentNullException(nameof(serializedCatalog));
            }

            if (string.IsNullOrWhiteSpace(resourceKey))
            {
                throw new ArgumentException("Popup resource key is required.", nameof(resourceKey));
            }

            ValidatePopupRouteAvailable(serializedCatalog, route);
            SerializedProperty entries =
                serializedCatalog.FindProperty("entries");

            for (int index = 0; index < entries.arraySize; index++)
            {
                string existingResourceKey = entries
                    .GetArrayElementAtIndex(index)
                    .FindPropertyRelative("resourceKey")
                    .stringValue;

                if (string.Equals(existingResourceKey, resourceKey, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Popup resource '{resourceKey}' is already present " +
                        "in this catalog.");
                }
            }

            int newIndex = entries.arraySize;
            entries.InsertArrayElementAtIndex(newIndex);
            SerializedProperty entry =
                entries.GetArrayElementAtIndex(newIndex);
            entry.FindPropertyRelative("route").stringValue = route;
            entry.FindPropertyRelative("displayName").stringValue =
                displayName ?? string.Empty;
            entry.FindPropertyRelative("resourceKey").stringValue =
                resourceKey;
            entry.FindPropertyRelative("loadPolicy").enumValueIndex =
                (int)loadPolicy;
            entry.FindPropertyRelative("preloadMode").enumValueIndex =
                (int)preloadMode;
            return route;
        }

        public static string BuildDefaultPopupRoute(string prefabName)
        {
            string name = (prefabName ?? string.Empty).Trim();
            StringBuilder result = new StringBuilder(name.Length);
            bool pendingSeparator = false;

            for (int index = 0; index < name.Length; index++)
            {
                char character = name[index];

                if (!char.IsLetterOrDigit(character))
                {
                    pendingSeparator = result.Length > 0;
                    continue;
                }

                bool startsWord = char.IsUpper(character) &&
                                  index > 0 &&
                                  char.IsLower(name[index - 1]);

                if ((pendingSeparator || startsWord) &&
                    result.Length > 0 &&
                    result[result.Length - 1] != '-')
                {
                    result.Append('-');
                }

                result.Append(char.ToLowerInvariant(character));
                pendingSeparator = false;
            }

            return result.Length > 0 ? result.ToString() : "popup";
        }

        public static void ValidatePopupRouteAvailable(SerializedObject serializedCatalog, string route)
        {
            if (serializedCatalog == null)
            {
                throw new ArgumentNullException(nameof(serializedCatalog));
            }

            if (string.IsNullOrWhiteSpace(route) ||
                !string.Equals(route, route.Trim(), StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Popup route is required and cannot start or end with " +
                    "whitespace.");
            }

            for (int index = 0; index < route.Length; index++)
            {
                if (char.IsWhiteSpace(route[index]))
                {
                    throw new InvalidOperationException(
                        "Popup route cannot contain whitespace. Use a " +
                        "readable route such as 'reward-confirmation'.");
                }
            }

            SerializedProperty entries =
                serializedCatalog.FindProperty("entries");

            for (int index = 0; index < entries.arraySize; index++)
            {
                string existingRoute = entries
                    .GetArrayElementAtIndex(index)
                    .FindPropertyRelative("route")
                    .stringValue;

                if (string.Equals(existingRoute, route, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Popup route '{route}' already belongs to catalog " +
                        $"'{serializedCatalog.targetObject.name}'.");
                }
            }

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

                if (catalog == null ||
                    catalog == serializedCatalog.targetObject)
                {
                    continue;
                }

                for (int entryIndex = 0;
                     entryIndex < catalog.Entries.Count;
                     entryIndex++)
                {
                    UINavigationCatalogEntry entry =
                        catalog.Entries[entryIndex];

                    if (entry != null &&
                        string.Equals(
                            entry.Route,
                            route,
                            StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            $"Popup route '{route}' already belongs to " +
                            "catalog " +
                            $"'{catalog.name}'.");
                    }
                }
            }
        }

        public static void RemovePopupEntry(UINavigationCatalog catalog, string resourceKey)
        {
            if (catalog == null || string.IsNullOrEmpty(resourceKey))
            {
                return;
            }

            SerializedObject serializedCatalog =
                new SerializedObject(catalog);
            SerializedProperty entries =
                serializedCatalog.FindProperty("entries");

            for (int index = entries.arraySize - 1; index >= 0; index--)
            {
                SerializedProperty entry =
                    entries.GetArrayElementAtIndex(index);

                if (string.Equals(
                        entry.FindPropertyRelative("resourceKey").stringValue,
                        resourceKey,
                        StringComparison.Ordinal))
                {
                    entries.DeleteArrayElementAtIndex(index);
                }
            }

            serializedCatalog.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            InvalidateCache();
        }
    }
}
