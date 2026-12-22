using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal sealed class UnityAutomationAssetMoveCommand : IUnityAutomationCommand
    {
        public string Name => "asset.move";

        public UnityAutomationCommandResult Execute(string argumentsJson)
        {
            Arguments arguments = JsonUtility.FromJson<Arguments>(argumentsJson);
            string problem = Validate(arguments.moves, arguments.createFolders);
            if (problem != null)
            {
                return UnityAutomationCommandResult.Fail(problem + " Nothing was moved.");
            }

            foreach (Move move in arguments.moves)
            {
                UnityAutomationAssetPaths.CreateFolders(UnityAutomationAssetPaths.FolderOf(move.to));
            }

            problem = arguments.moves
                .Select(move => (move, reason: AssetDatabase.ValidateMoveAsset(move.from, move.to)))
                .Where(check => !string.IsNullOrEmpty(check.reason))
                .Select(check => $"'{check.move.from}': {check.reason}")
                .FirstOrDefault();
            if (problem != null)
            {
                return UnityAutomationCommandResult.Fail(problem + " Nothing was moved.");
            }

            var output = new Output();
            foreach (Move move in arguments.moves)
            {
                string guid = AssetDatabase.AssetPathToGUID(move.from);
                string error = AssetDatabase.MoveAsset(move.from, move.to);
                if (!string.IsNullOrEmpty(error) || AssetDatabase.AssetPathToGUID(move.to) != guid)
                {
                    output.failed = $"'{move.from}': {error}";
                    break;
                }

                output.moved.Add($"{move.from} -> {move.to}");
            }

            if (arguments.removeEmptyFolders)
            {
                output.removedFolders = RemoveEmptyFolders(arguments.moves.Select(move => move.from));
            }

            AssetDatabase.SaveAssets();
            string summary = $"Moved {output.moved.Count} of {arguments.moves.Length} with their GUIDs; removed " +
                             $"{output.removedFolders.Count} empty folders.";
            return string.IsNullOrEmpty(output.failed)
                ? UnityAutomationCommandResult.Pass(summary, JsonUtility.ToJson(output))
                : UnityAutomationCommandResult.Fail($"{output.failed} {summary}", JsonUtility.ToJson(output));
        }

        internal static string Validate(Move[] moves, bool createFolders)
        {
            if (moves == null || moves.Length == 0)
            {
                return "Give at least one move.";
            }

            var targets = new HashSet<string>(StringComparer.Ordinal);
            foreach (Move move in moves)
            {
                string problem = ValidateMove(move, createFolders, targets);
                if (problem != null)
                {
                    return problem;
                }
            }

            return null;
        }

        private static string ValidateMove(Move move, bool createFolders, ISet<string> targets)
        {
            if (!IsAssetPath(move?.from) || !IsAssetPath(move.to))
            {
                return $"'{move?.from}' -> '{move?.to}': both paths must be under Assets/ with '/' separators.";
            }

            if (AssetDatabase.LoadMainAssetAtPath(move.from) == null && !AssetDatabase.IsValidFolder(move.from))
            {
                return $"'{move.from}' does not exist.";
            }

            if (!string.Equals(Path.GetExtension(move.from), Path.GetExtension(move.to), StringComparison.Ordinal))
            {
                return $"'{move.from}' -> '{move.to}': a move keeps the extension.";
            }

            if (File.Exists(move.to) || Directory.Exists(move.to) || !targets.Add(move.to))
            {
                return $"'{move.to}' already exists or is the target of another move.";
            }

            string folder = UnityAutomationAssetPaths.FolderOf(move.to);
            return createFolders || AssetDatabase.IsValidFolder(folder)
                ? null
                : $"No folder '{folder}'; pass createFolders after checking it against D13.";
        }

        private static bool IsAssetPath(string path) =>
            !string.IsNullOrEmpty(path) && path.StartsWith("Assets/", StringComparison.Ordinal) &&
            !path.Contains("\\") && !path.EndsWith("/", StringComparison.Ordinal);

        private static List<string> RemoveEmptyFolders(IEnumerable<string> sources)
        {
            var removed = new List<string>();
            foreach (string source in sources)
            {
                string folder = UnityAutomationAssetPaths.FolderOf(source);
                while (folder != null && folder.StartsWith("Assets/", StringComparison.Ordinal) && IsEmpty(folder))
                {
                    AssetDatabase.DeleteAsset(folder);
                    removed.Add(folder);
                    folder = UnityAutomationAssetPaths.FolderOf(folder);
                }
            }

            return removed;
        }

        private static bool IsEmpty(string folder) =>
            AssetDatabase.IsValidFolder(folder) && !Directory.EnumerateFileSystemEntries(folder)
                .Any(entry => !entry.EndsWith(".meta", StringComparison.Ordinal));

        [Serializable]
        internal sealed class Move
        {
            public string from;
            public string to;
        }

        [Serializable]
        private sealed class Arguments
        {
            public Move[] moves;
            public bool createFolders;
            public bool removeEmptyFolders;
        }

        [Serializable]
        private sealed class Output
        {
            public List<string> moved = new List<string>();
            public List<string> removedFolders = new List<string>();
            public string failed;
        }
    }
}
