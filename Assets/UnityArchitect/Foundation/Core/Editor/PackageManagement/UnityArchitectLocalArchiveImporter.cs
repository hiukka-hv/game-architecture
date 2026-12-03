using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;

namespace UnityArchitect.Editor.PackageManagement
{
    /// <summary>
    /// Finds, validates, and copies missing local SDK archives declared by module requirements from a user-selected folder.
    /// </summary>
    internal static class UnityArchitectLocalArchiveImporter
    {
        private const int MaximumArchiveCount = 4096;

        public static bool HasMissingArchives(IReadOnlyList<UnityArchitectModulePackages> modules)
        {
            return CollectMissingRequirements(modules).Count > 0;
        }

        public static bool TryImportMissingArchives(IReadOnlyList<UnityArchitectModulePackages> modules, out string message)
        {
            List<UnityArchitectPackageRequirement> requirements = CollectMissingRequirements(modules);
            if (requirements.Count == 0)
            {
                message = "All required local SDK archives are available.";
                return false;
            }

            string sourceDirectory = EditorUtility.OpenFolderPanel("Select Downloaded SDK Folder", string.Empty, string.Empty);
            if (string.IsNullOrEmpty(sourceDirectory))
            {
                message = string.Empty;
                return false;
            }

            if (!TryFindArchives(sourceDirectory, requirements, out Dictionary<string, string> sources, out string discoveryError))
            {
                EditorUtility.DisplayDialog("SDK Archives Not Ready", discoveryError, "Close");
                message = discoveryError;
                return false;
            }

            var importRequirements = new List<UnityArchitectPackageRequirement>();
            var stillMissing = new List<string>();
            PartitionBySource(requirements, sources, importRequirements, stillMissing);
            if (!TryBuildPreview(importRequirements, sources, stillMissing, out string preview, out message))
            {
                return false;
            }

            if (!EditorUtility.DisplayDialog("Import SDK Archives", preview, "Import Archives", "Cancel"))
            {
                message = string.Empty;
                return false;
            }

            if (!UnityArchitectArchiveImportTransaction.TryCopyArchives(importRequirements, sources, out string copyError))
            {
                EditorUtility.DisplayDialog("SDK Archive Import Failed", copyError, "Close");
                message = copyError;
                return false;
            }

            message = importRequirements.Count == 1
                ? "Imported 1 SDK archive."
                : $"Imported {importRequirements.Count} SDK archives.";
            return true;
        }

        private static void PartitionBySource(List<UnityArchitectPackageRequirement> requirements,
            Dictionary<string, string> sources, List<UnityArchitectPackageRequirement> importRequirements, List<string> stillMissing)
        {
            for (int index = 0; index < requirements.Count; index++)
            {
                UnityArchitectPackageRequirement requirement = requirements[index];
                string fileName = Path.GetFileName(requirement.LocalArchiveFullPath);
                if (sources.ContainsKey(fileName))
                {
                    importRequirements.Add(requirement);
                }
                else
                {
                    stillMissing.Add(fileName);
                }
            }
        }

        private static bool TryBuildPreview(List<UnityArchitectPackageRequirement> importRequirements,
            Dictionary<string, string> sources, List<string> stillMissing, out string previewText, out string message)
        {
            previewText = string.Empty;
            message = string.Empty;
            var preview = new StringBuilder();
            preview.AppendLine("Package Setup will copy these verified archives into the project:");
            preview.AppendLine();

            for (int index = 0; index < importRequirements.Count; index++)
            {
                UnityArchitectPackageRequirement requirement = importRequirements[index];
                string fileName = Path.GetFileName(requirement.LocalArchiveFullPath);
                string source = sources[fileName];

                if (!UnityArchitectArchiveIdentityReader.TryReadPackageIdentity(
                        source,
                        out string packageName,
                        out string packageVersion,
                        out string validationError))
                {
                    string error = $"Archive '{source}' is invalid: {validationError}";
                    EditorUtility.DisplayDialog("Invalid SDK Archive", error, "Close");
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
                    string error = $"Archive '{source}' contains " +
                        $"'{packageName}@{packageVersion}', but Package " +
                        $"Setup requires '{requirement.PackageName}@" +
                        $"{requirement.Version}'.";
                    EditorUtility.DisplayDialog("SDK Archive Does Not Match", error, "Close");
                    message = error;
                    return false;
                }

                preview.AppendLine($"{requirement.DisplayName} ({packageName}@{packageVersion})");
                preview.AppendLine($"  {source}");
                preview.AppendLine($"  → {requirement.LocalArchivePath}");
                preview.AppendLine();
            }

            if (stillMissing.Count > 0)
            {
                stillMissing.Sort(StringComparer.OrdinalIgnoreCase);
                preview.AppendLine("Still missing from other SDK folders:");
                preview.AppendLine("- " + string.Join("\n- ", stillMissing));
                preview.AppendLine();
            }

            previewText = preview.ToString();
            return true;
        }

        private static List<UnityArchitectPackageRequirement>
            CollectMissingRequirements(IReadOnlyList<UnityArchitectModulePackages> modules)
        {
            var requirements = new List<UnityArchitectPackageRequirement>();
            var packageNames = new HashSet<string>(StringComparer.Ordinal);

            if (modules == null)
            {
                return requirements;
            }

            for (int moduleIndex = 0; moduleIndex < modules.Count; moduleIndex++)
            {
                UnityArchitectPackageRequirement[] moduleRequirements = modules[moduleIndex].Requirements;
                for (int index = 0; index < moduleRequirements.Length; index++)
                {
                    UnityArchitectPackageRequirement requirement = moduleRequirements[index];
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

            requirements.Sort((left, right) => string.Compare(left.PackageName, right.PackageName, StringComparison.Ordinal));
            return requirements;
        }

        private static bool TryFindArchives(
            string sourceDirectory,
            IReadOnlyList<UnityArchitectPackageRequirement> requirements,
            out Dictionary<string, string> sources,
            out string error)
        {
            sources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var expectedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < requirements.Count; index++)
            {
                expectedNames.Add(Path.GetFileName(requirements[index].LocalArchiveFullPath));
            }

            try
            {
                int archiveCount = 0;
                foreach (string path in Directory.EnumerateFiles(sourceDirectory, "*.tgz", SearchOption.AllDirectories))
                {
                    archiveCount++;
                    if (archiveCount > MaximumArchiveCount)
                    {
                        error = "The selected folder contains too many .tgz " +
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
                        error = $"More than one '{fileName}' was found. " +
                            "Select a folder containing one SDK version.";
                        return false;
                    }

                    sources.Add(fileName, Path.GetFullPath(path));
                }
            }
            catch (Exception exception)
            {
                error = "Could not inspect the selected SDK folder: " +
                    exception.Message;
                return false;
            }

            if (sources.Count == 0)
            {
                error = "The selected folder does not contain any archive " +
                    "currently declared by imported module requirements.";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}
