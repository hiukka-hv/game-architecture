using System;
using System.IO;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Save
{
    [CreateAssetMenu(
        fileName = "SaveConfig",
        menuName = "Unity Architect/Save/Save Config")]
    public sealed class SaveConfig : ScriptableObject
    {
        private const string DefaultDirectoryName = "Saves";
        public const string FileExtension = ".save";
        public const string TemporaryExtension = ".tmp";
        public const string BackupExtension = ".backup";
        public const string LegacyBackupExtension = ".bak";
        public const string EditorTemporaryExtension = ".editor.tmp";
        public const string EditorBackupExtension = ".editor.backup";

        [SerializeField]
        [Tooltip("Directory name under Application.persistentDataPath where saves are stored.")]
        private string directoryName = DefaultDirectoryName;

        public string DirectoryName => directoryName;

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(directoryName))
            {
                throw new InvalidOperationException(
                    "Save directory name is not configured.");
            }

            foreach (char character in directoryName)
            {
                bool isValid =
                    char.IsLetterOrDigit(character) ||
                    character == '-' ||
                    character == '_';

                if (!isValid)
                {
                    throw new InvalidOperationException(
                        "Save directory name may only contain letters, " +
                        "numbers, hyphens and underscores.");
                }
            }
        }

        public string ResolveDirectoryPath()
        {
            return Path.Combine(
                Application.persistentDataPath,
                directoryName);
        }
    }
}
