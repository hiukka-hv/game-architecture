using System;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    internal static partial class LocalNotificationTemplateAssetUtility
    {
        private static string ResolveDefaultFolder(Object owner)
        {
            string folder;
            if (owner is MonoBehaviour behaviour)
            {
                MonoScript script = MonoScript.FromMonoBehaviour(behaviour);
                if (TryGetUserFolder(AssetDatabase.GetAssetPath(script), out folder))
                {
                    return folder;
                }
            }
            else if (owner is ScriptableObject scriptableObject)
            {
                MonoScript script =
                    MonoScript.FromScriptableObject(scriptableObject);
                if (TryGetUserFolder(AssetDatabase.GetAssetPath(script), out folder))
                {
                    return folder;
                }
            }

            if (TryGetUserFolder(AssetDatabase.GetAssetPath(owner), out folder))
            {
                return folder;
            }

            string selectedPath =
                AssetDatabase.GetAssetPath(Selection.activeObject);
            return TryGetUserFolder(selectedPath, out folder)
                ? folder
                : "Assets";
        }

        private static bool TryGetUserFolder(string path, out string folder)
        {
            folder = string.Empty;
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            string normalized = NormalizePath(path);
            if (!AssetDatabase.IsValidFolder(normalized))
            {
                normalized = NormalizePath(Path.GetDirectoryName(normalized));
            }

            if (!AssetDatabase.IsValidFolder(normalized) ||
                !IsWritableUserFolder(normalized))
            {
                return false;
            }

            folder = normalized;
            return true;
        }

        private static bool IsWritableUserAssetPath(string path)
        {
            return path.StartsWith("Assets/", StringComparison.Ordinal) &&
                   !path.StartsWith("Assets/UnityArchitect/", StringComparison.Ordinal);
        }

        private static bool IsWritableUserFolder(string path)
        {
            return string.Equals(path, "Assets", StringComparison.Ordinal) ||
                   (path.StartsWith("Assets/", StringComparison.Ordinal) &&
                    !path.StartsWith(
                        "Assets/UnityArchitect/",
                        StringComparison.Ordinal));
        }

        private static string NormalizePath(string path)
        {
            return string.IsNullOrWhiteSpace(path)
                ? string.Empty
                : path.Replace('\\', '/').TrimEnd('/');
        }
    }
}
