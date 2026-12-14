using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal sealed partial class UINavigationPopupAuthoringWindow : EditorWindow
    {
        private static string BuildDefaultClassName(string name)
        {
            string value = BuildDefaultCodePrefix(name);

            if (!value.EndsWith("Target", StringComparison.Ordinal))
            {
                value += "Target";
            }

            return value;
        }

        private static string BuildDefaultCodePrefix(string name)
        {
            string value = (name ?? string.Empty).Trim();
            StringBuilder result = new StringBuilder(value.Length + 6);
            bool capitalize = true;

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];

                if (!char.IsLetterOrDigit(character))
                {
                    capitalize = true;
                    continue;
                }

                result.Append(capitalize ? char.ToUpperInvariant(character) : character);
                capitalize = false;
            }

            if (result.Length == 0 || !char.IsLetter(result[0]))
            {
                result.Insert(0, "Popup");
            }

            return result.ToString();
        }

        private static string BuildDefaultAddress(string name)
        {
            return "UI/Popups/" + (name ?? string.Empty).Trim();
        }

        private static string BuildDefaultPrefabPath(string name)
        {
            string requiredName = (name ?? string.Empty).Trim();
            return DefaultFolder + "/" + requiredName + "/" +
                   requiredName + ".prefab";
        }

        private static string BuildDefaultScriptsFolder(string popupName)
        {
            return DefaultFolder + "/" +
                   (popupName ?? string.Empty).Trim() + "/Scripts";
        }

        private static string BuildDefaultScriptPath(string popupName, string className)
        {
            return BuildDefaultScriptsFolder(popupName) + "/" +
                   (className ?? string.Empty).Trim() + ".cs";
        }

        private static string BuildScriptsFolderBesidePrefab(string selectedPrefabPath)
        {
            return GetInitialFolder(selectedPrefabPath) + "/Scripts";
        }

        private static string BuildScriptPathBesidePrefab(string selectedPrefabPath, string className)
        {
            return BuildScriptsFolderBesidePrefab(selectedPrefabPath) + "/" +
                   (className ?? string.Empty).Trim() + ".cs";
        }

        private static string GetInitialFolder(string path)
        {
            string normalized = (path ?? string.Empty).Replace('\\', '/');
            int separator = normalized.LastIndexOf('/');

            return separator > 0
                ? normalized.Substring(0, separator)
                : DefaultFolder;
        }

        private static string ToAssetsFolder(string absolutePath)
        {
            string selected = Path.GetFullPath(absolutePath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string assetsRoot = Path.GetFullPath(Application.dataPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (string.Equals(selected, assetsRoot, StringComparison.OrdinalIgnoreCase))
            {
                return "Assets";
            }

            string prefix = assetsRoot + Path.DirectorySeparatorChar;

            if (!selected.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Scripts Folder must be inside the project's Assets " + "folder.");
            }

            return "Assets/" + selected
                .Substring(prefix.Length)
                .Replace('\\', '/');
        }

        private static string ToAbsoluteProjectPath(string assetPath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath)
                ?.FullName ?? throw new InvalidOperationException("Unity project root is unavailable.");
            return Path.GetFullPath(Path.Combine(projectRoot, assetPath));
        }
    }
}
