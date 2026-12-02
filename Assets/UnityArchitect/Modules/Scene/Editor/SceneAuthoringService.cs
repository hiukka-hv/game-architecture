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
    internal static class SceneAuthoringService
    {
        public static bool TryValidate(SceneAuthoringRequest request, out string error)
        {
            try
            {
                Validate(request);
                error = null;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        public static SceneAuthoringResult Execute(SceneAuthoringRequest request)
        {
            Validate(request);

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                throw new OperationCanceledException("Scene setup was cancelled.");
            }

            var transaction = new SceneAuthoringTransaction(request);

            try
            {
                return transaction.Run();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }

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

        internal static string ResolveScenePath(SceneAuthoringRequest request)
        {
            if (request.CreatesScene)
            {
                return NormalizeAssetPath(request.ScenePath);
            }

            string path =
                AssetDatabase.GetAssetPath(request.ExistingScene);
            if (string.IsNullOrEmpty(path))
            {
                throw new InvalidOperationException("Select an existing SceneAsset.");
            }

            return NormalizeAssetPath(path);
        }

        internal static bool EnsureSceneStructure(UnityScene scene, SceneAuthoringTemplate template, string sceneName)
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
                throw new InvalidOperationException("The target scene is not loaded.");
            }

            List<UnitySceneRoot> roots =
                new List<UnitySceneRoot>();
            GameObject[] rootObjects =
                scene.GetRootGameObjects();

            for (int index = 0;
                 index < rootObjects.Length;
                 index++)
            {
                roots.AddRange(rootObjects[index] .GetComponentsInChildren< UnitySceneRoot>(true));
            }

            if (roots.Count > 1)
            {
                throw new InvalidOperationException(
                    $"Scene '{scene.path}' contains more than one UnitySceneRoot.");
            }

            bool changed = false;
            UnitySceneRoot root;

            if (roots.Count == 0)
            {
                GameObject rootObject =
                    new GameObject(sceneName + "SceneRoot");
                Undo.RegisterCreatedObjectUndo(rootObject, "Create Scene Root");
                SceneManager.MoveGameObjectToScene(rootObject, scene);
                root =
                    Undo.AddComponent<UnitySceneRoot>(rootObject);
                changed = true;
            }
            else
            {
                root = roots[0];
                if (root.transform.parent != null)
                {
                    throw new InvalidOperationException(
                        $"UnitySceneRoot '{root.name}' must be a root GameObject.");
                }
            }

            UnitySceneServiceScope[] scopes =
                root.GetComponentsInChildren<
                    UnitySceneServiceScope>(true);
            if (scopes.Length > 1)
            {
                throw new InvalidOperationException(
                    $"Scene root '{root.name}' contains more than one service scope.");
            }

            Type expectedScopeType =
                GetExpectedScopeType(template);

            if (expectedScopeType == null)
            {
                if (scopes.Length != 0)
                {
                    throw new InvalidOperationException(
                        $"Template 'Basic' does not allow service scope " +
                        $"'{scopes[0].GetType().Name}'.");
                }

                return changed;
            }

            if (scopes.Length == 1)
            {
                if (scopes[0].GetType() != expectedScopeType)
                {
                    throw new InvalidOperationException(
                        $"Scene contains '{scopes[0].GetType().Name}' but " +
                        $"template requires '{expectedScopeType.Name}'.");
                }

                return changed;
            }

            GameObject services =
                new GameObject(sceneName + "Services");
            Undo.RegisterCreatedObjectUndo(services, "Create Scene Service Scope");
            services.transform.SetParent(root.transform, false);

            if (expectedScopeType ==
                typeof(UnityLocalSceneServiceScope))
            {
                Undo.AddComponent<
                    UnityLocalSceneServiceScope>(services);
            }
            else
            {
                Undo.AddComponent<
                    UnitySharedSceneServiceScope>(services);
            }

            return true;
        }

        private static Type GetExpectedScopeType(SceneAuthoringTemplate template)
        {
            switch (template)
            {
                case SceneAuthoringTemplate.Basic:
                    return null;

                case SceneAuthoringTemplate.LocalServices:
                    return typeof(UnityLocalSceneServiceScope);

                case SceneAuthoringTemplate.SharedPersistent:
                    return typeof(UnitySharedSceneServiceScope);

                default:
                    throw new ArgumentOutOfRangeException(nameof(template), template, null);
            }
        }

        internal static void AppendToCatalog(SceneCatalog catalog, GameScene config)
        {
            Undo.RecordObject(catalog, "Add Scene To Catalog");

            SerializedObject catalogObject =
                new SerializedObject(catalog);
            SerializedProperty scenes =
                catalogObject.FindProperty("scenes");

            int index = scenes.arraySize;
            scenes.arraySize++;
            scenes.GetArrayElementAtIndex(index)
                .objectReferenceValue = config;
            catalogObject.ApplyModifiedProperties();
        }

        internal static void RemoveFromCatalog(SceneCatalog catalog, GameScene config)
        {
            SerializedObject catalogObject =
                new SerializedObject(catalog);
            SerializedProperty scenes =
                catalogObject.FindProperty("scenes");

            for (int index = scenes.arraySize - 1;
                 index >= 0;
                 index--)
            {
                if (scenes.GetArrayElementAtIndex(index)
                        .objectReferenceValue != config)
                {
                    continue;
                }

                scenes.DeleteArrayElementAtIndex(index);
                if (index < scenes.arraySize &&
                    scenes.GetArrayElementAtIndex(index)
                        .objectReferenceValue == null)
                {
                    scenes.DeleteArrayElementAtIndex(index);
                }
            }

            catalogObject.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
        }

        internal static bool Contains(SceneCatalog catalog, GameScene config)
        {
            for (int index = 0;
                 index < catalog.Scenes.Count;
                 index++)
            {
                if (ReferenceEquals(catalog.Scenes[index], config))
                {
                    return true;
                }
            }

            return false;
        }

        internal static void RollbackAddressableEntry(
            AddressableAssetSettings settings,
            string sceneGuid,
            AddressableAssetEntry previousEntry,
            AddressableAssetGroup previousGroup,
            string previousAddress)
        {
            if (settings == null ||
                string.IsNullOrEmpty(sceneGuid))
            {
                return;
            }

            try
            {
                if (previousEntry == null)
                {
                    settings.RemoveAssetEntry(sceneGuid, true);
                    return;
                }

                AddressableAssetEntry restored =
                    settings.CreateOrMoveEntry(sceneGuid, previousGroup, previousEntry.ReadOnly, true);
                restored?.SetAddress(previousAddress, true);
            }
            catch (Exception exception)
            {
                Debug.LogException(
                    new InvalidOperationException(
                        "Scene setup failed and the previous Addressables " +
                        "entry could not be restored.",
                        exception));
            }
        }

        private static void ValidateValue(string value, string label)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    $"{label} is required.");
            }

            if (!string.Equals(value, value.Trim(), StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"{label} cannot contain leading or trailing whitespace.");
            }
        }

        private static void ValidateAssetPath(string path, string extension, string label)
        {
            string normalized =
                NormalizeAssetPath(path);

            if (string.IsNullOrWhiteSpace(normalized) ||
                !normalized.StartsWith(
                    "Assets/",
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"{label} must be inside the Assets folder.");
            }

            if (!normalized.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"{label} must end with '{extension}'.");
            }

            string directory =
                NormalizeAssetPath(Path.GetDirectoryName(normalized));
            if (!AssetDatabase.IsValidFolder(directory))
            {
                throw new InvalidOperationException(
                    $"Folder '{directory}' does not exist.");
            }

            string fileName =
                Path.GetFileNameWithoutExtension(normalized);
            if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                throw new InvalidOperationException(
                    $"{label} contains invalid filename characters.");
            }
        }

        private static void EnsureAssetDoesNotExist(string path, string label)
        {
            string normalized =
                NormalizeAssetPath(path);
            if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID( normalized)) || File.Exists(normalized))
            {
                throw new InvalidOperationException(
                    $"{label} already exists at '{normalized}'.");
            }
        }

        private static string NormalizeAssetPath(string path)
        {
            return string.IsNullOrEmpty(path)
                ? path
                : path.Replace('\\', '/');
        }
    }
}
