using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Moves a content sample imported into <c>Assets/Samples/&lt;Package&gt;/&lt;Version&gt;/&lt;Sample&gt;</c> (the scenes,
    /// prefabs and configs a package ships beside its scripts) into the game: <c>&lt;Sample&gt;/&lt;rest&gt;</c> becomes
    /// <c>Assets/Game/&lt;Game&gt;/&lt;rest&gt;</c>, each file named after the game. Moving keeps every GUID, so what
    /// pointed at the package's or the sample's assets now points at the game's, and the game owns and edits them.
    /// A file whose destination already exists stays in the sample and is reported. Editor only.
    /// </summary>
    internal static class GameSampleMove
    {
        private const string MenuPath = "Assets/Unity Architect/Move Samples To Game";
        private const string SamplesFolder = "Assets/Samples/";
        private const int SampleRootDepth = 5;

        internal sealed class Result
        {
            public List<string> Moved { get; } = new List<string>();

            public List<string> Kept { get; } = new List<string>();
        }

        [MenuItem(MenuPath, true)]
        private static bool CanMove() => SelectedSampleRoots().Any();

        [MenuItem(MenuPath)]
        private static void MoveSelection()
        {
            string project = TemplateExampleCopy.FindGameFolder();
            if (project == null)
            {
                EditorUtility.DisplayDialog("Move Samples To Game",
                    "No game feature set under Assets/Game/<Game>/Resources/GameFeatures, so there is no game folder " +
                    "to move into.", "OK");
                return;
            }

            foreach (string root in SelectedSampleRoots().ToList())
            {
                Result result = Move(root, project);
                Debug.Log($"Moved {result.Moved.Count} assets of {root} into {project}." + (result.Kept.Count == 0
                    ? string.Empty
                    : $" {result.Kept.Count} stayed because the game already has a file there:\n" +
                      string.Join("\n", result.Kept)));
            }
        }

        /// <summary>Moves every asset of an imported sample into the game folder; see the class summary.</summary>
        internal static Result Move(string sampleRoot, string projectFolder)
        {
            sampleRoot = sampleRoot.TrimEnd('/');
            var result = new Result();
            string[] assets = AssetDatabase.FindAssets(string.Empty, new[] { sampleRoot })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => !AssetDatabase.IsValidFolder(path))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
            foreach (string source in assets)
            {
                string destination = Destination(source, sampleRoot, projectFolder);
                if (File.Exists(destination))
                {
                    result.Kept.Add(source);
                    continue;
                }

                EnsureFolder(Path.GetDirectoryName(destination)?.Replace('\\', '/'));
                string error = AssetDatabase.MoveAsset(source, destination);
                if (string.IsNullOrEmpty(error))
                {
                    result.Moved.Add(destination);
                }
                else
                {
                    Debug.LogError($"Could not move {source} to {destination}: {error}");
                    result.Kept.Add(source);
                }
            }

            RepointBuildScenes();
            DeleteEmptyFolders(sampleRoot);
            AssetDatabase.SaveAssets();
            return result;
        }

        /// <summary>
        /// Where a sample's asset goes: its path inside the sample, under the game folder, the file prefixed with the
        /// game's name unless it already has it.
        /// </summary>
        internal static string Destination(string assetPath, string sampleRoot, string projectFolder)
        {
            string rest = assetPath.Substring(sampleRoot.TrimEnd('/').Length + 1);
            string game = Path.GetFileName(projectFolder);
            string folder = Path.GetDirectoryName(rest)?.Replace('\\', '/');
            string file = Path.GetFileName(rest);
            if (!file.StartsWith(game, StringComparison.Ordinal))
            {
                file = game + file;
            }

            return string.IsNullOrEmpty(folder) ? $"{projectFolder}/{file}" : $"{projectFolder}/{folder}/{file}";
        }

        /// <summary>The sample folder (<c>Assets/Samples/&lt;Package&gt;/&lt;Version&gt;/&lt;Sample&gt;</c>) of a path, or null.</summary>
        internal static string SampleRootOf(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith(SamplesFolder, StringComparison.Ordinal))
            {
                return null;
            }

            string[] segments = path.Split('/');
            return segments.Length < SampleRootDepth ? null : string.Join("/", segments.Take(SampleRootDepth));
        }

        private static IEnumerable<string> SelectedSampleRoots() =>
            Selection.assetGUIDs.Select(AssetDatabase.GUIDToAssetPath).Select(SampleRootOf)
                .Where(root => root != null && AssetDatabase.IsValidFolder(root)).Distinct(StringComparer.Ordinal);

        // Build Settings keep each scene's path beside its GUID; read the moved scenes' new paths.
        private static void RepointBuildScenes()
        {
            EditorBuildSettings.scenes = EditorBuildSettings.scenes
                .Select(scene => new EditorBuildSettingsScene(
                    AssetDatabase.GUIDToAssetPath(scene.guid.ToString()) is string path && path.Length > 0
                        ? path
                        : scene.path,
                    scene.enabled))
                .ToArray();
        }

        // The sample's folders, then its version and package folders, once nothing is left in them.
        private static void DeleteEmptyFolders(string sampleRoot)
        {
            DeleteEmptyBelow(sampleRoot);
            for (string folder = sampleRoot; folder != null && folder.StartsWith(SamplesFolder, StringComparison.Ordinal);
                 folder = Path.GetDirectoryName(folder)?.Replace('\\', '/'))
            {
                if (AssetDatabase.IsValidFolder(folder) && AssetDatabase.GetSubFolders(folder).Length == 0 &&
                    AssetDatabase.FindAssets(string.Empty, new[] { folder }).Length == 0)
                {
                    AssetDatabase.DeleteAsset(folder);
                }
            }

            if (AssetDatabase.IsValidFolder("Assets/Samples") && AssetDatabase.GetSubFolders("Assets/Samples").Length == 0
                && AssetDatabase.FindAssets(string.Empty, new[] { "Assets/Samples" }).Length == 0)
            {
                AssetDatabase.DeleteAsset("Assets/Samples");
            }
        }

        private static void DeleteEmptyBelow(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            foreach (string child in AssetDatabase.GetSubFolders(folder))
            {
                DeleteEmptyBelow(child);
                if (AssetDatabase.GetSubFolders(child).Length == 0 &&
                    AssetDatabase.FindAssets(string.Empty, new[] { child }).Length == 0)
                {
                    AssetDatabase.DeleteAsset(child);
                }
            }
        }

        private static void EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
