using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Audio.Editor;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Scene.Editor;

namespace Game.Editor
{
    internal static partial class ArchitectureProjectAnalyzer
    {
        private const string PersistentScenePath = "Assets/Game/Scenes/Application/Persistent.unity";

        private static readonly KeyValuePair<Type, string>[] RequiredPersistentComponents =
        {
            new KeyValuePair<Type, string>(typeof(UnitySharedSceneServiceScope), "Shared Service Scope"),
            new KeyValuePair<Type, string>(typeof(Game.Persistent.SaveServiceInstaller), "Save"),
            new KeyValuePair<Type, string>(typeof(Game.Persistent.SettingsServiceInstaller), "Settings"),
            new KeyValuePair<Type, string>(typeof(Game.Persistent.SchedulerServiceInstaller), "Scheduler"),
            new KeyValuePair<Type, string>(typeof(Game.Persistent.NetworkServiceInstaller), "Network"),
            new KeyValuePair<Type, string>(typeof(Game.Persistent.LocalizationServiceInstaller), "Localization"),
            new KeyValuePair<Type, string>(typeof(Game.Persistent.GameObjectPoolServiceInstaller), "GameObject Pool"),
            new KeyValuePair<Type, string>(typeof(Game.Persistent.AudioServiceInstaller), "Audio")
        };

        private static void ValidatePersistentServiceLayout(
            List<ArchitectureValidationResult> results)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(PersistentScenePath) == null)
            {
                results.Add(new ArchitectureValidationResult(false, "Persistent Services",
                    "Persistent scene is missing or cannot be loaded.", PersistentScenePath));
                return;
            }

            UnityEngine.SceneManagement.Scene scene = default;

