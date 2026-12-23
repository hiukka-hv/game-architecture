using System;
using System.IO;
using System.Linq;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    public static class UnityAutomationAssetPaths
    {
        public static string ValidateNew(string path, string extension, bool createFolders)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) ||
                !path.EndsWith(extension, StringComparison.Ordinal) || path.Contains("\\"))
            {
                return $"'{path}' is not a path such as Assets/<Owner>/<Function>/<Kind>/<Name>{extension}.";
            }

            string name = Path.GetFileNameWithoutExtension(path);
            if (name.Length == 0 || !char.IsUpper(name[0]) || !name.All(char.IsLetterOrDigit))
            {
                return $"D1: '{name}' is not a PascalCase file name.";
            }

            if (File.Exists(path) || AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                return $"'{path}' already exists; change it instead of creating it.";
            }

            string folder = FolderOf(path);
            return createFolders || AssetDatabase.IsValidFolder(folder)
                ? null
                : $"No folder '{folder}'; pass createFolders after checking it against D13.";
        }

        public static void CreateFolders(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = FolderOf(folder);
            CreateFolders(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        public static string FolderOf(string path) => Path.GetDirectoryName(path)?.Replace('\\', '/');
    }
}
