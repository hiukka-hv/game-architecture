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
    internal static partial class SceneAuthoringService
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
