using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Editor.PackageManagement
{
    internal static class UnityArchitectLocalArchiveImporter
    {
        private const int TarBlockSize = 512;
        private const int MaximumArchiveCount = 4096;
        private const int MaximumManifestBytes = 1024 * 1024;

        public static bool HasMissingArchives(
            IReadOnlyList<UnityArchitectModulePackages> modules)
        {
            return CollectMissingRequirements(modules).Count > 0;
        }

        public static bool TryImportMissingArchives(
            IReadOnlyList<UnityArchitectModulePackages> modules,
            out string message)
        {
            List<UnityArchitectPackageRequirement> requirements =
                CollectMissingRequirements(modules);
            if (requirements.Count == 0)
            {
                message = "All required local SDK archives are available.";
                return false;
            }

            string sourceDirectory = EditorUtility.OpenFolderPanel(
                "Select Downloaded SDK Folder",
                string.Empty,
                string.Empty);
            if (string.IsNullOrEmpty(sourceDirectory))
            {
                message = string.Empty;
                return false;
            }

            if (!TryFindArchives(
                    sourceDirectory,
                    requirements,
                    out Dictionary<string, string> sources,
                    out string discoveryError))
            {
                EditorUtility.DisplayDialog(
                    "SDK Archives Not Ready",
                    discoveryError,
                    "Close");
                message = discoveryError;
                return false;
            }

            var importRequirements =
                new List<UnityArchitectPackageRequirement>();
            var stillMissing = new List<string>();
            for (int index = 0; index < requirements.Count; index++)
            {
                UnityArchitectPackageRequirement requirement =
                    requirements[index];
                string fileName = Path.GetFileName(
                    requirement.LocalArchiveFullPath);
                if (sources.ContainsKey(fileName))
                {
                    importRequirements.Add(requirement);
                }
                else
                {
                    stillMissing.Add(fileName);
                }
            }

            var preview = new StringBuilder();
            preview.AppendLine(
                "Package Setup will copy these verified archives into " +
                "the project:");
            preview.AppendLine();

            for (int index = 0;
                 index < importRequirements.Count;
                 index++)
            {
                UnityArchitectPackageRequirement requirement =
                    importRequirements[index];
                string fileName = Path.GetFileName(
                    requirement.LocalArchiveFullPath);
                string source = sources[fileName];

                if (!TryReadPackageIdentity(
                        source,
                        out string packageName,
                        out string packageVersion,
                        out string validationError))
                {
                    string error =
                        $"Archive '{source}' is invalid: {validationError}";
                    EditorUtility.DisplayDialog(
                        "Invalid SDK Archive",
                        error,
                        "Close");
                    message = error;
                    return false;
                }

                if (!string.Equals(
                        packageName,
                        requirement.PackageName,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        packageVersion,
                        requirement.Version,
                        StringComparison.Ordinal))
                {
                    string error =
                        $"Archive '{source}' contains " +
                        $"'{packageName}@{packageVersion}', but Package " +
                        $"Setup requires '{requirement.PackageName}@" +
                        $"{requirement.Version}'.";
                    EditorUtility.DisplayDialog(
                        "SDK Archive Does Not Match",
                        error,
                        "Close");
                    message = error;
                    return false;
                }

                preview.AppendLine(
                    $"{requirement.DisplayName} " +
                    $"({packageName}@{packageVersion})");
                preview.AppendLine($"  {source}");
                preview.AppendLine(
                    $"  → {requirement.LocalArchivePath}");
                preview.AppendLine();
            }

            if (stillMissing.Count > 0)
            {
                stillMissing.Sort(StringComparer.OrdinalIgnoreCase);
                preview.AppendLine(
                    "Still missing from other SDK folders:");
                preview.AppendLine("- " + string.Join(
                    "\n- ",
                    stillMissing));
                preview.AppendLine();
            }

            if (!EditorUtility.DisplayDialog(
                    "Import SDK Archives",
                    preview.ToString(),
                    "Import Archives",
                    "Cancel"))
            {
                message = string.Empty;
                return false;
            }

            if (!TryCopyArchives(
                    importRequirements,
                    sources,
                    out string copyError))
            {
                EditorUtility.DisplayDialog(
                    "SDK Archive Import Failed",
                    copyError,
                    "Close");
                message = copyError;
                return false;
            }

            message = importRequirements.Count == 1
                ? "Imported 1 SDK archive."
                : $"Imported {importRequirements.Count} SDK archives.";
            return true;
        }

        private static List<UnityArchitectPackageRequirement>
            CollectMissingRequirements(
                IReadOnlyList<UnityArchitectModulePackages> modules)
        {
            var requirements =
                new List<UnityArchitectPackageRequirement>();
            var packageNames = new HashSet<string>(StringComparer.Ordinal);

            if (modules == null)
            {
                return requirements;
            }

            for (int moduleIndex = 0;
                 moduleIndex < modules.Count;
                 moduleIndex++)
            {
                UnityArchitectPackageRequirement[] moduleRequirements =
                    modules[moduleIndex].Requirements;
                for (int index = 0;
                     index < moduleRequirements.Length;
                     index++)
                {
                UnityArchitectPackageRequirement requirement =
                    moduleRequirements[index];
                if (!requirement.RequiresLocalArchive ||
                    UnityArchitectPackageInstaller.IsSatisfied(requirement) ||
                    File.Exists(requirement.LocalArchiveFullPath) ||
                    !packageNames.Add(requirement.PackageName))
                {
                        continue;
                    }

                    requirements.Add(requirement);
                }
            }

            requirements.Sort((left, right) => string.Compare(
                left.PackageName,
                right.PackageName,
                StringComparison.Ordinal));
            return requirements;
        }

        private static bool TryFindArchives(
            string sourceDirectory,
            IReadOnlyList<UnityArchitectPackageRequirement> requirements,
            out Dictionary<string, string> sources,
            out string error)
        {
            sources = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            var expectedNames = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < requirements.Count; index++)
            {
                expectedNames.Add(Path.GetFileName(
                    requirements[index].LocalArchiveFullPath));
            }

            try
            {
                int archiveCount = 0;
                foreach (string path in Directory.EnumerateFiles(
                             sourceDirectory,
                             "*.tgz",
                             SearchOption.AllDirectories))
                {
                    archiveCount++;
                    if (archiveCount > MaximumArchiveCount)
                    {
                        error =
                            "The selected folder contains too many .tgz " +
                            "files. Select the downloaded SDK folder more " +
                            "directly.";
                        return false;
                    }

                    string fileName = Path.GetFileName(path);
                    if (!expectedNames.Contains(fileName))
                    {
                        continue;
                    }

                    if (sources.ContainsKey(fileName))
                    {
                        error =
                            $"More than one '{fileName}' was found. " +
                            "Select a folder containing one SDK version.";
                        return false;
                    }

                    sources.Add(fileName, Path.GetFullPath(path));
                }
            }
            catch (Exception exception)
            {
                error =
                    "Could not inspect the selected SDK folder: " +
                    exception.Message;
                return false;
            }

            if (sources.Count == 0)
            {
                error =
                    "The selected folder does not contain any archive " +
                    "currently declared by imported module requirements.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static bool TryCopyArchives(
            IReadOnlyList<UnityArchitectPackageRequirement> requirements,
            IReadOnlyDictionary<string, string> sources,
            out string error)
        {
            var stagedPaths = new List<string>();
            var importedPaths = new List<string>();

            try
            {
                for (int index = 0; index < requirements.Count; index++)
                {
                    UnityArchitectPackageRequirement requirement =
                        requirements[index];
                    string destination = requirement.LocalArchiveFullPath;
                    string directory = Path.GetDirectoryName(destination);
                    if (string.IsNullOrEmpty(directory))
                    {
                        throw new InvalidOperationException(
                            $"Archive destination '{destination}' has no " +
                            "parent directory.");
                    }

                    Directory.CreateDirectory(directory);
                    if (File.Exists(destination))
                    {
                        throw new IOException(
                            $"Archive '{destination}' appeared during " +
                            "import. Existing files are never overwritten.");
                    }

                    string staged = destination +
                                    ".unityarchitect-import-" +
                                    Guid.NewGuid().ToString("N") +
                                    ".tmp";
                    File.Copy(
                        sources[Path.GetFileName(destination)],
                        staged,
                        false);
                    stagedPaths.Add(staged);
                }

                for (int index = 0; index < requirements.Count; index++)
                {
                    string destination =
                        requirements[index].LocalArchiveFullPath;
                    File.Move(stagedPaths[index], destination);
                    importedPaths.Add(destination);
                }

                error = string.Empty;
                return true;
            }
            catch (Exception exception)
            {
                for (int index = importedPaths.Count - 1;
                     index >= 0;
                     index--)
                {
                    TryDelete(importedPaths[index]);
                }

                error =
                    "No partial SDK archive import was kept. " +
                    exception.Message;
                return false;
            }
            finally
            {
                for (int index = 0; index < stagedPaths.Count; index++)
                {
                    TryDelete(stagedPaths[index]);
                }
            }
        }

        private static bool TryReadPackageIdentity(
            string archivePath,
            out string packageName,
            out string packageVersion,
            out string error)
        {
            packageName = string.Empty;
            packageVersion = string.Empty;

            try
            {
                using (var file = File.OpenRead(archivePath))
                using (var gzip = new GZipStream(
                           file,
                           CompressionMode.Decompress))
                {
                    var header = new byte[TarBlockSize];
                    while (TryReadBlock(gzip, header))
                    {
                        if (IsEmptyBlock(header))
                        {
                            break;
                        }

                        string entryName = ReadTarText(header, 0, 100);
                        string prefix = ReadTarText(header, 345, 155);
                        if (!string.IsNullOrEmpty(prefix))
                        {
                            entryName = prefix + "/" + entryName;
                        }

                        long size = ReadTarSize(header, 124, 12);
                        if (string.Equals(
                                entryName.Replace('\\', '/'),
                                "package/package.json",
                                StringComparison.Ordinal))
                        {
                            if (size <= 0 || size > MaximumManifestBytes)
                            {
                                throw new InvalidDataException(
                                    "package/package.json has an invalid " +
                                    "size.");
                            }

                            var manifestBytes = new byte[(int)size];
                            ReadExactly(gzip, manifestBytes, 0, (int)size);
                            SkipExactly(gzip, PaddingFor(size));
                            string json = Encoding.UTF8.GetString(
                                manifestBytes);
                            PackageManifest manifest =
                                JsonUtility.FromJson<PackageManifest>(json);
                            if (manifest == null ||
                                string.IsNullOrWhiteSpace(manifest.name) ||
                                string.IsNullOrWhiteSpace(manifest.version))
                            {
                                throw new InvalidDataException(
                                    "package/package.json does not declare " +
                                    "name and version.");
                            }

                            packageName = manifest.name.Trim();
                            packageVersion = manifest.version.Trim();
                            error = string.Empty;
                            return true;
                        }

                        SkipExactly(gzip, size + PaddingFor(size));
                    }
                }

                error = "package/package.json was not found.";
                return false;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        private static bool TryReadBlock(Stream stream, byte[] buffer)
        {
            int read = 0;
            while (read < buffer.Length)
            {
                int count = stream.Read(
                    buffer,
                    read,
                    buffer.Length - read);
                if (count == 0)
                {
                    if (read == 0)
                    {
                        return false;
                    }

                    throw new EndOfStreamException(
                        "The tar header is incomplete.");
                }

                read += count;
            }

            return true;
        }

        private static void ReadExactly(
            Stream stream,
            byte[] buffer,
            int offset,
            int count)
        {
            int read = 0;
            while (read < count)
            {
                int current = stream.Read(
                    buffer,
                    offset + read,
                    count - read);
                if (current == 0)
                {
                    throw new EndOfStreamException(
                        "The tar entry is incomplete.");
                }

                read += current;
            }
        }

        private static void SkipExactly(Stream stream, long count)
        {
            var buffer = new byte[8192];
            long remaining = count;
            while (remaining > 0)
            {
                int requested = (int)Math.Min(buffer.Length, remaining);
                int read = stream.Read(buffer, 0, requested);
                if (read == 0)
                {
                    throw new EndOfStreamException(
                        "The tar entry is incomplete.");
                }

                remaining -= read;
            }
        }

        private static bool IsEmptyBlock(byte[] buffer)
        {
            for (int index = 0; index < buffer.Length; index++)
            {
                if (buffer[index] != 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static string ReadTarText(
            byte[] buffer,
            int offset,
            int count)
        {
            int length = 0;
            while (length < count && buffer[offset + length] != 0)
            {
                length++;
            }

            return Encoding.UTF8.GetString(buffer, offset, length).Trim();
        }

        private static long ReadTarSize(
            byte[] buffer,
            int offset,
            int count)
        {
            long value = 0;
            bool foundDigit = false;
            for (int index = 0; index < count; index++)
            {
                byte current = buffer[offset + index];
                if (current == 0 || current == (byte)' ')
                {
                    continue;
                }

                if (current < (byte)'0' || current > (byte)'7')
                {
                    throw new InvalidDataException(
                        "The tar entry size is invalid.");
                }

                foundDigit = true;
                checked
                {
                    value = value * 8 + current - (byte)'0';
                }
            }

            return foundDigit ? value : 0;
        }

        private static long PaddingFor(long size)
        {
            long remainder = size % TarBlockSize;
            return remainder == 0 ? 0 : TarBlockSize - remainder;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Preserve the original import error.
            }
        }

        [Serializable]
        private sealed class PackageManifest
        {
            public string name = string.Empty;
            public string version = string.Empty;
        }
    }
}
