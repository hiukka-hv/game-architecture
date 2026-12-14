using System;
using System.Collections.Generic;
using System.IO;

namespace UnityArchitect.Editor.PackageManagement
{
    internal static class UnityArchitectArchiveImportTransaction
    {
        internal static bool TryCopyArchives(
            IReadOnlyList<UnityArchitectPackageRequirement> requirements,
            IReadOnlyDictionary<string,
            string> sources,
            out string error)
        {
            var stagedPaths = new List<string>(requirements.Count);
            var importedPaths = new List<string>(requirements.Count);

            try
            {
                foreach (UnityArchitectPackageRequirement requirement in requirements)
                {
                    StageArchive(requirement, sources, stagedPaths);
                }

                for (int index = 0; index < requirements.Count; index++)
                {
                    string destination = requirements[index].LocalArchiveFullPath;
                    File.Move(stagedPaths[index], destination);
                    importedPaths.Add(destination);
                    stagedPaths[index] = null;
                }

                error = string.Empty;
                return true;
            }
            catch (Exception exception)
            {
                var cleanupErrors = new List<string>();
                for (int index = importedPaths.Count - 1; index >= 0; index--)
                {
                    TryDelete(importedPaths[index], cleanupErrors);
                }

                foreach (string staged in stagedPaths)
                {
                    TryDelete(staged, cleanupErrors);
                }

                error = cleanupErrors.Count == 0
                    ? "Archive import failed. Created files were rolled back. " + exception.Message
                    : "Archive import failed; rollback is incomplete. " + exception.Message + Environment.NewLine +
                      string.Join(Environment.NewLine, cleanupErrors);
                return false;
            }
        }

        private static void StageArchive(UnityArchitectPackageRequirement requirement,
            IReadOnlyDictionary<string, string> sources, List<string> stagedPaths)
        {
            string destination = requirement.LocalArchiveFullPath;
            string directory = Path.GetDirectoryName(destination);
            if (string.IsNullOrEmpty(directory))
            {
                throw new InvalidOperationException($"Archive destination '{destination}' has no parent directory.");
            }

            Directory.CreateDirectory(directory);
            if (File.Exists(destination))
            {
                throw new IOException($"Archive '{destination}' appeared during import. Existing files are never overwritten.");
            }

            string staged = destination + ".unityarchitect-import-" + Guid.NewGuid().ToString("N") + ".tmp";
            using (var source = File.OpenRead(sources[Path.GetFileName(destination)]))
            using (var target = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                // Track only files created by this transaction, before copying bytes.
                stagedPaths.Add(staged);
                source.CopyTo(target);
            }

            ValidateStagedArchive(staged, requirement);
        }

        private static void ValidateStagedArchive(string path, UnityArchitectPackageRequirement requirement)
        {
            if (!UnityArchitectArchiveIdentityReader.TryReadPackageIdentity(path, out string name, out string version, out string error))
            {
                throw new InvalidDataException($"Staged archive '{path}' is invalid: {error}");
            }

            if (!string.Equals(name, requirement.PackageName, StringComparison.Ordinal) ||
                !string.Equals(version, requirement.Version, StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    $"Staged archive '{path}' no longer matches '{requirement.PackageName}@{requirement.Version}'.");
            }
        }

        private static void TryDelete(string path, List<string> errors)
        {
            if (path == null)
            {
                return;
            }

            try
            {
                File.Delete(path);
            }
            catch (Exception exception)
            {
                errors.Add($"Could not clean up '{path}': {exception.Message}");
            }
        }
    }
}