            try
            {
                scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene(PersistentScenePath);
                List<Component> components = CollectComponents(scene);
                ValidateRequiredComponents(components, results);
                ValidateInstallerScopes(components, results);
            }
            catch (Exception exception)
            {
                results.Add(new ArchitectureValidationResult(false, "Persistent Services",
                    "Could not inspect persistent scene: " + exception.Message, PersistentScenePath));
            }
            finally
            {
                if (scene.IsValid())
                {
                    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
                }
            }
        }

        private static List<Component> CollectComponents(UnityEngine.SceneManagement.Scene scene)
        {
            var components = new List<Component>();

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Component component in root.GetComponentsInChildren<Component>(true))
                {
                    if (component != null)
                    {
                        components.Add(component);
                    }
                }
            }

            return components;
        }

        private static void ValidateRequiredComponents(
            List<Component> components,
            List<ArchitectureValidationResult> results)
        {
            foreach (KeyValuePair<Type, string> required in RequiredPersistentComponents)
            {
                Type expectedType = required.Key;
                Component found = null;
                int count = 0;

                foreach (Component component in components)
                {
                    if (component.GetType() == expectedType)
                    {
                        found = component;
                        count++;
                    }
                }

                bool active = found != null && found.gameObject.activeInHierarchy &&
                    (!(found is Behaviour behaviour) || behaviour.isActiveAndEnabled);
                bool scoped = expectedType == typeof(UnitySharedSceneServiceScope) ||
                    found != null && found.GetComponentInParent<UnitySharedSceneServiceScope>() != null;
                string message = count != 1
                    ? $"Expected one component, found {count}."
                    : !active ? "Required component is inactive."
                    : !scoped ? "Installer is outside the shared service scope."
                    : "Exactly one active component is registered in the expected scope.";

                results.Add(new ArchitectureValidationResult(
                    count == 1 && active && scoped,
                    "Persistent: " + required.Value,
                    message,
                    PersistentScenePath));
            }
        }

        /// <summary>Reports installers placed outside the shared scope and installer types present twice.</summary>
        private static void ValidateInstallerScopes(
            List<Component> components,
            List<ArchitectureValidationResult> results)
        {
            var installerCounts = new Dictionary<Type, int>();

            foreach (Component component in components)
            {
                if (!(component is UnitySceneServiceInstaller installer))
                {
                    continue;
                }

                Type type = installer.GetType();
                installerCounts.TryGetValue(type, out int count);
                installerCounts[type] = count + 1;

                if (installer.GetComponentInParent<UnitySharedSceneServiceScope>() == null)
                {
                    results.Add(new ArchitectureValidationResult(false,
                        "Persistent Installer: " + type.Name,
                        "Installer is outside the shared service scope.", PersistentScenePath));
                }
            }

            foreach (KeyValuePair<Type, int> entry in installerCounts)
            {
                if (entry.Value > 1)
                {
                    results.Add(new ArchitectureValidationResult(false,
                        "Persistent Installer: " + entry.Key.Name,
                        $"Duplicate installer components: {entry.Value}.", PersistentScenePath));
                }
            }
        }

        private static void ValidateCoreModules(
            List<ArchitectureValidationResult> results)
        {
            string[] requiredModules =
            {
                "UnityArchitect.Systems.Time.TimeModule",
                "UnityArchitect.Systems.Pooling.PoolingModule",
                "UnityArchitect.Platforms.Unity.Timing.UnityTimeModule",
                "UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule",
                "UnityArchitect.Systems.Network.NetworkModule",
                "UnityArchitect.Platforms.Unity.Network.UnityNetworkModule",
                "UnityArchitect.Systems.Localization.LocalizationModule",
                "UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolModule"
            };

            HashSet<string> discovered = new HashSet<string>();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<IModule>())
            {
                if (!IsTestAssemblyType(type))
                {
                    discovered.Add(type.FullName);
                }
            }

            for (int index = 0; index < requiredModules.Length; index++)
            {
                string moduleName = requiredModules[index];
                bool found = discovered.Contains(moduleName);

                results.Add(
                    new ArchitectureValidationResult(
                        found,
                        "Core Module: " +
                        moduleName.Substring(moduleName.LastIndexOf('.') + 1),
                        found
                            ? "Compiled and discoverable."
                            : "Module is missing from compiled assemblies.",
                        null));
            }
        }

        private static void ValidateAllAssetsWithMethod(
            List<ArchitectureValidationResult> results,
            string methodName)
        {
            string[] guids = AssetDatabase.FindAssets(
                "t:ScriptableObject",
                new[] { "Assets/Game/Configs" });

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                ScriptableObject asset =
                    AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);

                if (asset == null)
                {
                    continue;
                }

                var method = asset.GetType().GetMethod(
                    methodName,
                    Type.EmptyTypes);

                if (method == null)
                {
                    continue;
                }

                try
                {
                    method.Invoke(asset, null);
                    results.Add(
                        new ArchitectureValidationResult(
                            true,
                            asset.name,
                            "Valid",
                            path));
                }
                catch (Exception exception)
                {
                    Exception cause =
                        exception.InnerException ?? exception;
                    results.Add(
                        new ArchitectureValidationResult(
                            false,
                            asset.name,
                            cause.Message,
                            path));
                }
            }
        }

        private static void ValidateBuildScenes(
            List<ArchitectureValidationResult> results)
        {
            EditorBuildSettingsScene[] scenes =
                EditorBuildSettings.scenes;

            if (scenes.Length == 0)
            {
                results.Add(
                    new ArchitectureValidationResult(
                        false,
                        "Build Scenes",
                        "No scenes are configured.",
                        null));
                return;
            }

            bool bootstrapFirst =
                scenes[0].enabled &&
                Path.GetFileNameWithoutExtension(scenes[0].path) ==
                "Bootstrap";

            results.Add(
                new ArchitectureValidationResult(
                    bootstrapFirst,
                    "Bootstrap Scene",
                    bootstrapFirst
                        ? "Bootstrap is the first enabled build scene."
                        : "Bootstrap must be the first enabled build scene.",
                    bootstrapFirst ? scenes[0].path : null));
        }

        private static void ValidateSettingsComposition(
            List<ArchitectureValidationResult> results)
        {
            Game.Settings.GameSettingsDefaults defaults =
                SettingsEditorUtility.FindDefaults();
            UnityArchitect.Platforms.Unity.Localization.LocalizationConfig
                localization =
                    SettingsEditorUtility.FindLocalization();
            UnityArchitect.Platforms.Unity.Quality.QualityConfig quality =
                SettingsEditorUtility.FindQuality();

            try
            {
                SettingsEditorUtility.Validate(
                    defaults,
                    localization,
                    quality);
                results.Add(
                    new ArchitectureValidationResult(
                        true,
                        "Settings Composition",
                        $"Defaults locale '{defaults.LanguageCode}' and " +
                        $"quality preset '{defaults.QualityPresetId}' are " +
                        "registered.",
                        AssetDatabase.GetAssetPath(defaults)));
            }
            catch (Exception exception)
            {
                results.Add(
                    new ArchitectureValidationResult(
                        false,
                        "Settings Composition",
                        exception.Message,
                        defaults == null
                            ? null
                            : AssetDatabase.GetAssetPath(defaults)));
            }
        }

        private static void ValidateAudioAddressables(
            List<ArchitectureValidationResult> results)
        {
            List<AudioEntryInfo> entries =
                new List<AudioEntryInfo>();
            List<string> issues =
                new List<string>();

            AudioAddressableEditorUtility.CollectEntries(entries, issues);

            if (issues.Count == 0)
            {
                results.Add(
                    new ArchitectureValidationResult(
                        true,
                        "Audio Addressables",
                        $"{entries.Count} direct AudioClip address(es) valid.",
                        null));
                return;
            }

            for (int index = 0; index < issues.Count; index++)
            {
                results.Add(
                    new ArchitectureValidationResult(
                        false,
                        "Audio Addressables",
                        issues[index],
                        null));
            }
        }

        private static void ValidateSceneCatalogEntries(
            List<ArchitectureValidationResult> results)
        {
            string[] guids = AssetDatabase.FindAssets("t:SceneCatalog");
            if (guids.Length == 0)
            {
                results.Add(
                    new ArchitectureValidationResult(
                        false,
                        "Scene Catalog",
                        "No SceneCatalog asset was found.",
                        null));
                return;
            }

            for (int catalogIndex = 0;
                 catalogIndex < guids.Length;
                 catalogIndex++)
            {
                string catalogPath =
                    AssetDatabase.GUIDToAssetPath(guids[catalogIndex]);
                SceneCatalog catalog =
                    AssetDatabase.LoadAssetAtPath<
                        SceneCatalog>(catalogPath);

                if (catalog == null)
                {
                    continue;
                }

                for (int sceneIndex = 0;
                     sceneIndex < catalog.Scenes.Count;
                     sceneIndex++)
                {
                    GameScene scene =
                        catalog.Scenes[sceneIndex];
                    bool valid =
                        SceneCatalogEditorUtility.TryResolveScene(
                            scene,
                            out SceneAsset _,
                            out string scenePath,
                            out string groupName,
                            out string error);

                    results.Add(
                        new ArchitectureValidationResult(
                            valid,
                            "Catalog Scene: " +
                            (scene == null
                                ? $"Entry {sceneIndex}"
                                : scene.Id),
                            valid
                                ? $"{groupName} · {scenePath}"
                                : error,
                            valid ? scenePath : catalogPath));
                }
            }
        }

        private static void ValidateAssemblyDefinitions(
            List<ArchitectureValidationResult> results)
        {
            string[] guids = AssetDatabase.FindAssets(
                "t:AssemblyDefinitionAsset",
                new[] { "Assets/UnityArchitect", "Assets/Game" });

            for (int index = 0; index < guids.Length; index++)
            {
                string path =
                    AssetDatabase.GUIDToAssetPath(guids[index]);

                try
                {
                    string json = File.ReadAllText(path);
                    JsonUtility.FromJson<AssemblyDefinitionProbe>(json);
                    results.Add(
                        new ArchitectureValidationResult(
                            true,
                            Path.GetFileName(path),
                            "JSON valid",
                            path));
                }
                catch (Exception exception)
                {
                    results.Add(
                        new ArchitectureValidationResult(
                            false,
                            Path.GetFileName(path),
                            exception.Message,
                            path));
                }
            }
        }

        [Serializable]
        private sealed class AssemblyDefinitionProbe
        {
            public string name = string.Empty;
        }
    }
}
