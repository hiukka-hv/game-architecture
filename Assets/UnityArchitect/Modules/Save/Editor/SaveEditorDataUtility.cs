using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Save.Editor
{
    internal static class SaveEditorDataUtility
    {
        public static SaveConfig FindDefaultConfig()
        {
            string[] guids = AssetDatabase.FindAssets("t:SaveConfig");
            if (guids.Length == 0)
            {
                return null;
            }

            Array.Sort(guids, StringComparer.Ordinal);
            return AssetDatabase.LoadAssetAtPath<SaveConfig>(
                AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        public static string[] FindSaveFiles(SaveConfig config)
        {
            if (config == null)
            {
                return Array.Empty<string>();
            }

            config.Validate();
            string directory = config.ResolveDirectoryPath();
            if (!Directory.Exists(directory))
            {
                return Array.Empty<string>();
            }

            var paths = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            AddMatchingFiles(
                paths,
                directory,
                "*" + SaveConfig.FileExtension);
            AddMatchingFiles(
                paths,
                directory,
                "*" + SaveConfig.FileExtension + ".bak");
            AddMatchingFiles(
                paths,
                directory,
                "*" + SaveConfig.FileExtension + ".tmp");

            string[] result = new string[paths.Count];
            paths.CopyTo(result);
            Array.Sort(result, StringComparer.OrdinalIgnoreCase);
            return result;
        }

        public static int DeleteSaveFiles(SaveConfig config)
        {
            string[] paths = FindSaveFiles(config);
            for (int index = 0; index < paths.Length; index++)
            {
                File.Delete(paths[index]);
            }

            return paths.Length;
        }

        public static void RevealSaveDirectory(SaveConfig config)
        {
            if (config == null)
            {
                throw new InvalidOperationException(
                    "Assign or create a SaveConfig first.");
            }

            config.Validate();
            string directory = config.ResolveDirectoryPath();
            Directory.CreateDirectory(directory);
            EditorUtility.RevealInFinder(directory);
        }

        public static bool IsEditorBusy()
        {
            return EditorApplication.isPlayingOrWillChangePlaymode ||
                   EditorApplication.isCompiling ||
                   EditorApplication.isUpdating;
        }

        private static void AddMatchingFiles(
            HashSet<string> paths,
            string directory,
            string pattern)
        {
            string[] matches = Directory.GetFiles(
                directory,
                pattern,
                SearchOption.TopDirectoryOnly);
            for (int index = 0; index < matches.Length; index++)
            {
                paths.Add(matches[index]);
            }
        }
    }
}
