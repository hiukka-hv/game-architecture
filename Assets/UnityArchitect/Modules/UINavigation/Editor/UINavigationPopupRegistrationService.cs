using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal sealed class UINavigationPopupRegistrationRequest
    {
        public UINavigationCatalog Catalog { get; }
        public GameObject Prefab { get; }
        public AddressableAssetGroup Group { get; }
        public string Address { get; }
        public string Route { get; }
        public UINavigationLoadPolicy LoadPolicy { get; }
        public UINavigationPreloadMode PreloadMode { get; }

        public UINavigationPopupRegistrationRequest(
            UINavigationCatalog catalog,
            GameObject prefab,
            AddressableAssetGroup group,
            string address,
            string route,
            UINavigationLoadPolicy loadPolicy,
            UINavigationPreloadMode preloadMode)
        {
            Catalog = catalog;
            Prefab = prefab;
            Group = group;
            Address = address;
            Route = route;
            LoadPolicy = loadPolicy;
            PreloadMode = preloadMode;
        }
    }

    internal readonly struct UINavigationPopupRegistrationResult
    {
        public GameObject Prefab { get; }
        public string Route { get; }
        public bool Added { get; }
        public bool CreatedAddressableEntry { get; }

        public UINavigationPopupRegistrationResult(
            GameObject prefab,
            string route,
            bool added,
            bool createdAddressableEntry)
        {
            Prefab = prefab;
            Route = route;
            Added = added;
            CreatedAddressableEntry = createdAddressableEntry;
        }
    }

    internal static class UINavigationPopupRegistrationService
    {
        public static UINavigationPopupRegistrationResult Execute(
            UINavigationPopupRegistrationRequest request)
        {
            ValidatedRequest validated = Validate(request);

            if (validated.ExistingOwner != null)
            {
                return new UINavigationPopupRegistrationResult(
                    validated.Prefab,
                    validated.ExistingRoute,
                    false,
                    false);
            }

            AddressableAssetEntry addressableEntry =
                validated.Settings.FindAssetEntry(validated.PrefabGuid);
            bool createdAddressableEntry = false;
            bool catalogEntryAdded = false;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Register UI Popup");
            Undo.RecordObject(request.Catalog, "Register UI Popup");

            try
            {
                if (addressableEntry == null)
                {
                    Undo.RecordObject(
                        validated.Settings,
                        "Register UI Popup Addressable");
                    Undo.RecordObject(
                        request.Group,
                        "Register UI Popup Addressable");
                    addressableEntry = validated.Settings.CreateOrMoveEntry(
                        validated.PrefabGuid,
                        request.Group,
                        false,
                        true);

                    if (addressableEntry == null)
                    {
                        throw new InvalidOperationException(
                            $"Failed to make '{validated.PrefabPath}' " +
                            "Addressable.");
                    }

                    createdAddressableEntry = true;
                    addressableEntry.SetAddress(
                        validated.RequiredAddress,
                        true);
                }

                string route;
                using (SerializedObject serializedCatalog =
                       new SerializedObject(request.Catalog))
                {
                    serializedCatalog.Update();
                    route =
                        UINavigationCatalogEditorUtility.AppendPopupEntry(
                            serializedCatalog,
                            validated.RequiredRoute,
                            validated.PrefabGuid,
                            ObjectNames.NicifyVariableName(
                                validated.Prefab.name),
                            request.LoadPolicy,
                            request.PreloadMode);
                    serializedCatalog.ApplyModifiedProperties();
                }
                catalogEntryAdded = true;

                EditorUtility.SetDirty(request.Catalog);

                if (createdAddressableEntry)
                {
                    EditorUtility.SetDirty(validated.Settings);
                    EditorUtility.SetDirty(request.Group);
                }

                AssetDatabase.SaveAssets();
                List<string> errors =
                    UINavigationCatalogEditorUtility.ValidateCatalog(
                        request.Catalog);

                if (errors.Count > 0)
                {
                    throw new InvalidOperationException(
                        "Popup registration did not pass validation:\n- " +
                        string.Join("\n- ", errors));
                }

                Undo.CollapseUndoOperations(undoGroup);
                UINavigationCatalogEditorUtility.InvalidateCache();
                return new UINavigationPopupRegistrationResult(
                    validated.Prefab,
                    route,
                    true,
                    createdAddressableEntry);
            }
            catch
            {
                if (catalogEntryAdded)
                {
                    UINavigationCatalogEditorUtility.RemovePopupEntry(
                        request.Catalog,
                        validated.PrefabGuid);
                }

                if (createdAddressableEntry)
                {
                    validated.Settings.RemoveAssetEntry(
                        validated.PrefabGuid,
                        true);
                }

                Undo.RevertAllDownToGroup(undoGroup);
                AssetDatabase.SaveAssets();
                UINavigationCatalogEditorUtility.InvalidateCache();
                throw;
            }
        }

        public static string BuildDefaultAddress(GameObject prefab)
        {
            if (prefab == null)
            {
                throw new ArgumentNullException(nameof(prefab));
            }

            return "UI/Popups/" + prefab.name;
        }

        private static ValidatedRequest Validate(
            UINavigationPopupRegistrationRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException(
                    "Popup registration is disabled while entering or " +
                    "running Play Mode.");
            }

            if (request.Catalog == null)
            {
                throw new InvalidOperationException(
                    "A UI Navigation catalog is required.");
            }

            GameObject prefab = RequirePrefabAsset(
                request.Prefab,
                out string prefabPath,
                out string prefabGuid);
            UnityUINavigationPopup[] targets =
                prefab.GetComponentsInChildren<UnityUINavigationPopup>(true);

            if (targets.Length != 1)
            {
                throw new InvalidOperationException(
                    $"Popup prefab '{prefabPath}' must contain exactly one " +
                    $"UnityUINavigationPopup component, but found " +
                    $"{targets.Length}.");
            }

            if (!Enum.IsDefined(
                    typeof(UINavigationLoadPolicy),
                    request.LoadPolicy) ||
                !Enum.IsDefined(
                    typeof(UINavigationPreloadMode),
                    request.PreloadMode))
            {
                throw new InvalidOperationException(
                    "Popup load or preload policy is invalid.");
            }

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;

            if (settings == null)
            {
                throw new InvalidOperationException(
                    "AddressableAssetSettings is not configured.");
            }

            UINavigationCatalog existingOwner = null;
            string existingRoute = null;
            FindExistingOwner(
                prefabGuid,
                request.Catalog,
                out existingOwner,
                out existingRoute);

            if (existingOwner != null)
            {
                return new ValidatedRequest(
                    settings,
                    prefab,
                    prefabPath,
                    prefabGuid,
                    null,
                    null,
                    existingOwner,
                    existingRoute);
            }

            string requiredRoute = (request.Route ?? string.Empty).Trim();
            using (SerializedObject serialized =
                   new SerializedObject(request.Catalog))
            {
                UINavigationCatalogEditorUtility.ValidatePopupRouteAvailable(
                    serialized,
                    requiredRoute);
            }

            AddressableAssetEntry existingAddressable =
                settings.FindAssetEntry(prefabGuid);
            string requiredAddress = null;

            if (existingAddressable == null)
            {
                if (request.Group == null ||
                    !ContainsGroup(settings, request.Group))
                {
                    throw new InvalidOperationException(
                        "A valid Addressables group is required for a " +
                        "popup that is not Addressable yet.");
                }

                requiredAddress = (request.Address ?? string.Empty).Trim();

                if (requiredAddress.Length == 0)
                {
                    throw new InvalidOperationException(
                        "An Addressables address is required.");
                }

                ValidateUniqueAddress(
                    settings,
                    prefabGuid,
                    requiredAddress);
            }

            List<string> catalogErrors =
                UINavigationCatalogEditorUtility.ValidateCatalog(
                    request.Catalog);

            if (catalogErrors.Count > 0)
            {
                throw new InvalidOperationException(
                    "Fix the catalog before registering a popup:\n- " +
                    string.Join("\n- ", catalogErrors));
            }

            return new ValidatedRequest(
                settings,
                prefab,
                prefabPath,
                prefabGuid,
                requiredAddress,
                requiredRoute,
                null,
                null);
        }

        private static GameObject RequirePrefabAsset(
            GameObject candidate,
            out string prefabPath,
            out string prefabGuid)
        {
            if (candidate == null)
            {
                throw new InvalidOperationException(
                    "A popup prefab is required.");
            }

            prefabPath = AssetDatabase.GetAssetPath(candidate);
            GameObject prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            if (prefab == null ||
                PrefabUtility.GetPrefabAssetType(prefab) ==
                PrefabAssetType.NotAPrefab)
            {
                throw new InvalidOperationException(
                    "Drop a saved popup prefab asset, not a scene object.");
            }

            prefabGuid = AssetDatabase.AssetPathToGUID(prefabPath);

            if (string.IsNullOrEmpty(prefabGuid))
            {
                throw new InvalidOperationException(
                    $"Unity did not resolve a GUID for '{prefabPath}'.");
            }

            return prefab;
        }

        private static void FindExistingOwner(
            string prefabGuid,
            UINavigationCatalog requestedCatalog,
            out UINavigationCatalog existingOwner,
            out string existingRoute)
        {
            existingOwner = null;
            existingRoute = null;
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
                        !UINavigationCatalogEditorUtility
                            .TryResolveAddressableEntry(
                                AddressableAssetSettingsDefaultObject.Settings,
                                entry.ResourceKey,
                                out AddressableAssetEntry addressableEntry) ||
                        !string.Equals(
                            addressableEntry.guid,
                            prefabGuid,
                            StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (catalog != requestedCatalog)
                    {
                        throw new InvalidOperationException(
                            $"Popup prefab is already owned by catalog " +
                            $"'{catalog.name}' with route '{entry.Route}'.");
                    }

                    existingOwner = catalog;
                    existingRoute = entry.Route;
                    return;
                }
            }
        }

        private static bool ContainsGroup(
            AddressableAssetSettings settings,
            AddressableAssetGroup required)
        {
            IReadOnlyList<AddressableAssetGroup> groups = settings.groups;

            for (int index = 0; index < groups.Count; index++)
            {
                if (groups[index] == required)
                {
                    return true;
                }
            }

            return false;
        }

        private static void ValidateUniqueAddress(
            AddressableAssetSettings settings,
            string prefabGuid,
            string requiredAddress)
        {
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
                    if (entry != null &&
                        !string.Equals(
                            entry.guid,
                            prefabGuid,
                            StringComparison.Ordinal) &&
                        string.Equals(
                            entry.address,
                            requiredAddress,
                            StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            $"Addressables address '{requiredAddress}' is " +
                            $"already used by '{entry.guid}'.");
                    }
                }
            }
        }

        private readonly struct ValidatedRequest
        {
            public AddressableAssetSettings Settings { get; }
            public GameObject Prefab { get; }
            public string PrefabPath { get; }
            public string PrefabGuid { get; }
            public string RequiredAddress { get; }
            public string RequiredRoute { get; }
            public UINavigationCatalog ExistingOwner { get; }
            public string ExistingRoute { get; }

            public ValidatedRequest(
                AddressableAssetSettings settings,
                GameObject prefab,
                string prefabPath,
                string prefabGuid,
                string requiredAddress,
                string requiredRoute,
                UINavigationCatalog existingOwner,
                string existingRoute)
            {
                Settings = settings;
                Prefab = prefab;
                PrefabPath = prefabPath;
                PrefabGuid = prefabGuid;
                RequiredAddress = requiredAddress;
                RequiredRoute = requiredRoute;
                ExistingOwner = existingOwner;
                ExistingRoute = existingRoute;
            }
        }
    }
}
