using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityEditor.Compilation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.Events.Editor
{
    internal static partial class ScriptableAssetCreationUtility
    {
        internal static string ResolveDefaultFolder(Object target)
        {
            string scriptPath = ResolveScriptPath(target);
            if (TryGetUserContentFolder(scriptPath, out string folder))
            {
                return folder;
            }

            string targetPath = AssetDatabase.GetAssetPath(target);
            if (TryGetUserContentFolder(targetPath, out folder))
            {
                return folder;
            }

            string selectionPath =
                AssetDatabase.GetAssetPath(Selection.activeObject);
            if (AssetDatabase.IsValidFolder(selectionPath) &&
                IsUserContentPath(selectionPath))
            {
                return NormalizePath(selectionPath);
            }

            if (TryGetUserContentFolder(selectionPath, out folder))
            {
                return folder;
            }

            return "Assets";
        }

        private static string ResolveScriptPath(Object target)
        {
            MonoScript script = null;

            if (target is MonoBehaviour behaviour)
            {
                script = MonoScript.FromMonoBehaviour(behaviour);
            }
            else if (target is ScriptableObject scriptableObject)
            {
                script = MonoScript.FromScriptableObject(scriptableObject);
            }

            return script == null
                ? string.Empty
                : AssetDatabase.GetAssetPath(script);
        }

        private static bool TryGetUserContentFolder(string path, out string folder)
        {
            folder = string.Empty;
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            string normalized = NormalizePath(path);
            if (AssetDatabase.IsValidFolder(normalized))
            {
                if (!IsUserContentPath(normalized))
                {
                    return false;
                }

                folder = normalized;
                return true;
            }

            string directory = NormalizePath(Path.GetDirectoryName(normalized));
            if (!AssetDatabase.IsValidFolder(directory) ||
                !IsUserContentPath(directory))
            {
                return false;
            }

            folder = directory;
            return true;
        }

        internal static bool IsUserContentPath(string path)
        {
            string normalized = NormalizePath(path);
            return (string.Equals(
                        normalized,
                        "Assets",
                        StringComparison.Ordinal) ||
                    normalized.StartsWith(
                        "Assets/",
                        StringComparison.Ordinal)) &&
                   !normalized.StartsWith("Assets/UnityArchitect", StringComparison.Ordinal);
        }

        private static string NormalizePath(string path)
        {
            return string.IsNullOrWhiteSpace(path)
                ? string.Empty
                : path.Replace('\\', '/').TrimEnd('/');
        }
    }
}
