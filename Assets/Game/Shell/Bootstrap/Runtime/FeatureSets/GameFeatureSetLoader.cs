using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#else
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
#endif

namespace Game.Bootstrap
{
    /// <summary>
    /// Finds every feature set of the project. The Editor reads them from the project, so nothing has to be built
    /// first; a build reads the ones Addressables carries under <see cref="GameFeatureSet.Label"/> and the ones an
    /// older project keeps in <c>Resources/GameFeatures</c>. Composition is synchronous, so the build waits for the
    /// local bundles; they stay loaded until the application quits, because its installers use them. Main thread only.
    /// </summary>
    internal static class GameFeatureSetLoader
    {
#if UNITY_EDITOR
        internal static IReadOnlyList<string> FindPaths()
        {
            var paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(GameFeatureSet)))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (GameFeatureProjects.IsFeatureSetPath(path))
                {
                    paths.Add(path);
                }
            }

            return paths;
        }

        internal static IReadOnlyList<GameFeatureSet> LoadAll()
        {
            var featureSets = new List<GameFeatureSet>();
            foreach (string path in FindPaths())
            {
                featureSets.Add(AssetDatabase.LoadAssetAtPath<GameFeatureSet>(path));
            }

            return featureSets;
        }
#else
        internal static IReadOnlyList<GameFeatureSet> LoadAll()
        {
            var featureSets = new List<GameFeatureSet>(Resources.LoadAll<GameFeatureSet>(GameFeatureSet.Folder));
            AsyncOperationHandle<IList<IResourceLocation>> locations =
                Addressables.LoadResourceLocationsAsync(GameFeatureSet.Label, typeof(GameFeatureSet));
            try
            {
                IList<IResourceLocation> found = Wait(locations);
                if (found.Count > 0)
                {
                    featureSets.AddRange(Wait(Addressables.LoadAssetsAsync<GameFeatureSet>(found, null)));
                }
            }
            finally
            {
                if (locations.IsValid())
                {
                    Addressables.Release(locations);
                }
            }

            return featureSets;
        }

        private static T Wait<T>(AsyncOperationHandle<T> handle)
        {
            T result = handle.WaitForCompletion();
            return handle.Status == AsyncOperationStatus.Succeeded
                ? result
                : throw new InvalidOperationException(
                    "The game feature sets could not be loaded from Addressables.", handle.OperationException);
        }
#endif
    }
}
