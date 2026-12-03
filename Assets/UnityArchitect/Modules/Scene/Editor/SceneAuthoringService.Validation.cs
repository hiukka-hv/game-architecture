using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityArchitect.Platforms.Unity.Scene;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    // Request validation: ids, assets and ownership checks that run before anything is written.
    internal static partial class SceneAuthoringService
    {
        private static void Validate(SceneAuthoringRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Exit Play Mode before creating or registering scenes.");
            }

            if (request.Catalog == null)
            {
                throw new InvalidOperationException("Assign a SceneCatalog.");
            }

            ValidateValue(request.SceneName, "Scene name");
            ValidateValue(request.Id, "Scene id");
            ValidateValue(request.Address, "Address");
            ValidateValue(request.GroupName, "Addressable group");

            if (!Enum.IsDefined(typeof(SceneAuthoringTemplate), request.Template))
            {
                throw new InvalidOperationException("Select a supported scene template.");
            }

            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;

            if (settings == null)
            {
                throw new InvalidOperationException("AddressableAssetSettings is not configured.");
            }

            if (settings.FindGroup(request.GroupName) == null)
            {
                throw new InvalidOperationException($"Addressable group '{request.GroupName}' does not exist.");
            }

            string sceneGuid = request.CreatesScene ? null : AssetDatabase.AssetPathToGUID(ResolveScenePath(request));

            ValidateSceneAndConfig(request, sceneGuid);
            ValidateCatalogUniqueness(request);
            ValidateAddressOwnership(request, settings, sceneGuid);
        }

        private static void ValidateSceneAndConfig(SceneAuthoringRequest request, string sceneGuid)
        {
            if (request.CreatesScene)
            {
                ValidateAssetPath(request.ScenePath, ".unity", "Scene path");
                EnsureAssetDoesNotExist(request.ScenePath, "Scene");
            }
            else if (string.IsNullOrEmpty(sceneGuid))
            {
                throw new InvalidOperationException("The selected SceneAsset does not have a valid GUID.");
            }

            if (request.CreatesConfig)
            {
                ValidateAssetPath(request.ConfigPath, ".asset", "Config path");
                EnsureAssetDoesNotExist(request.ConfigPath, "GameScene config");
                return;
            }

            request.ExistingConfig.Validate();

            if (!string.Equals(request.ExistingConfig.Id, request.Id, StringComparison.Ordinal) ||
                !string.Equals(request.ExistingConfig.Address, request.Address, StringComparison.Ordinal) ||
                request.ExistingConfig.Persistent != request.Persistent)
            {
                throw new InvalidOperationException("Repair values must match the existing GameScene config.");
            }
        }

        private static void ValidateCatalogUniqueness(SceneAuthoringRequest request)
        {
            for (int index = 0; index < request.Catalog.Scenes.Count; index++)
            {
                GameScene candidate = request.Catalog.Scenes[index];

                if (candidate == null || ReferenceEquals(candidate, request.ExistingConfig))
                {
                    continue;
                }

                if (string.Equals(candidate.Id, request.Id, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"Scene id '{request.Id}' already exists in the catalog.");
                }

                if (string.Equals(candidate.Address, request.Address, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"Address '{request.Address}' already exists in the catalog.");
                }
            }
        }

        private static void ValidateAddressOwnership(
            SceneAuthoringRequest request,
            AddressableAssetSettings settings,
            string sceneGuid)
        {
            AddressableAssetEntry existingSceneEntry =
                string.IsNullOrEmpty(sceneGuid) ? null : settings.FindAssetEntry(sceneGuid);

            if (existingSceneEntry != null &&
                !string.Equals(existingSceneEntry.address, request.Address, StringComparison.Ordinal))
            {
                ValidateSceneNotRegisteredElsewhere(request, existingSceneEntry);
            }

            IReadOnlyList<AddressableAssetGroup> groups = settings.groups;

            for (int groupIndex = 0; groupIndex < groups.Count; groupIndex++)
            {
                AddressableAssetGroup candidateGroup = groups[groupIndex];

                if (candidateGroup == null)
                {
                    continue;
                }

                foreach (AddressableAssetEntry entry in candidateGroup.entries)
                {
                    if (entry == null || !string.Equals(entry.address, request.Address, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (string.IsNullOrEmpty(sceneGuid) || !string.Equals(entry.guid, sceneGuid, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            $"Address '{request.Address}' is already owned by an entry in group '{candidateGroup.Name}'.");
                    }
                }
            }
        }

        private static void ValidateSceneNotRegisteredElsewhere(
            SceneAuthoringRequest request,
            AddressableAssetEntry existingSceneEntry)
        {
            for (int index = 0; index < request.Catalog.Scenes.Count; index++)
            {
                GameScene candidate = request.Catalog.Scenes[index];

                if (candidate == null || ReferenceEquals(candidate, request.ExistingConfig))
                {
                    continue;
                }

                if (string.Equals(candidate.Address, existingSceneEntry.address, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"The selected scene is already registered by GameScene '{candidate.name}' at address " +
                        $"'{existingSceneEntry.address}'.");
                }
            }
        }
    }
}
