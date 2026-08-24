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
    [InitializeOnLoad]
    internal static class UINavigationCatalogEditorUtility
    {
        private static readonly Dictionary<Type, PopupOption[]>
            PopupOptionCache = new Dictionary<Type, PopupOption[]>();

        static UINavigationCatalogEditorUtility()
        {
            EditorApplication.projectChanged += InvalidateCache;
            AddressableAssetSettings.OnModificationGlobal +=
                HandleAddressablesModification;
        }

        public static PopupOption[] GetPopupOptions(
            Type requiredTargetType)
        {
            Type cacheKey = requiredTargetType
                ?? typeof(UnityUINavigationPopup);

            if (PopupOptionCache.TryGetValue(
                    cacheKey,
                    out PopupOption[] cached))
            {
                return cached;
            }

            if (!typeof(UnityUINavigationPopup).IsAssignableFrom(cacheKey))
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
                            out UnityUINavigationPopup target,
                            out string _))
                    {
                        continue;
                    }

                    if (!cacheKey.IsAssignableFrom(target.GetType()))
                    {
                        continue;
                    }

                    options.Add(
                        new PopupOption(
                            entry.Route,
                            entry.Route,
                            prefab,
                            target,
                            catalog,
                            entryIndex,
                            entry.ResourceKey));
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

        public static PopupOption[] GetPopupOwners(
            UnityUINavigationPopup target)
        {
            if (target == null)
            {
                return Array.Empty<PopupOption>();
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

            PopupOption[] options = GetPopupOptions(assetTarget.GetType());
            List<PopupOption> owners = new List<PopupOption>();

            for (int index = 0; index < options.Length; index++)
            {
                if (options[index].Target == assetTarget ||
                    options[index].Prefab == prefab)
                {
                    owners.Add(options[index]);
                }
            }

            return owners.ToArray();
        }

        public static GameObject GetPrefabAssetRoot(
            UnityUINavigationPopup target)
        {
            if (target == null)
            {
                return null;
            }

            if (EditorUtility.IsPersistent(target))
            {
                return target.transform.root.gameObject;
            }

            PrefabStage stage =
                PrefabStageUtility.GetPrefabStage(target.gameObject);

            if (stage != null && !string.IsNullOrEmpty(stage.assetPath))
            {
                return AssetDatabase.LoadAssetAtPath<GameObject>(
                    stage.assetPath);
            }

            UnityUINavigationPopup assetTarget =
                PrefabUtility.GetCorrespondingObjectFromSource(target);
            return assetTarget != null
                ? assetTarget.transform.root.gameObject
                : null;
        }

        public static int AddSelectedPopups(
            UINavigationCatalog catalog,
            List<string> warnings)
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
                throw new ArgumentException(
                    "Popup resource key is required.",
                    nameof(resourceKey));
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

                if (string.Equals(
                        existingResourceKey,
                        resourceKey,
                        StringComparison.Ordinal))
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

        public static void ValidatePopupRouteAvailable(
            SerializedObject serializedCatalog,
            string route)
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

                if (string.Equals(
                        existingRoute,
                        route,
                        StringComparison.Ordinal))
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

        public static void RemovePopupEntry(
            UINavigationCatalog catalog,
            string resourceKey)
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

                if (!TryResolveAddressableEntry(
                        settings,
                        entry.ResourceKey,
                        out AddressableAssetEntry _))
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

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            if (!TryResolveAddressableEntry(
                    settings,
                    resourceKey,
                    out AddressableAssetEntry entry))
            {
                return null;
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(
                AssetDatabase.GUIDToAssetPath(entry.guid));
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
                    if (entry != null && string.Equals(
                            entry.address,
                            resourceKey,
                            StringComparison.Ordinal))
                    {
                        result = entry;
                        return true;
                    }
                }
            }

            return false;
        }

        private static List<GameObject>
            FindSelectedPopupPrefabs(
            List<string> warnings)
        {
            List<GameObject> result = new List<GameObject>();

            UnityEngine.Object[] selected = Selection.objects;
            HashSet<string> visited =
                new HashSet<string>(StringComparer.Ordinal);

            for (int selectionIndex = 0;
                 selectionIndex < selected.Length;
                 selectionIndex++)
            {
                string path = AssetDatabase.GetAssetPath(
                    selected[selectionIndex]);
                GameObject prefab =
                    AssetDatabase.LoadAssetAtPath<GameObject>(path);

                if (prefab == null)
                {
                    continue;
                }

                string guid = AssetDatabase.AssetPathToGUID(path);

                if (string.IsNullOrEmpty(guid) || !visited.Add(guid))
                {
                    continue;
                }

                UnityUINavigationPopup[] targets =
                    prefab.GetComponentsInChildren<
                        UnityUINavigationPopup>(true);

                if (targets.Length != 1)
                {
                    warnings.Add(
                        $"Skipped '{path}': prefab " +
                        $"contains {targets.Length} " +
                        "UnityUINavigationPopup components; exactly one " +
                        "is required.");
                    continue;
                }

                result.Add(prefab);
            }

            result.Sort(
                (left, right) => string.Compare(
                    left.name,
                    right.name,
                    StringComparison.OrdinalIgnoreCase));
            return result;
        }

        private static bool TryLoadTarget(
            string resourceKey,
            out GameObject prefab,
            out UnityUINavigationPopup target,
            out string error)
        {
            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            TryResolveAddressableEntry(
                settings,
                resourceKey,
                out AddressableAssetEntry entry);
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

        private static void ValidateProjectWideIds(
            UINavigationCatalog current,
            List<string> errors)
        {
            Dictionary<string, UINavigationCatalog> owners =
                new Dictionary<string, UINavigationCatalog>(
                    StringComparer.Ordinal);
            Dictionary<string, UINavigationCatalog> resourceOwners =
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
                    if (TryResolveAddressableEntry(
                            settings,
                            resourceKey,
                            out AddressableAssetEntry addressableEntry))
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

        internal readonly struct PopupOption
        {
            public string Route { get; }
            public string Label { get; }
            public GameObject Prefab { get; }
            public UnityUINavigationPopup Target { get; }
            public UINavigationCatalog Catalog { get; }
            public int EntryIndex { get; }
            public string ResourceKey { get; }

            public PopupOption(
                string route,
                string label,
                GameObject prefab,
                UnityUINavigationPopup target,
                UINavigationCatalog catalog,
                int entryIndex,
                string resourceKey)
            {
                Route = route;
                Label = label;
                Prefab = prefab;
                Target = target;
                Catalog = catalog;
                EntryIndex = entryIndex;
                ResourceKey = resourceKey;
            }
        }

        private static void HandleAddressablesModification(
            AddressableAssetSettings settings,
            AddressableAssetSettings.ModificationEvent modificationEvent,
            object eventData) => InvalidateCache();

    }
}
