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
    internal enum SceneAuthoringTemplate
    {
        Basic = 0,
        LocalServices = 1,
        SharedPersistent = 2
    }

    internal sealed class SceneAuthoringRequest
    {
        public SceneCatalog Catalog { get; set; }
        public SceneAsset ExistingScene { get; set; }
        public GameScene ExistingConfig { get; set; }
        public string SceneName { get; set; }
        public string ScenePath { get; set; }
        public string ConfigPath { get; set; }
        public string Id { get; set; }
        public string Address { get; set; }
        public string GroupName { get; set; }
        public SceneAuthoringTemplate Template { get; set; }

        public bool CreatesScene => ExistingScene == null;
        public bool CreatesConfig => ExistingConfig == null;
        public bool Persistent =>
            Template == SceneAuthoringTemplate.SharedPersistent;
    }

    internal sealed class SceneAuthoringResult
    {
        public SceneAuthoringResult(
            SceneAsset scene,
            GameScene config)
        {
            Scene = scene;
            Config = config;
        }

        public SceneAsset Scene { get; }
        public GameScene Config { get; }
    }

    internal static class SceneAuthoringService
    {
        public static bool TryValidate(
            SceneAuthoringRequest request,
            out string error)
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

        public static SceneAuthoringResult Execute(
            SceneAuthoringRequest request)
        {
            Validate(request);

            if (!EditorSceneManager
                    .SaveCurrentModifiedScenesIfUserWantsTo())
            {
                throw new OperationCanceledException(
                    "Scene setup was cancelled.");
            }

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            AddressableAssetGroup targetGroup =
                settings.FindGroup(request.GroupName);

            string scenePath = ResolveScenePath(request);
            string sceneGuid = null;
            string createdScenePath = null;
            string createdConfigPath = null;
            GameScene config = request.ExistingConfig;
            AddressableAssetEntry previousEntry = null;
            AddressableAssetGroup previousGroup = null;
            string previousAddress = null;
            bool addressableMutationStarted = false;
            bool catalogEntryAdded = false;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Create Scene Setup");

            try
            {
                UnityScene scene;

                if (request.CreatesScene)
                {
                    scene = EditorSceneManager.NewScene(
                        NewSceneSetup.EmptyScene,
                        NewSceneMode.Single);
                    EnsureSceneStructure(
                        scene,
                        request.Template,
                        request.SceneName);

                    if (!EditorSceneManager.SaveScene(
                            scene,
                            request.ScenePath))
                    {
                        throw new InvalidOperationException(
                            $"Failed to save scene at '{request.ScenePath}'.");
                    }

                    createdScenePath = request.ScenePath;
                    scenePath = request.ScenePath;
                }
                else
                {
                    scene = EditorSceneManager.OpenScene(
                        scenePath,
                        OpenSceneMode.Single);
                    bool changed =
                        EnsureSceneStructure(
                            scene,
                            request.Template,
                            request.SceneName);
                    if (changed &&
                        !EditorSceneManager.SaveScene(scene))
                    {
                        throw new InvalidOperationException(
                            $"Failed to save scene structure at '{scenePath}'.");
                    }
                }

                AssetDatabase.ImportAsset(
                    scenePath,
                    ImportAssetOptions.ForceSynchronousImport);

                sceneGuid =
                    AssetDatabase.AssetPathToGUID(scenePath);
                if (string.IsNullOrEmpty(sceneGuid))
                {
                    throw new InvalidOperationException(
                        $"Unity did not create a GUID for scene '{scenePath}'.");
                }

                previousEntry =
                    settings.FindAssetEntry(sceneGuid);
                if (previousEntry != null)
                {
                    previousGroup = previousEntry.parentGroup;
                    previousAddress = previousEntry.address;
                }

                if (request.CreatesConfig)
                {
                    config =
                        ScriptableObject.CreateInstance<GameScene>();
                    config.name = request.SceneName + "Scene";

                    SerializedObject configObject =
                        new SerializedObject(config);
                    configObject.FindProperty("id").stringValue =
                        request.Id;
                    configObject.FindProperty("address").stringValue =
                        request.Address;
                    configObject.FindProperty("persistent").boolValue =
                        request.Persistent;
                    configObject.ApplyModifiedPropertiesWithoutUndo();

                    createdConfigPath = request.ConfigPath;
                    AssetDatabase.CreateAsset(
                        config,
                        createdConfigPath);
                }

                addressableMutationStarted = true;
                AddressableAssetEntry entry =
                    settings.CreateOrMoveEntry(
                        sceneGuid,
                        targetGroup,
                        false,
                        true);
                if (entry == null)
                {
                    throw new InvalidOperationException(
                        $"Failed to register scene '{scenePath}' as Addressable.");
                }

                entry.SetAddress(
                    request.Address,
                    true);

                if (!Contains(
                        request.Catalog,
                        config))
                {
                    AppendToCatalog(
                        request.Catalog,
                        config);
                    catalogEntryAdded = true;
                }

                EditorUtility.SetDirty(settings);
                EditorUtility.SetDirty(targetGroup);
                EditorUtility.SetDirty(config);
                EditorUtility.SetDirty(request.Catalog);
                AssetDatabase.SaveAssets();

                request.Catalog.Validate();

                if (!SceneCatalogEditorUtility.TryResolveScene(
                        config,
                        out SceneAsset sceneAsset,
                        out string _,
                        out string _,
                        out string resolutionError))
                {
                    throw new InvalidOperationException(
                        resolutionError);
                }

                Undo.CollapseUndoOperations(
                    undoGroup);

                return new SceneAuthoringResult(
                    sceneAsset,
                    config);
            }
            catch
            {
                if (addressableMutationStarted)
                {
                    RollbackAddressableEntry(
                        settings,
                        sceneGuid,
                        previousEntry,
                        previousGroup,
                        previousAddress);
                }

                if (catalogEntryAdded &&
                    config != null)
                {
                    RemoveFromCatalog(
                        request.Catalog,
                        config);
                }

                Undo.RevertAllDownToGroup(undoGroup);

                if (!string.IsNullOrEmpty(createdConfigPath))
                {
                    AssetDatabase.DeleteAsset(
                        createdConfigPath);
                }

                if (!string.IsNullOrEmpty(createdScenePath))
                {
                    AssetDatabase.DeleteAsset(
                        createdScenePath);
                }
                else if (!request.CreatesScene &&
                         !string.IsNullOrEmpty(scenePath))
                {
                    UnityScene openScene =
                        SceneManager.GetSceneByPath(scenePath);
                    if (openScene.IsValid() &&
                        openScene.isLoaded &&
                        openScene.isDirty)
                    {
                        EditorSceneManager.SaveScene(openScene);
                    }
                }

                AssetDatabase.SaveAssets();
                throw;
            }
        }

        private static void Validate(
            SceneAuthoringRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException(
                    "Exit Play Mode before creating or registering scenes.");
            }

            if (request.Catalog == null)
            {
                throw new InvalidOperationException(
                    "Assign a SceneCatalog.");
            }

            ValidateValue(request.SceneName, "Scene name");
            ValidateValue(request.Id, "Scene id");
            ValidateValue(request.Address, "Address");
            ValidateValue(request.GroupName, "Addressable group");

            if (!Enum.IsDefined(
                    typeof(SceneAuthoringTemplate),
                    request.Template))
            {
                throw new InvalidOperationException(
                    "Select a supported scene template.");
            }

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                throw new InvalidOperationException(
                    "AddressableAssetSettings is not configured.");
            }

            AddressableAssetGroup group =
                settings.FindGroup(request.GroupName);
            if (group == null)
            {
                throw new InvalidOperationException(
                    $"Addressable group '{request.GroupName}' does not exist.");
            }

            string scenePath = ResolveScenePath(request);
            string sceneGuid =
                request.CreatesScene
                    ? null
                    : AssetDatabase.AssetPathToGUID(scenePath);

            if (request.CreatesScene)
            {
                ValidateAssetPath(
                    request.ScenePath,
                    ".unity",
                    "Scene path");
                EnsureAssetDoesNotExist(
                    request.ScenePath,
                    "Scene");
            }
            else
            {
                if (string.IsNullOrEmpty(sceneGuid))
                {
                    throw new InvalidOperationException(
                        "The selected SceneAsset does not have a valid GUID.");
                }
            }

            if (request.CreatesConfig)
            {
                ValidateAssetPath(
                    request.ConfigPath,
                    ".asset",
                    "Config path");
                EnsureAssetDoesNotExist(
                    request.ConfigPath,
                    "GameScene config");
            }
            else
            {
                request.ExistingConfig.Validate();
                if (!string.Equals(
                        request.ExistingConfig.Id,
                        request.Id,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        request.ExistingConfig.Address,
                        request.Address,
                        StringComparison.Ordinal) ||
                    request.ExistingConfig.Persistent !=
                    request.Persistent)
                {
                    throw new InvalidOperationException(
                        "Repair values must match the existing GameScene config.");
                }
            }

            for (int index = 0;
                 index < request.Catalog.Scenes.Count;
                 index++)
            {
                GameScene candidate =
                    request.Catalog.Scenes[index];
                if (candidate == null ||
                    ReferenceEquals(
                        candidate,
                        request.ExistingConfig))
                {
                    continue;
                }

                if (string.Equals(
                        candidate.Id,
                        request.Id,
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Scene id '{request.Id}' already exists in the catalog.");
                }

                if (string.Equals(
                        candidate.Address,
                        request.Address,
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Address '{request.Address}' already exists in the catalog.");
                }
            }

            AddressableAssetEntry existingSceneEntry =
                string.IsNullOrEmpty(sceneGuid)
                    ? null
                    : settings.FindAssetEntry(sceneGuid);
            if (existingSceneEntry != null &&
                !string.Equals(
                    existingSceneEntry.address,
                    request.Address,
                    StringComparison.Ordinal))
            {
                for (int index = 0;
                     index < request.Catalog.Scenes.Count;
                     index++)
                {
                    GameScene candidate =
                        request.Catalog.Scenes[index];
                    if (candidate == null ||
                        ReferenceEquals(
                            candidate,
                            request.ExistingConfig))
                    {
                        continue;
                    }

                    if (string.Equals(
                            candidate.Address,
                            existingSceneEntry.address,
                            StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            $"The selected scene is already registered by " +
                            $"GameScene '{candidate.name}' at address " +
                            $"'{existingSceneEntry.address}'.");
                    }
                }
            }

            IReadOnlyList<AddressableAssetGroup> groups =
                settings.groups;
            for (int groupIndex = 0;
                 groupIndex < groups.Count;
                 groupIndex++)
            {
                AddressableAssetGroup candidateGroup =
                    groups[groupIndex];
                if (candidateGroup == null)
                {
                    continue;
                }

                foreach (AddressableAssetEntry entry
                         in candidateGroup.entries)
                {
                    if (entry == null ||
                        !string.Equals(
                            entry.address,
                            request.Address,
                            StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (string.IsNullOrEmpty(sceneGuid) ||
                        !string.Equals(
                            entry.guid,
                            sceneGuid,
                            StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            $"Address '{request.Address}' is already owned by " +
                            $"an entry in group '{candidateGroup.Name}'.");
                    }
                }
            }
        }

        private static string ResolveScenePath(
            SceneAuthoringRequest request)
        {
            if (request.CreatesScene)
            {
                return NormalizeAssetPath(
                    request.ScenePath);
            }

            string path =
                AssetDatabase.GetAssetPath(
                    request.ExistingScene);
            if (string.IsNullOrEmpty(path))
            {
                throw new InvalidOperationException(
                    "Select an existing SceneAsset.");
            }

            return NormalizeAssetPath(path);
        }

        private static bool EnsureSceneStructure(
            UnityScene scene,
            SceneAuthoringTemplate template,
            string sceneName)
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
                throw new InvalidOperationException(
                    "The target scene is not loaded.");
            }

            List<UnitySceneRoot> roots =
                new List<UnitySceneRoot>();
            GameObject[] rootObjects =
                scene.GetRootGameObjects();

            for (int index = 0;
                 index < rootObjects.Length;
                 index++)
            {
                roots.AddRange(
                    rootObjects[index]
                        .GetComponentsInChildren<
                            UnitySceneRoot>(true));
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
                    new GameObject(
                        sceneName + "SceneRoot");
                Undo.RegisterCreatedObjectUndo(
                    rootObject,
                    "Create Scene Root");
                SceneManager.MoveGameObjectToScene(
                    rootObject,
                    scene);
                root =
                    Undo.AddComponent<UnitySceneRoot>(
                        rootObject);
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
            Undo.RegisterCreatedObjectUndo(
                services,
                "Create Scene Service Scope");
            services.transform.SetParent(
                root.transform,
                false);

            if (expectedScopeType ==
                typeof(UnityLocalSceneServiceScope))
            {
                Undo.AddComponent<
                    UnityLocalSceneServiceScope>(
                        services);
            }
            else
            {
                Undo.AddComponent<
                    UnitySharedSceneServiceScope>(
                        services);
            }

            return true;
        }

        private static Type GetExpectedScopeType(
            SceneAuthoringTemplate template)
        {
            switch (template)
            {
                case SceneAuthoringTemplate.Basic:
                    return null;

                case SceneAuthoringTemplate.LocalServices:
                    return typeof(
                        UnityLocalSceneServiceScope);

                case SceneAuthoringTemplate.SharedPersistent:
                    return typeof(
                        UnitySharedSceneServiceScope);

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(template),
                        template,
                        null);
            }
        }

        private static void AppendToCatalog(
            SceneCatalog catalog,
            GameScene config)
        {
            Undo.RecordObject(
                catalog,
                "Add Scene To Catalog");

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

        private static void RemoveFromCatalog(
            SceneCatalog catalog,
            GameScene config)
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

        private static bool Contains(
            SceneCatalog catalog,
            GameScene config)
        {
            for (int index = 0;
                 index < catalog.Scenes.Count;
                 index++)
            {
                if (ReferenceEquals(
                        catalog.Scenes[index],
                        config))
                {
                    return true;
                }
            }

            return false;
        }

        private static void RollbackAddressableEntry(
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
                    settings.RemoveAssetEntry(
                        sceneGuid,
                        true);
                    return;
                }

                AddressableAssetEntry restored =
                    settings.CreateOrMoveEntry(
                        sceneGuid,
                        previousGroup,
                        previousEntry.ReadOnly,
                        true);
                restored?.SetAddress(
                    previousAddress,
                    true);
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

        private static void ValidateValue(
            string value,
            string label)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    $"{label} is required.");
            }

            if (!string.Equals(
                    value,
                    value.Trim(),
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"{label} cannot contain leading or trailing whitespace.");
            }
        }

        private static void ValidateAssetPath(
            string path,
            string extension,
            string label)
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

            if (!normalized.EndsWith(
                    extension,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"{label} must end with '{extension}'.");
            }

            string directory =
                NormalizeAssetPath(
                    Path.GetDirectoryName(normalized));
            if (!AssetDatabase.IsValidFolder(directory))
            {
                throw new InvalidOperationException(
                    $"Folder '{directory}' does not exist.");
            }

            string fileName =
                Path.GetFileNameWithoutExtension(normalized);
            if (fileName.IndexOfAny(
                    Path.GetInvalidFileNameChars()) >= 0)
            {
                throw new InvalidOperationException(
                    $"{label} contains invalid filename characters.");
            }
        }

        private static void EnsureAssetDoesNotExist(
            string path,
            string label)
        {
            string normalized =
                NormalizeAssetPath(path);
            if (!string.IsNullOrEmpty(
                    AssetDatabase.AssetPathToGUID(
                        normalized)) ||
                File.Exists(normalized))
            {
                throw new InvalidOperationException(
                    $"{label} already exists at '{normalized}'.");
            }
        }

        private static string NormalizeAssetPath(
            string path)
        {
            return string.IsNullOrEmpty(path)
                ? path
                : path.Replace('\\', '/');
        }
    }
}
