using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityAIWorkspace.Core.Execution;
using UnityAIWorkspace.Core.Permissions;

namespace UnityAIWorkspace.Editor
{
    // Read-only preflight for a proposed, immutable transaction.
    // This does not grant permission or mutate Assets, and cannot replace final
    // precondition checks immediately before committing each action.
    internal sealed class WorkspaceMutationPreflightResult
    {
        internal string PreviewHash { get; }
        internal IReadOnlyList<string> Findings { get; }
        internal IReadOnlyList<string> Errors { get; }
        internal bool Ready => Errors.Count == 0;

        internal WorkspaceMutationPreflightResult(string hash,
            IEnumerable<string> findings, IEnumerable<string> errors)
        {
            PreviewHash = hash;
            Findings = Array.AsReadOnly(findings.ToArray());
            Errors = Array.AsReadOnly(errors.ToArray());
        }
    }

    internal static class WorkspaceMutationPreflight
    {
        private const int MaxFileSize = 1024 * 1024;

        internal static WorkspaceMutationPreflightResult Inspect(WorkspaceMutationPlan plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Mutation preflight requires idle Edit Mode.");

            var findings = new List<string>();
            var errors = new List<string>();
            foreach (var action in plan.Actions)
            {
                try
                {
                    InspectAction(action, findings);
                }
                catch (Exception ex) when (ex is ArgumentException ||
                    ex is IOException || ex is UnauthorizedAccessException ||
                    ex is InvalidOperationException)
                {
                    errors.Add(action.Id + " (" + action.Operation + "): " + ex.Message);
                }
            }
            return new WorkspaceMutationPreflightResult(plan.PreviewHash, findings, errors);
        }

        private static void InspectAction(WorkspaceMutationAction action,
            List<string> findings)
        {
            var source = ExactGamePath(action.SourcePath);
            var target = string.IsNullOrEmpty(action.DestinationPath) ? "" :
                ExactGamePath(action.DestinationPath);
            var sourcePhysical = PhysicalPath(source);
            var guid = AssetDatabase.AssetPathToGUID(source);
            var exists = File.Exists(sourcePhysical) ||
                Directory.Exists(sourcePhysical) ||
                !string.IsNullOrEmpty(guid);
            if (exists && !string.IsNullOrEmpty(action.ExpectedGuid) &&
                !string.Equals(action.ExpectedGuid, guid, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Source GUID changed since preview.");
            if (exists && File.Exists(sourcePhysical) &&
                !string.IsNullOrEmpty(action.ExpectedContentHash))
            {
                var current = Sha256(sourcePhysical);
                if (current != action.ExpectedContentHash)
                    throw new InvalidOperationException("Source content changed since preview.");
            }

            switch (action.Operation)
            {
                case "file.create":
                case "asset.create":
                    if (action.Operation == "file.create" && !IsTextFile(source))
                        throw new ArgumentException("file.create supports only approved text extensions.");
                    if (exists || !string.IsNullOrEmpty(action.ExpectedGuid) ||
                        !string.IsNullOrEmpty(action.ExpectedContentHash) ||
                        !string.IsNullOrEmpty(target))
                        throw new InvalidOperationException("Create target already exists or has invalid preconditions.");
                    RequireParentFolder(source);
                    findings.Add(action.Id + ": create " + source + " (not committed)");
                    break;

                case "file.edit":
                    if (!File.Exists(sourcePhysical) || string.IsNullOrEmpty(guid) ||
                        string.IsNullOrEmpty(action.ExpectedGuid) ||
                        string.IsNullOrEmpty(action.ExpectedContentHash))
                        throw new InvalidOperationException("Edit requires an existing file and SHA-256.");
                    if (!IsTextFile(source))
                        throw new ArgumentException("Only registered text extensions can use file.edit.");
                    findings.Add(action.Id + ": edit " + source + " (source hash matched)");
                    break;

                case "file.delete":
                case "asset.delete":
                    if (action.Operation == "file.delete" &&
                        (!IsTextFile(source) || string.IsNullOrEmpty(action.ExpectedContentHash)))
                        throw new InvalidOperationException(
                            "file.delete requires supported text and an expected content SHA-256.");
                    if (!exists || string.IsNullOrEmpty(action.ExpectedGuid))
                        throw new InvalidOperationException("Delete requires an existing asset and expected GUID.");
                    if (Directory.Exists(sourcePhysical))
                        throw new ArgumentException("Folder deletion is not supported by this preview.");
                    findings.Add(action.Id + ": DELETE " + source +
                        " (requires destructive approval and reference review)");
                    break;

                case "asset.move":
                    if (!exists || string.IsNullOrEmpty(action.ExpectedGuid) ||
                        string.IsNullOrEmpty(target))
                        throw new InvalidOperationException("Move requires a source, target and expected GUID.");
                    if (Directory.Exists(sourcePhysical))
                        throw new ArgumentException("Folder movement requires a separate contract.");
                    if (File.Exists(PhysicalPath(target)) ||
                        Directory.Exists(PhysicalPath(target)) ||
                        !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(target)))
                        throw new InvalidOperationException("Move destination already exists.");
                    RequireParentFolder(target);
                    findings.Add(action.Id + ": move " + source + " -> " + target +
                        " (original GUID " + guid + ")");
                    break;

                case "prefab.edit":
                    if (!File.Exists(sourcePhysical) ||
                        !source.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ||
                        string.IsNullOrEmpty(action.ExpectedGuid) ||
                        string.IsNullOrEmpty(action.ExpectedContentHash))
                        throw new InvalidOperationException("Prefab edit needs a saved prefab GUID and source hash.");
                    findings.Add(action.Id + ": prefab.edit " + source +
                        " (serialized modifications not yet executed)");
                    break;

                default:
                    throw new ArgumentException("Operation is not supported by Native Unity preflight.");
            }
        }

        internal static bool IsTextFile(string path)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".cs":
                case ".json":
                case ".md":
                case ".txt":
                case ".uss":
                case ".uxml":
                case ".shader":
                    return true;
                default:
                    return false;
            }
        }

        internal static string ExactGamePath(string path)
        {
            var canonical = WorkspaceExecutionGrant.CanonicalAssetPath(path, true);
            if (WorkspaceStoragePaths.IsWorkspaceAsset(canonical))
                throw new ArgumentException("Agent mutations of the Workspace package are not allowed.");
            return canonical;
        }

        internal static string PhysicalPath(string path)
        {
            var root = WorkspaceStoragePaths.ProjectRoot;
            var full = Path.GetFullPath(Path.Combine(root,
                path.Replace('/', Path.DirectorySeparatorChar)));
            var prefix = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Asset path escapes project root.");
            // A linked directory can escape Assets even when the lexical path is safe.
            for (var current = Path.GetDirectoryName(full);
                 !string.IsNullOrEmpty(current) && current.Length >= prefix.Length;
                 current = Path.GetDirectoryName(current))
            {
                if (Directory.Exists(current) &&
                    (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("Linked folders cannot be mutation targets.");
            }
            return full;
        }

        private static void RequireParentFolder(string path)
        {
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(parent))
                throw new InvalidOperationException("Destination parent must exist in AssetDatabase.");
        }

        private static string Sha256(string physical)
        {
            var info = new FileInfo(physical);
            if (!info.Exists || info.Length > MaxFileSize ||
                (info.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new ArgumentException("Source is missing, too large or linked.");
            using (var sha = SHA256.Create())
            using (var input = File.OpenRead(physical))
                return BitConverter.ToString(sha.ComputeHash(input))
                    .Replace("-", "").ToLowerInvariant();
        }
    }
}
