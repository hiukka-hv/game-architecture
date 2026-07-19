using System;
using System.IO;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Save
{
    [CreateAssetMenu(
        fileName = "SaveConfig",
        menuName = "Unity Architect/Platforms/Unity/Save/Config")]
    public sealed class SaveConfig : ScriptableObject
    {
        private const string DefaultDirectoryName = "Saves";
        public const string FileExtension = ".save";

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
