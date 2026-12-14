using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal static class UINavigationPopupRegistrationService
    {
        public static UINavigationPopupRegistrationResult Execute(UINavigationPopupRegistrationRequest request)
        {
            ValidatedRequest validated = Validate(request);

            if (validated.ExistingOwner != null)
            {
                return new UINavigationPopupRegistrationResult(validated.Prefab, validated.ExistingRoute, false, false);
            }

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Register UI Popup");
            Undo.RecordObject(request.Catalog, "Register UI Popup");

            bool createdAddressableEntry = false;
            bool catalogEntryAdded = false;

            try
            {
                createdAddressableEntry = EnsureAddressableEntry(request, validated);
                string route = AppendCatalogEntry(request, validated);
                catalogEntryAdded = true;
                SaveRegistration(request, validated, createdAddressableEntry);
                Undo.CollapseUndoOperations(undoGroup);
                UINavigationCatalogEditorUtility.InvalidateCache();
                return new UINavigationPopupRegistrationResult(validated.Prefab, route, true, createdAddressableEntry);
            }
            catch
            {
                RollbackRegistration(request, validated, catalogEntryAdded, createdAddressableEntry, undoGroup);
                throw;
            }
        }

        private static bool EnsureAddressableEntry(UINavigationPopupRegistrationRequest request, ValidatedRequest validated)
        {
            if (validated.Settings.FindAssetEntry(validated.PrefabGuid) != null)
            {
                return false;
            }

            Undo.RecordObject(validated.Settings, "Register UI Popup Addressable");
            Undo.RecordObject(request.Group, "Register UI Popup Addressable");
            AddressableAssetEntry entry = validated.Settings.CreateOrMoveEntry(
                validated.PrefabGuid,
                request.Group,
                false,
                true);

            if (entry == null)
            {
                throw new InvalidOperationException($"Failed to make '{validated.PrefabPath}' Addressable.");
            }

            entry.SetAddress(validated.RequiredAddress, true);
            return true;
        }

        private static string AppendCatalogEntry(UINavigationPopupRegistrationRequest request, ValidatedRequest validated)
        {
            using (var serializedCatalog = new SerializedObject(request.Catalog))
            {
                serializedCatalog.Update();
                string route = UINavigationCatalogEditorUtility.AppendPopupEntry(
                    serializedCatalog,
                    validated.RequiredRoute,
                    validated.PrefabGuid,
                    ObjectNames.NicifyVariableName(validated.Prefab.name),
                    request.LoadPolicy,
                    request.PreloadMode);
                serializedCatalog.ApplyModifiedProperties();
                return route;
            }
        }

        private static void SaveRegistration(
            UINavigationPopupRegistrationRequest request,
            ValidatedRequest validated,
            bool createdAddressableEntry)
        {
            EditorUtility.SetDirty(request.Catalog);

            if (createdAddressableEntry)
            {
                EditorUtility.SetDirty(validated.Settings);
                EditorUtility.SetDirty(request.Group);
            }

            AssetDatabase.SaveAssets();
            List<string> errors = UINavigationCatalogEditorUtility.ValidateCatalog(request.Catalog);

            if (errors.Count > 0)
            {
                throw new InvalidOperationException(
                    "Popup registration did not pass validation:\n- " + string.Join("\n- ", errors));
            }
        }

        private static void RollbackRegistration(
            UINavigationPopupRegistrationRequest request,
            ValidatedRequest validated,
            bool catalogEntryAdded,
            bool createdAddressableEntry,
            int undoGroup)
        {
            if (catalogEntryAdded)
            {
                UINavigationCatalogEditorUtility.RemovePopupEntry(request.Catalog, validated.PrefabGuid);
            }

            if (createdAddressableEntry)
            {
                validated.Settings.RemoveAssetEntry(validated.PrefabGuid, true);
            }

            Undo.RevertAllDownToGroup(undoGroup);
            AssetDatabase.SaveAssets();
            UINavigationCatalogEditorUtility.InvalidateCache();
        }

        public static string BuildDefaultAddress(GameObject prefab)
        {
            if (prefab == null)
            {
                throw new ArgumentNullException(nameof(prefab));
            }

            return "UI/Popups/" + prefab.name;
        }

        private static ValidatedRequest Validate(UINavigationPopupRegistrationRequest request)
        {
            ValidateEditorState(request);

            GameObject prefab = RequirePrefabAsset(request.Prefab, out string prefabPath, out string prefabGuid);
            RequireSinglePopupComponent(prefab, prefabPath);
            ValidatePolicies(request);

            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;

            if (settings == null)
            {
                throw new InvalidOperationException("AddressableAssetSettings is not configured.");
            }

            FindExistingOwner(prefabGuid, request.Catalog, out UINavigationCatalog existingOwner, out string existingRoute);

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

            using (var serialized = new SerializedObject(request.Catalog))
            {
                UINavigationCatalogEditorUtility.ValidatePopupRouteAvailable(serialized, requiredRoute);
            }

            string requiredAddress = ValidateAddressableTarget(request, settings, prefabGuid);
            ValidateCatalogIsHealthy(request.Catalog);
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

        private static void ValidateEditorState(UINavigationPopupRegistrationRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Popup registration is disabled while entering or running Play Mode.");
            }

            if (request.Catalog == null)
            {
                throw new InvalidOperationException("A UI Navigation catalog is required.");
            }
        }

        private static void RequireSinglePopupComponent(GameObject prefab, string prefabPath)
        {
            int count = prefab.GetComponentsInChildren<UnityUINavigationPopup>(true).Length;

            if (count != 1)
            {
                throw new InvalidOperationException(
                    $"Popup prefab '{prefabPath}' must contain exactly one UnityUINavigationPopup component, " +
                    $"but found {count}.");
            }
        }

        private static void ValidatePolicies(UINavigationPopupRegistrationRequest request)
        {
            if (!Enum.IsDefined(typeof(UINavigationLoadPolicy), request.LoadPolicy) ||
                !Enum.IsDefined(typeof(UINavigationPreloadMode), request.PreloadMode))
            {
                throw new InvalidOperationException("Popup load or preload policy is invalid.");
            }
        }

        private static string ValidateAddressableTarget(
            UINavigationPopupRegistrationRequest request,
            AddressableAssetSettings settings,
            string prefabGuid)
        {
            if (settings.FindAssetEntry(prefabGuid) != null)
            {
                return null;
            }

            if (request.Group == null || !ContainsGroup(settings, request.Group))
            {
                throw new InvalidOperationException(
                    "A valid Addressables group is required for a popup that is not Addressable yet.");
            }

            string address = (request.Address ?? string.Empty).Trim();

            if (address.Length == 0)
            {
                throw new InvalidOperationException("An Addressables address is required.");
            }

            ValidateUniqueAddress(settings, prefabGuid, address);
            return address;
        }

        private static void ValidateCatalogIsHealthy(UINavigationCatalog catalog)
        {
            List<string> catalogErrors = UINavigationCatalogEditorUtility.ValidateCatalog(catalog);

            if (catalogErrors.Count > 0)
            {
                throw new InvalidOperationException(
                    "Fix the catalog before registering a popup:\n- " + string.Join("\n- ", catalogErrors));
            }
        }

        private static GameObject RequirePrefabAsset(GameObject candidate, out string prefabPath, out string prefabGuid)
        {
            if (candidate == null)
            {
                throw new InvalidOperationException("A popup prefab is required.");
            }

            prefabPath = AssetDatabase.GetAssetPath(candidate);
            GameObject prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            if (prefab == null ||
                PrefabUtility.GetPrefabAssetType(prefab) ==
                PrefabAssetType.NotAPrefab)
            {
                throw new InvalidOperationException("Drop a saved popup prefab asset, not a scene object.");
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

        private static bool ContainsGroup(AddressableAssetSettings settings, AddressableAssetGroup required)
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
