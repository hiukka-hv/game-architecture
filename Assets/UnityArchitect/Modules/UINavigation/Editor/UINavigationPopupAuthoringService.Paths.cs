using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal static partial class UINavigationPopupAuthoringService
    {
        private static string NormalizeFolder(string folder)
        {
            string normalized = (folder ?? string.Empty)
                .Trim()
                .Replace('\\', '/')
                .TrimEnd('/');

            if (!string.Equals(normalized, "Assets", StringComparison.Ordinal) &&
                !normalized.StartsWith("Assets/", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Prefab Folder must be 'Assets' or a folder below it.");
            }

            string[] segments = normalized.Split('/');

            for (int index = 0; index < segments.Length; index++)
            {
                if (string.IsNullOrWhiteSpace(segments[index]) ||
                    string.Equals(segments[index], "..", StringComparison.Ordinal) ||
                    segments[index].IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                {
                    throw new InvalidOperationException(
                        $"Prefab Folder '{folder}' is invalid.");
                }
            }

            return normalized;
        }

        private static string NormalizePrefabPath(string prefabPath, string popupName)
        {
            string normalized = (prefabPath ?? string.Empty)
                .Trim()
                .Replace('\\', '/');

            if (!normalized.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Prefab Path must end with '.prefab'.");
            }

            string folder = GetPrefabFolder(normalized);
            NormalizeFolder(folder);
            string fileName = Path.GetFileNameWithoutExtension(normalized);

            if (!string.Equals(fileName, popupName, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Prefab Path file name '{fileName}' must match Popup " +
                    $"Name '{popupName}'.");
            }

            return normalized;
        }

        private static string GetPrefabFolder(string prefabPath)
        {
            int separator = prefabPath.LastIndexOf('/');

            if (separator <= 0)
            {
                throw new InvalidOperationException("Prefab Path must be inside the Assets folder.");
            }

            return prefabPath.Substring(0, separator);
        }

        private static void EnsureFolder(string folder, List<string> createdFolders)
        {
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

        private static void DeleteCreatedFolders(List<string> folders)
        {
            for (int index = folders.Count - 1; index >= 0; index--)
            {
                if (AssetDatabase.IsValidFolder(folders[index]))
                {
                    AssetDatabase.DeleteAsset(folders[index]);
                }
            }
        }
    }
}
