using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityArchitect.Platforms.Unity.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    public static class SceneCatalogEditorUtility
    {
        public static SceneCatalog FindDefaultCatalog()
        {
            string[] guids = AssetDatabase.FindAssets("t:SceneCatalog");
            if (guids.Length == 0)
            {
                return null;
            }

            Array.Sort(guids, StringComparer.Ordinal);
            return AssetDatabase.LoadAssetAtPath<SceneCatalog>(
                AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        public static SceneCatalog CreateCatalogAsset()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException(
                    "Exit Play Mode before creating a SceneCatalog asset.");
            }

            SceneCatalog existing = FindDefaultCatalog();
            if (existing != null)
            {
                return existing;
            }

            string assetPath =
                EditorUtility.SaveFilePanelInProject(
                    "Create Scene Catalog",
                    "SceneCatalog",
                    "asset",
                    "Choose the project folder and name for the SceneCatalog asset.",
                    "Assets");
            if (string.IsNullOrEmpty(assetPath))
            {
                return null;
            }

            if (!assetPath.StartsWith(
                    "Assets/",
                    StringComparison.Ordinal) ||
                !string.IsNullOrEmpty(
                    AssetDatabase.AssetPathToGUID(assetPath)))
            {
                throw new InvalidOperationException(
                    $"Cannot create SceneCatalog at '{assetPath}'. Choose " +
                    "an unused path inside the project's Assets folder.");
            }

            SceneCatalog catalog =
                ScriptableObject.CreateInstance<SceneCatalog>();
            try
            {
                AssetDatabase.CreateAsset(catalog, assetPath);
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(catalog);
                throw;
            }

            Undo.RegisterCreatedObjectUndo(
                catalog,
                "Create Scene Catalog");
            AssetDatabase.SaveAssets();
            Selection.activeObject = catalog;
            EditorGUIUtility.PingObject(catalog);
            return catalog;
        }

        public static AddressableAssetSettings
            CreateDefaultAddressableSettings()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                throw new InvalidOperationException(
                    "Wait for the Editor to be idle and exit Play Mode " +
                    "before creating Addressables Settings.");
            }

            AddressableAssetSettings existing =
                AddressableAssetSettingsDefaultObject.Settings;
            if (existing != null)
            {
                return existing;
            }

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.GetSettings(true);
            if (settings == null)
            {
                throw new InvalidOperationException(
                    "Addressables did not create its default settings asset.");
            }

            AssetDatabase.SaveAssets();
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
            return settings;
        }

        public static bool TryResolveScene(
            GameScene scene,
            out SceneAsset sceneAsset,
            out string scenePath,
            out string groupName,
            out string error)
        {
            sceneAsset = null;
            scenePath = null;
            groupName = null;

            if (scene == null)
            {
                error = "GameScene is null.";
                return false;
            }

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                error = "AddressableAssetSettings is not configured.";
                return false;
            }

            IReadOnlyList<AddressableAssetGroup> groups = settings.groups;
            AddressableAssetEntry matchedEntry = null;
            AddressableAssetGroup matchedGroup = null;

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
                    if (entry == null ||
                        !string.Equals(
                            entry.address,
                            scene.Address,
                            StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (matchedEntry != null)
                    {
                        error =
                            $"Address '{scene.Address}' exists more than once " +
                            "in Addressables settings.";
                        return false;
                    }

                    matchedEntry = entry;
                    matchedGroup = group;
                }
            }

            if (matchedEntry == null)
            {
                error =
                    $"Address '{scene.Address}' is not present in Addressables settings.";
                return false;
            }

            scenePath = AssetDatabase.GUIDToAssetPath(matchedEntry.guid);
            sceneAsset =
                AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
            groupName = matchedGroup.Name;

            if (sceneAsset == null)
            {
                error =
                    $"Address '{scene.Address}' does not reference a SceneAsset.";
                return false;
            }

            error = null;
            return true;
        }

        public static bool OpenScene(GameScene scene)
        {
            if (!TryResolveScene(
                    scene,
                    out SceneAsset _,
                    out string scenePath,
                    out string _,
                    out string error))
            {
                EditorUtility.DisplayDialog(
                    "Open Catalog Scene",
                    error,
                    "OK");
                return false;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog(
                    "Open Catalog Scene",
                    "Exit Play Mode before opening another scene.",
                    "OK");
                return false;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return false;
            }

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            return true;
        }

        public static bool IsCatalogScenePath(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath))
            {
                return false;
            }

            string[] catalogGuids =
                AssetDatabase.FindAssets("t:SceneCatalog");

            for (int catalogIndex = 0;
                 catalogIndex < catalogGuids.Length;
                 catalogIndex++)
            {
                SceneCatalog catalog =
                    AssetDatabase.LoadAssetAtPath<SceneCatalog>(
                        AssetDatabase.GUIDToAssetPath(
                            catalogGuids[catalogIndex]));
                if (catalog == null)
                {
                    continue;
                }

                for (int sceneIndex = 0;
                     sceneIndex < catalog.Scenes.Count;
                     sceneIndex++)
                {
                    if (TryResolveScene(
                            catalog.Scenes[sceneIndex],
                            out SceneAsset _,
                            out string candidatePath,
                            out string _,
                            out string _) &&
                        string.Equals(
                            candidatePath,
                            scenePath,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static SceneAsset FindBootstrapScene(
            out string scenePath)
        {
            EditorBuildSettingsScene[] buildScenes =
                EditorBuildSettings.scenes;

            for (int index = 0; index < buildScenes.Length; index++)
            {
                EditorBuildSettingsScene buildScene = buildScenes[index];
                if (!buildScene.enabled ||
                    !string.Equals(
                        System.IO.Path.GetFileNameWithoutExtension(
                            buildScene.path),
                        "Bootstrap",
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                SceneAsset sceneAsset =
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(
                        buildScene.path);
                if (sceneAsset != null)
                {
                    scenePath = buildScene.path;
                    return sceneAsset;
                }
            }

            scenePath = null;
            return null;
        }
    }

    [InitializeOnLoad]
    internal static class SceneCatalogPlayModeCoordinator
    {
        private const string EnabledPreference =
            "UnityArchitect.SceneCatalog.PlayThroughBootstrap";
        private const string OverrideSession =
            "UnityArchitect.SceneCatalog.OverrideActive";
        private const string PreviousStartSceneSession =
            "UnityArchitect.SceneCatalog.PreviousStartScene";

        static SceneCatalogPlayModeCoordinator()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(EnabledPreference, true);
            set => EditorPrefs.SetBool(EnabledPreference, value);
        }

        [MenuItem(
            "Tools/Unity Architect/Scenes/Play Catalog Scenes Through Bootstrap")]
        private static void ToggleEnabled()
        {
            Enabled = !Enabled;
        }

        [MenuItem(
            "Tools/Unity Architect/Scenes/Play Catalog Scenes Through Bootstrap",
            true)]
        private static bool ValidateToggleEnabled()
        {
            Menu.SetChecked(
                "Tools/Unity Architect/Scenes/Play Catalog Scenes Through Bootstrap",
                Enabled);
            return true;
        }

        public static void Play(GameScene scene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (!SceneCatalogEditorUtility.OpenScene(scene) ||
                !TryApplyBootstrapOverride(true))
            {
                return;
            }

            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeChanged(
            PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode && Enabled)
            {
                string activePath =
                    SceneManager.GetActiveScene().path;
                if (SceneCatalogEditorUtility.IsCatalogScenePath(activePath))
                {
                    TryApplyBootstrapOverride(false);
                }
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                RestorePreviousStartScene();
            }
        }

        private static bool TryApplyBootstrapOverride(
            bool showDialog)
        {
            SceneAsset bootstrap =
                SceneCatalogEditorUtility.FindBootstrapScene(
                    out string bootstrapPath);
            if (bootstrap == null)
            {
                const string message =
                    "An enabled Bootstrap scene was not found in Build Settings.";
                if (showDialog)
                {
                    EditorUtility.DisplayDialog(
                        "Play Catalog Scene",
                        message,
                        "OK");
                }
                else
                {
                    Debug.LogError(message);
                    EditorApplication.ExitPlaymode();
                }

                return false;
            }

            if (!SessionState.GetBool(OverrideSession, false))
            {
                SceneAsset previous =
                    EditorSceneManager.playModeStartScene;
                SessionState.SetString(
                    PreviousStartSceneSession,
                    previous == null
                        ? string.Empty
                        : AssetDatabase.GetAssetPath(previous));
                SessionState.SetBool(OverrideSession, true);
            }

            EditorSceneManager.playModeStartScene = bootstrap;
            Debug.Log(
                $"Playing catalog scene through Bootstrap: {bootstrapPath}");
            return true;
        }

        private static void RestorePreviousStartScene()
        {
            if (!SessionState.GetBool(OverrideSession, false))
            {
                return;
            }

            string previousPath =
                SessionState.GetString(
                    PreviousStartSceneSession,
                    string.Empty);
            EditorSceneManager.playModeStartScene =
                string.IsNullOrEmpty(previousPath)
                    ? null
                    : AssetDatabase.LoadAssetAtPath<SceneAsset>(
                        previousPath);

            SessionState.EraseBool(OverrideSession);
            SessionState.EraseString(PreviousStartSceneSession);
        }
    }
}
