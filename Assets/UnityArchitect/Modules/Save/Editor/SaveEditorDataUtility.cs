using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Editor
{
    internal static class SaveEditorDataUtility
    {
        private static readonly string[] ArtifactExtensions =
        {
            SaveConfig.BackupExtension,
            SaveConfig.LegacyBackupExtension,
            SaveConfig.EditorBackupExtension,
            SaveConfig.TemporaryExtension,
            SaveConfig.EditorTemporaryExtension,
            string.Empty
        };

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

            List<string> paths = new List<string>();
            foreach (string path in Directory.GetFiles(directory))
            {
                foreach (string extension in ArtifactExtensions)
                {
                    if (path.EndsWith(
                            SaveConfig.FileExtension + extension,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        paths.Add(path);
                        break;
                    }
                }
            }

            string[] result = paths.ToArray();
            Array.Sort(result, StringComparer.Ordinal);
            return result;
        }

        public static int DeleteSaveFiles(SaveConfig config)
        {
            EnsureDeletionAllowed();
            string[] paths = FindSaveFiles(config);
            for (int index = 0; index < paths.Length; index++)
            {
                File.Delete(paths[index]);
            }

            return paths.Length;
        }

        public static int DeleteSaveFile(SaveConfig config, string key)
        {
            EnsureDeletionAllowed();
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            config.Validate();
            SaveKeyValidator.Validate(key);
            string path = Path.Combine(
                config.ResolveDirectoryPath(),
                key + SaveConfig.FileExtension);
            int deleted = 0;
            foreach (string extension in ArtifactExtensions)
            {
                string artifact = path + extension;
                if (File.Exists(artifact))
                {
                    File.Delete(artifact);
                    deleted++;
                }
            }

            return deleted;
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

        private static void EnsureDeletionAllowed()
        {
            if (IsEditorBusy())
            {
                throw new InvalidOperationException(
                    "Save deletion is unavailable while the Editor is playing, compiling or updating.");
            }
        }
    }
}
