using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Bootstrap;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.AddressableAssets;

namespace Game.Editor
{
    /// <summary>
    /// Stops a build whose game feature sets come from more than one project (a project kept only for reference would
    /// ship and join its content to the game's), or whose feature sets the build could not load at startup. A feature
    /// set missing its Addressables entry or label is found by <see cref="AddressablesManifestBuildValidator"/>.
    /// </summary>
    public sealed class GameFeatureProjectBuildValidator : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            IReadOnlyList<string> paths = FindFeatureSetPaths();
            ThrowIfAny(GameFeatureProjects.FindConflict(paths));
            foreach (string path in paths)
            {
                ThrowIfAny(GameFeatureProjects.FindLayerMismatch(
                    path, LayerOf(path)));
            }

            ThrowIfAny(FindExampleOnly(paths, LayerOf));
            ThrowIfAny(FindUnloadable(paths, report.summary.platform,
                File.Exists(Path.Combine(Addressables.BuildPath, "settings.json"))));
        }

        /// <summary>
        /// An error when a package's example is what the Editor plays: a build does not carry it. Null once the game
        /// has its own feature set.
        /// </summary>
        internal static string FindExampleOnly(IReadOnlyList<string> featureSetPaths, Func<string, GameFeatureLayer> layerOf)
        {
            if (featureSetPaths.Any(path => layerOf(path) == GameFeatureLayer.Game))
            {
                return null;
            }

            string example = featureSetPaths.FirstOrDefault(path => layerOf(path) == GameFeatureLayer.Example &&
                path.StartsWith("Packages/", StringComparison.Ordinal) && !GameFeatureProjects.IsInResources(path));
            return example == null
                ? null
                : $"The game has no feature set of its own and plays the example '{example}', which a build does not " +
                    "carry. Create the game's with Tools > Unity Architect > Game Setup.";
        }

        /// <summary>Why a build could not load the feature sets kept in Addressables, or null.</summary>
        internal static string FindUnloadable(
            IReadOnlyList<string> featureSetPaths, BuildTarget target, bool addressablesBuilt)
        {
            string path = featureSetPaths.FirstOrDefault(candidate => !GameFeatureProjects.IsInResources(candidate));
            if (path == null)
            {
                return null;
            }

            if (target == BuildTarget.WebGL)
            {
                return $"Feature set '{path}' is loaded while the application starts, which Addressables cannot do on " +
                    "WebGL. Keep it in a Resources/GameFeatures folder for this platform.";
            }

            return addressablesBuilt
                ? null
                : $"Feature set '{path}' ships in Addressables, but their content is not built. Build it from the " +
                    "Addressables Groups window, or let the player build do it (Project Settings > Addressables).";
        }

        internal static IReadOnlyList<string> FindFeatureSetPaths() => GameFeatureSetLoader.FindPaths();

        private static GameFeatureLayer LayerOf(string path) => AssetDatabase.LoadAssetAtPath<GameFeatureSet>(path).Layer;

        private static void ThrowIfAny(string error)
        {
            if (error != null)
            {
                throw new BuildFailedException(error);
            }
        }
    }
}
