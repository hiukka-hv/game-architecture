using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy.Editor
{
    public static partial class PrivacyManagerEditorUtility
    {
        private sealed class SceneDependencyEntry
        {
            public string ScenePath { get; }
            public string[] Dependencies { get; }

            public SceneDependencyEntry(string scenePath, string[] dependencies)
            {
                ScenePath = scenePath;
                Dependencies = dependencies;
            }
        }

        public static string[] GetReferencingScenes(UnityEngine.Object asset)
        {
            if (asset == null)
            {
                return Array.Empty<string>();
            }

            string assetPath = AssetDatabase.GetAssetPath(asset);

            if (string.IsNullOrWhiteSpace(assetPath))
            {
                return Array.Empty<string>();
            }

            if (ReferencingScenesByAssetPath.TryGetValue(assetPath, out string[] cached))
            {
                return cached;
            }

            EnsureSceneDependencySnapshot();
            var result = new List<string>();

            for (int index = 0;
                 index < _sceneDependencySnapshot.Length;
                 index++)
            {
                SceneDependencyEntry scene =
                    _sceneDependencySnapshot[index];

                for (int dependencyIndex = 0;
                     dependencyIndex < scene.Dependencies.Length;
                     dependencyIndex++)
                {
                    if (!string.Equals(scene.Dependencies[dependencyIndex], assetPath, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    result.Add(scene.ScenePath);
                    break;
                }
            }

            result.Sort(StringComparer.Ordinal);
            string[] scenePaths = result.ToArray();
            ReferencingScenesByAssetPath.Add(assetPath, scenePaths);
            return scenePaths;
        }

        private static void EnsureSceneDependencySnapshot()
        {
            if (_sceneDependencySnapshot != null)
            {
                return;
            }

            SceneReferenceScanCountForTests++;
            string[] sceneGuids = AssetDatabase.FindAssets(
                "t:Scene",
                new[] { "Assets" });
            var scenes = new List<SceneDependencyEntry>(sceneGuids.Length);

            for (int index = 0; index < sceneGuids.Length; index++)
            {
                string scenePath = AssetDatabase.GUIDToAssetPath(sceneGuids[index]);
                scenes.Add(new SceneDependencyEntry( scenePath, AssetDatabase.GetDependencies(scenePath, true)));
            }

            scenes.Sort((left, right) => string.Compare( left.ScenePath, right.ScenePath, StringComparison.Ordinal));
            _sceneDependencySnapshot = scenes.ToArray();
        }

        public static void InvalidateProjectStateCache()
        {
            _activeProviders = null;
            _activeConfigurations = null;
            _sceneDependencySnapshot = null;
            ReferencingScenesByAssetPath.Clear();
        }

        public static PrivacyConfiguration[] GetActiveConfigurations()
        {
            if (_activeConfigurations != null)
            {
                return _activeConfigurations;
            }

            string[] guids = AssetDatabase.FindAssets(
                $"t:{nameof(PrivacyConfiguration)}");
            var active = new List<PrivacyConfiguration>();

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                var configuration = AssetDatabase.LoadAssetAtPath<
                    PrivacyConfiguration>(path);

                if (configuration != null &&
                    GetReferencingScenes(configuration).Length > 0)
                {
                    active.Add(configuration);
                }
            }

            active.Sort(
                (left, right) => string.Compare(
                    AssetDatabase.GetAssetPath(left),
                    AssetDatabase.GetAssetPath(right),
                    StringComparison.Ordinal));
            _activeConfigurations = active.ToArray();
            return _activeConfigurations;
        }
    }
}
