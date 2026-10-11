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

        internal static event Action ActiveSelectionChanged;

        internal static string ActiveSelectionKey =>
            "UnityArchitect.Save.ActiveConfig." + Hash128.Compute(Application.dataPath).ToString();

        internal static void SetActiveConfig(SaveConfig config)
        {
            string guid = config == null ? string.Empty :
                AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(config));
            if (config != null && string.IsNullOrEmpty(guid))
            {
                throw new ArgumentException("Select a saved configuration asset.", nameof(config));
            }
            EditorPrefs.SetString(ActiveSelectionKey, guid);
            ActiveSelectionChanged?.Invoke();
        }

        public static SaveConfig FindDefaultConfig()
        {
            if (EditorPrefs.HasKey(ActiveSelectionKey))
            {
                string guid = EditorPrefs.GetString(ActiveSelectionKey, string.Empty);
                return string.IsNullOrEmpty(guid) ? null :
                    AssetDatabase.LoadAssetAtPath<SaveConfig>(AssetDatabase.GUIDToAssetPath(guid));
            }
            SaveConfig config = ResolveDefaultConfig(FindConfigs());
            if (config != null)
            {
                SetActiveConfig(config);
            }
            return config;
        }

        public static SaveConfig ResolveDefaultConfig(SaveConfig[] configs)
        {
            return configs.Length == 1 ? configs[0] : null;
        }

        public static SaveConfig[] FindConfigs()
        {
            string[] guids = AssetDatabase.FindAssets("t:SaveConfig");
            Array.Sort(guids, StringComparer.Ordinal);
            List<SaveConfig> configs = new List<SaveConfig>();
            foreach (string guid in guids)
            {
                SaveConfig config = AssetDatabase.LoadAssetAtPath<SaveConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (config != null)
                {
                    configs.Add(config);
                }
            }
            return configs.ToArray();
        }

        public static bool ExecuteConfirmedDeletion(
            SaveConfig config, string expectedDirectory, Func<bool> confirm, Action delete,
            Func<bool> isBusy = null)
        {
            Action validate = () =>
            {
                if (IsEditorBusy() || (isBusy != null && isBusy()))
                {
                    throw new InvalidOperationException("Stop Play Mode and wait for compilation/import before clearing data.");
                }
                if (expectedDirectory != null)
                {
                    if (config == null)
                    {
                        throw new InvalidOperationException("The selected SaveConfig no longer exists.");
                    }
                    config.Validate();
                    if (!string.Equals(expectedDirectory, config.ResolveDirectoryPath(), StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException("The save directory changed. Reopen the action to confirm it again.");
                    }
                }
            };
            validate();
            if (!confirm())
            {
                return false;
            }
            validate();
            delete();
            return true;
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
