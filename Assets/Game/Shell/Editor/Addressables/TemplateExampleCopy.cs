using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Copies a template's example (an asset under a package's <c>&lt;Scene&gt;/Examples/</c> folder, or of a sample
    /// imported into <c>Assets/Samples</c>) into the game,
    /// to the same scene folder of <c>Assets/Game/&lt;Game&gt;</c>, named after the game, with a new GUID: the game
    /// then owns the copy and changes it freely. References inside the copy still point at the package; copy those
    /// examples too, or the build stops (<see cref="TemplateExampleReferences"/>). Editor only.
    /// </summary>
    internal static class TemplateExampleCopy
    {
        private const string MenuPath = "Assets/Unity Architect/Copy Example To Game";

        [MenuItem(MenuPath, true)]
        private static bool CanCopy() =>
            Selection.assetGUIDs.Select(AssetDatabase.GUIDToAssetPath).Any(TemplateExampleReferences.IsPackagedExample);

        [MenuItem(MenuPath)]
        private static void CopySelection()
        {
            string project = FindGameFolder();
            if (project == null)
            {
                EditorUtility.DisplayDialog("Copy Example To Game",
                    "No game feature set under Assets/Game/<Game>/Resources/GameFeatures, so there is no game folder " +
                    "to copy into.", "OK");
                return;
            }

            foreach (string source in Selection.assetGUIDs.Select(AssetDatabase.GUIDToAssetPath)
                         .Where(TemplateExampleReferences.IsPackagedExample))
            {
                string destination = Destination(source, project);
                if (File.Exists(destination))
                {
                    Debug.LogWarning($"{destination} already exists; {source} was not copied.");
                    continue;
                }

                CreateFolders(Path.GetDirectoryName(destination)?.Replace('\\', '/'));
                if (!AssetDatabase.CopyAsset(source, destination))
                {
                    Debug.LogError($"Could not copy {source} to {destination}.");
                    continue;
                }

                Debug.Log($"Copied {source} to {destination}. Point the game at the copy.",
                    AssetDatabase.LoadMainAssetAtPath(destination));
            }
        }

        /// <summary>
        /// Where an example goes in the game: <c>…/&lt;Scene&gt;/Examples/&lt;rest&gt;</c> becomes
        /// <c>&lt;project&gt;/&lt;Scene&gt;/&lt;rest&gt;</c>, the file prefixed with the game's name unless it has it.
        /// Null when the path is not an example.
        /// </summary>
        internal static string Destination(string source, string projectFolder)
        {
            string scene;
            string rest;
            if (source.StartsWith(TemplateExampleReferences.SamplesFolder, StringComparison.Ordinal))
            {
                // Assets/Samples/<Package>/<Version>/<Sample>/<rest> keeps the sample's folder: <project>/<Sample>/<rest>.
                string[] segments = source.Split('/');
                if (segments.Length < 6)
                {
                    return null;
                }

                scene = segments[4];
                rest = string.Join("/", segments.Skip(5));
            }
            else
            {
                int examples = source.IndexOf(TemplateExampleReferences.ExamplesFolder, StringComparison.Ordinal);
                if (examples < 0)
                {
                    return null;
                }

                scene = Path.GetFileName(source.Substring(0, examples));
                rest = source.Substring(examples + TemplateExampleReferences.ExamplesFolder.Length);
            }

            string game = Path.GetFileName(projectFolder);
            string folder = Path.GetDirectoryName(rest)?.Replace('\\', '/');
            string file = Path.GetFileName(rest);
            if (!file.StartsWith(game, StringComparison.Ordinal))
            {
                file = game + file;
            }

            return string.IsNullOrEmpty(folder)
                ? $"{projectFolder}/{scene}/{file}"
                : $"{projectFolder}/{scene}/{folder}/{file}";
        }

        internal static string FindGameFolder()
        {
            string featureSet = GameFeatureProjectBuildValidator.FindFeatureSetPaths()
                .FirstOrDefault(path => path.StartsWith("Assets/Game/", StringComparison.Ordinal));
            return featureSet == null ? null : string.Join("/", featureSet.Split('/').Take(3));
        }

        private static void CreateFolders(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            CreateFolders(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
