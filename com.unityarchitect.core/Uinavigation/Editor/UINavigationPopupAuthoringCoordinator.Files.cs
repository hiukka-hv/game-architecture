using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Callbacks;
using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal static partial class UINavigationPopupAuthoringCoordinator
    {
        private static string NormalizeScriptPath(string scriptPath, string className)
        {
            string normalized = (scriptPath ?? string.Empty)
                .Trim()
                .Replace('\\', '/');

            if (!normalized.EndsWith(
                    ".cs",
                    StringComparison.OrdinalIgnoreCase) ||
                (!string.Equals(normalized, "Assets", StringComparison.Ordinal) &&
                 !normalized.StartsWith("Assets/", StringComparison.Ordinal)))
            {
                throw new InvalidOperationException("Script Path must be a .cs file below Assets.");
            }

            string absolutePath = ToAbsoluteProjectPath(normalized);
            string assetsRoot = Path.GetFullPath(Application.dataPath)
                .TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;

            if (!absolutePath.StartsWith(assetsRoot, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Script Path cannot leave the project's Assets folder.");
            }

            normalized = "Assets/" + absolutePath
                .Substring(assetsRoot.Length)
                .Replace('\\', '/');

            if (!string.Equals(Path.GetFileNameWithoutExtension(normalized), className, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Script file name must match Script Class Name.");
            }

            if (File.Exists(absolutePath) ||
                AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(normalized) !=
                null)
            {
                throw new InvalidOperationException(
                    $"An asset already exists at '{normalized}'.");
            }

            return normalized;
        }

        private static string NormalizeAssetFolder(string folder, string label)
        {
            string normalized = (folder ?? string.Empty)
                .Trim()
                .Replace('\\', '/')
                .TrimEnd('/');

            if (!string.Equals(
                    normalized,
                    "Assets",
                    StringComparison.Ordinal) &&
                !normalized.StartsWith(
                    "Assets/",
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"{label} must be Assets or a folder below Assets.");
            }

            string absolutePath = ToAbsoluteProjectPath(normalized);
            string assetsRoot = Path.GetFullPath(Application.dataPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (!string.Equals(
                    absolutePath,
                    assetsRoot,
                    StringComparison.OrdinalIgnoreCase) &&
                !absolutePath.StartsWith(
                    assetsRoot + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"{label} cannot leave the project's Assets folder.");
            }

            return normalized;
        }

        private static void EnsureAssetFolder(string folder, List<string> createdFolders)
        {
            if (createdFolders == null)
            {
                throw new ArgumentNullException(nameof(createdFolders));
            }

            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string[] segments = folder.Split('/');
            string current = segments[0];

            for (int index = 1; index < segments.Length; index++)
            {
                string next = current + "/" + segments[index];

                if (!AssetDatabase.IsValidFolder(next))
                {
                    string guid = AssetDatabase.CreateFolder(current, segments[index]);

                    if (string.IsNullOrEmpty(guid))
                    {
                        throw new InvalidOperationException(
                            $"Failed to create folder '{next}'.");
                    }

                    createdFolders.Add(next);
                }

                current = next;
            }
        }

        private static void DeleteGeneratedScripts(PendingData pending, bool requireMatchingGuid)
        {
            for (int index = 0;
                 index < (pending.ScriptPaths?.Length ?? 0);
                 index++)
            {
                string scriptPath = pending.ScriptPaths[index];
                string currentGuid =
                    AssetDatabase.AssetPathToGUID(scriptPath);
                string expectedGuid =
                    pending.ScriptGuids != null &&
                    index < pending.ScriptGuids.Length
                        ? pending.ScriptGuids[index]
                        : string.Empty;
                bool canDelete = !requireMatchingGuid ||
                                 (!string.IsNullOrEmpty(expectedGuid) &&
                                  string.Equals(
                                      currentGuid,
                                      expectedGuid,
                                      StringComparison.Ordinal));

                if (!canDelete)
                {
                    continue;
                }

                if (!AssetDatabase.DeleteAsset(scriptPath))
                {
                    string absolutePath =
                        ToAbsoluteProjectPath(scriptPath);

                    if (File.Exists(absolutePath))
                    {
                        File.Delete(absolutePath);
                    }
                }
            }
        }

        private static void DeleteEmptyCreatedFolders(string[] folders)
        {
            for (int index = (folders?.Length ?? 0) - 1;
                 index >= 0;
                 index--)
            {
                string folder = folders[index];

                if (!AssetDatabase.IsValidFolder(folder))
                {
                    continue;
                }

                string absolutePath = ToAbsoluteProjectPath(folder);

                if (Directory.Exists(absolutePath) &&
                    Directory.GetFileSystemEntries(absolutePath).Length == 0)
                {
                    AssetDatabase.DeleteAsset(folder);
                }
            }
        }

        private static string GetFolder(string assetPath)
        {
            int separator = assetPath.LastIndexOf('/');

            if (separator <= 0)
            {
                throw new InvalidOperationException("Script Path must be below the Assets folder.");
            }

            return assetPath.Substring(0, separator);
        }

        private static string ToAbsoluteProjectPath(string assetPath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath)
                ?.FullName ?? throw new InvalidOperationException("Unity project root is unavailable.");
            return Path.GetFullPath(Path.Combine(projectRoot, assetPath));
        }
    }
}
