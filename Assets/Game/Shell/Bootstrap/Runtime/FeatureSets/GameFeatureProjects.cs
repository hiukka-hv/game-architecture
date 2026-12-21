using System;
using System.Collections.Generic;

namespace Game.Bootstrap
{
    /// <summary>
    /// Which project each feature set belongs to, from where it lives: <c>Assets/Game/&lt;Project&gt;/...</c> is that
    /// project, a package (<c>Packages/...</c>) is a template. A game repository holds one project at a time; another
    /// one copied in would join its menu, routes and popups to the game's and be packed into its build.
    /// </summary>
    public static class GameFeatureProjects
    {
        private const string GameRoot = "Assets/Game/";

        /// <summary>The project folder of an asset path, or null when the asset is not inside one.</summary>
        public static string ProjectOf(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return null;
            }

            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(GameRoot, StringComparison.Ordinal))
            {
                return null;
            }

            int end = path.IndexOf('/', GameRoot.Length);
            return end < 0 ? null : path.Substring(GameRoot.Length, end - GameRoot.Length);
        }

        /// <summary>Whether a feature set at this path is one the application uses.</summary>
        public static bool IsFeatureSetPath(string assetPath)
        {
            return assetPath != null && assetPath.Replace('\\', '/')
                .Contains("/" + GameFeatureSet.Folder + "/", StringComparison.Ordinal);
        }

        /// <summary>Whether a feature set is packed through Resources instead of Addressables.</summary>
        public static bool IsInResources(string assetPath)
        {
            return assetPath != null && assetPath.Replace('\\', '/').Contains("/Resources/", StringComparison.Ordinal);
        }

        /// <summary>
        /// The folder a feature set's content sits in, ending in '/': the parent of its GameFeatures folder, or of
        /// the Resources folder around it.
        /// </summary>
        public static string ContentRootOf(string featureSetPath)
        {
            foreach (string folder in new[] { "/Resources/" + GameFeatureSet.Folder + "/", "/" + GameFeatureSet.Folder + "/" })
            {
                int index = featureSetPath.IndexOf(folder, StringComparison.Ordinal);
                if (index >= 0)
                {
                    return featureSetPath.Substring(0, index + 1);
                }
            }

            return featureSetPath.Substring(0, featureSetPath.LastIndexOf('/') + 1);
        }

        /// <summary>
        /// An error when a feature set from a package is marked <see cref="GameFeatureLayer.Game"/> instead of
        /// Template or Example, which would stop a game from replacing its configs; null when valid.
        /// </summary>
        public static string FindLayerMismatch(string featureSetPath, GameFeatureLayer layer)
        {
            string path = (featureSetPath ?? string.Empty).Replace('\\', '/');
            return path.StartsWith("Packages/", StringComparison.Ordinal) && layer == GameFeatureLayer.Game
                ? $"Feature set '{path}' comes from a package but its Layer is {layer}; set it to Template " +
                    "or Example."
                : null;
        }

        /// <summary>An error naming the projects when feature sets come from more than one; null when valid.</summary>
        public static string FindConflict(IEnumerable<string> featureSetPaths)
        {
            if (featureSetPaths == null)
            {
                throw new ArgumentNullException(nameof(featureSetPaths));
            }

            var projects = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string path in featureSetPaths)
            {
                string project = ProjectOf(path);
                if (project != null)
                {
                    projects.Add(project);
                }
            }

            return projects.Count <= 1
                ? null
                : $"Game feature sets come from {projects.Count} projects ({string.Join(", ", projects)}); only one " +
                  "project may be active. Move the projects you only keep for reference out of Assets, or delete " +
                  "their GameFeatures folders.";
        }
    }
}
