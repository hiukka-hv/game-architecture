using System.Collections.Generic;
using Game.Bootstrap;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Game.Editor
{
    /// <summary>
    /// Stops a build whose game feature sets come from more than one project: everything under Resources is packed,
    /// so a project kept only for reference would ship and join its content to the game's.
    /// </summary>
    public sealed class GameFeatureProjectBuildValidator : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            string conflict = GameFeatureProjects.FindConflict(FindFeatureSetPaths());
            if (conflict != null)
            {
                throw new BuildFailedException(conflict);
            }

            foreach (string path in FindFeatureSetPaths())
            {
                string mismatch = GameFeatureProjects.FindLayerMismatch(
                    path, AssetDatabase.LoadAssetAtPath<GameFeatureSet>(path).Layer);
                if (mismatch != null)
                {
                    throw new BuildFailedException(mismatch);
                }
            }
        }

        internal static IReadOnlyList<string> FindFeatureSetPaths()
        {
            var paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(GameFeatureSet)))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/Resources/" + GameFeatureSet.ResourcesFolder + "/"))
                {
                    paths.Add(path);
                }
            }

            return paths;
        }
    }
}
