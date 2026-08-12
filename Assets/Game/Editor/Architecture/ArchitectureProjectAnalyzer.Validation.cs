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
        private static void ValidatePersistentServiceLayout(
            List<ArchitectureValidationResult> results)
        {
            const string scenePath = "Assets/Scenes/Persistent.unity";

            if (!File.Exists(scenePath))
            {
                results.Add(
                    new ArchitectureValidationResult(
                        false,
                        "Persistent Services",
                        "Persistent scene is missing.",
                        null));
                return;
            }

            string yaml = File.ReadAllText(scenePath);
            string[,] installers =
            {
                { "b8124c33b7d440c0ad852596dcfdadca", "Shared Service Scope" },
                { "0253eb34d136438385b5771a1adfa51c", "Save" },
                { "7a0030419afc4330844e814be0184e2b", "Settings" },
                { "a725525924f64debbd9964fd3943e0ca", "Feature Flags" },
                { "7bb1eea47ff443cc8f29d122e073ec4a", "Scheduler" },
                { "88ecee3d77af48078f6949cc09bd7243", "Network" },
                { "737183eb791a4256b8e654bdb3a68684", "Localization" },
                { "3df4ce3c66f34104aa4796677d27fdc0", "GameObject Pool" },
                { "30cbe9cfac2f4c47876aaf745a395438", "Audio" }
            };

            for (int index = 0; index < installers.GetLength(0); index++)
            {
                string guid = installers[index, 0];
                string displayName = installers[index, 1];
                int count = CountOccurrences(yaml, "guid: " + guid);
                bool valid = count == 1;

                results.Add(
                    new ArchitectureValidationResult(
                        valid,
                        "Persistent: " + displayName,
                        valid
                            ? "Exactly one installer is present."
                            : $"Expected one installer, found {count}.",
                        scenePath));
            }
        }

        private static void ValidateCoreModules(
            List<ArchitectureValidationResult> results)
        {
            string[] requiredModules =
            {
                "UnityArchitect.Systems.Events.EventModule",
                "UnityArchitect.Systems.Time.TimeModule",
                "UnityArchitect.Systems.Pooling.PoolingModule",
                "UnityArchitect.Platforms.Unity.Timing.UnityTimeModule",
                "UnityArchitect.Systems.FeatureFlags.FeatureFlagModule",
                "UnityArchitect.Platforms.Unity.Timing.UnitySchedulerModule",
                "UnityArchitect.Systems.Network.NetworkModule",
                "UnityArchitect.Platforms.Unity.Network.UnityNetworkModule",
                "UnityArchitect.Systems.Localization.LocalizationModule",
                "UnityArchitect.Platforms.Unity.Pooling.UnityGameObjectPoolModule"
            };

            HashSet<string> discovered = new HashSet<string>();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<IModule>())
            {
                discovered.Add(type.FullName);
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

        private static int CountOccurrences(
            string value,
            string search)
        {
            int count = 0;
            int index = 0;

            while ((index = value.IndexOf(
                       search,
                       index,
                       StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += search.Length;
            }

            return count;
        }

        [Serializable]
        private sealed class AssemblyDefinitionProbe
        {
            public string name = string.Empty;
        }
    }
}
