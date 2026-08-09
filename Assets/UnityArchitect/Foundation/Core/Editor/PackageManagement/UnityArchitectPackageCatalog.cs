using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using PackageManagerPackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace UnityArchitect.Editor.PackageManagement
{
    internal enum UnityArchitectPackageSource
    {
        Registry = 0,
        Git = 1,
        LocalArchive = 2
    }

    internal sealed class UnityArchitectPackageRequirement
    {
        public string PackageName { get; }
        public string DisplayName { get; }
        public string Version { get; }
        public string InstallIdentifier { get; }
        public string LocalArchivePath { get; }
        public string LocalArchiveFullPath { get; }
        public string CompatibilityGroup { get; }
        public string ReleasePageUrl { get; }
        public UnityArchitectPackageSource Source { get; }

        public bool RequiresLocalArchive =>
            Source == UnityArchitectPackageSource.LocalArchive;

        public bool SupportsOnlineVersionCheck =>
            Source == UnityArchitectPackageSource.Registry;

        public UnityArchitectPackageRequirement(
            PackageRequirementDto source,
            string manifestPath)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            PackageName = RequireText(
                source.packageName,
                "packageName",
                manifestPath);
            DisplayName = string.IsNullOrWhiteSpace(source.displayName)
                ? PackageName
                : source.displayName.Trim();
            Version = RequireText(
                source.recommendedVersion,
                "recommendedVersion",
                manifestPath);
            InstallIdentifier = RequireText(
                source.installIdentifier,
                "installIdentifier",
                manifestPath);
            CompatibilityGroup = source.compatibilityGroup?.Trim() ??
                                 string.Empty;
            ReleasePageUrl = source.releasePageUrl?.Trim() ??
                             string.Empty;

            if (!Enum.TryParse(
                    source.source,
                    true,
                    out UnityArchitectPackageSource parsedSource))
            {
                throw new InvalidOperationException(
                    $"Package '{PackageName}' in '{manifestPath}' has " +
                    $"unsupported source '{source.source}'.");
            }

            Source = parsedSource;
            LocalArchivePath = source.localArchivePath?.Trim() ??
                               string.Empty;
            LocalArchiveFullPath = string.Empty;

            if (RequiresLocalArchive &&
                string.IsNullOrEmpty(LocalArchivePath))
            {
                throw new InvalidOperationException(
                    $"Package '{PackageName}' in '{manifestPath}' must " +
                    "declare localArchivePath.");
            }

            if (RequiresLocalArchive)
            {
                string projectRoot = Path.GetFullPath(
                    Path.Combine(Application.dataPath, ".."));
                LocalArchiveFullPath = Path.GetFullPath(
                    Path.Combine(projectRoot, LocalArchivePath));
                string projectPrefix = projectRoot.TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar) +
                    Path.DirectorySeparatorChar;

                if (!LocalArchiveFullPath.StartsWith(
                        projectPrefix,
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Package '{PackageName}' in '{manifestPath}' " +
                        "references a local archive outside the project.");
                }
            }
        }

        private static string RequireText(
            string value,
            string field,
            string manifestPath)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    $"Package requirements manifest '{manifestPath}' has " +
                    $"an empty '{field}'.");
            }

            return value.Trim();
        }
    }

    internal sealed class UnityArchitectModulePackages
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public string ManifestPath { get; }
        public UnityArchitectPackageRequirement[] Requirements { get; }

        public bool IsInstalledPackageManifest =>
            ManifestPath.StartsWith(
                "Packages/",
                StringComparison.OrdinalIgnoreCase);

        public UnityArchitectModulePackages(
            PackageRequirementsManifestDto source,
            string manifestPath)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (source.schemaVersion != 1)
            {
                throw new InvalidOperationException(
                    $"Package requirements manifest '{manifestPath}' uses " +
                    $"unsupported schema {source.schemaVersion}.");
            }

            Id = RequireText(source.moduleId, "moduleId", manifestPath);
            Name = RequireText(
                source.displayName,
                "displayName",
                manifestPath);
            Description = source.description?.Trim() ?? string.Empty;
            ManifestPath = manifestPath;

            PackageRequirementDto[] packages = source.packages ??
                                               Array.Empty<
                                                   PackageRequirementDto>();
            Requirements = new UnityArchitectPackageRequirement[
                packages.Length];
            var packageNames = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < packages.Length; index++)
            {
                var requirement = new UnityArchitectPackageRequirement(
                    packages[index],
                    manifestPath);

                if (!packageNames.Add(requirement.PackageName))
                {
                    throw new InvalidOperationException(
                        $"Package '{requirement.PackageName}' appears more " +
                        $"than once in '{manifestPath}'.");
                }

                Requirements[index] = requirement;
            }
        }

        private static string RequireText(
            string value,
            string field,
            string manifestPath)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    $"Package requirements manifest '{manifestPath}' has " +
                    $"an empty '{field}'.");
            }

            return value.Trim();
        }
    }

    internal static class UnityArchitectPackageCatalog
    {
        private const string ManifestFileName =
            "package-requirements.json";
        private const string SourceRoot =
            "Assets/UnityArchitect";

        private static UnityArchitectModulePackages[] _modules =
            Array.Empty<UnityArchitectModulePackages>();
        private static string[] _issues = Array.Empty<string>();

        public static IReadOnlyList<UnityArchitectModulePackages> Modules =>
            _modules;

        public static IReadOnlyList<string> Issues => _issues;

        public static void Refresh()
        {
            var modules = new List<UnityArchitectModulePackages>();
            var issues = new List<string>();
            var moduleIds = new HashSet<string>(StringComparer.Ordinal);
            var manifestPaths = new SortedSet<string>(StringComparer.Ordinal);
            string[] guids = AssetDatabase.IsValidFolder(SourceRoot)
                ? AssetDatabase.FindAssets(
                    "package-requirements t:TextAsset",
                    new[] { SourceRoot })
                : Array.Empty<string>();

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                if (!string.Equals(
                        Path.GetFileName(path),
                        ManifestFileName,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                manifestPaths.Add(path);
            }

            PackageManagerPackageInfo[] registeredPackages =
                PackageManagerPackageInfo.GetAllRegisteredPackages();
            for (int index = 0;
                 index < registeredPackages.Length;
                 index++)
            {
                PackageManagerPackageInfo package =
                    registeredPackages[index];
                if (string.IsNullOrEmpty(package.name) ||
                    !package.name.StartsWith(
                        "com.unityarchitect.",
                        StringComparison.Ordinal) ||
                    string.IsNullOrEmpty(package.assetPath))
                {
                    continue;
                }

                string path = package.assetPath.TrimEnd('/') + "/" +
                              ManifestFileName;
                if (AssetDatabase.LoadAssetAtPath<TextAsset>(path) != null)
                {
                    manifestPaths.Add(path);
                }
            }

            foreach (string path in manifestPaths)
            {
                try
                {
                    TextAsset asset =
                        AssetDatabase.LoadAssetAtPath<TextAsset>(path);
                    if (asset == null)
                    {
                        throw new InvalidOperationException(
                            $"Could not load manifest '{path}'.");
                    }

                    PackageRequirementsManifestDto dto =
                        JsonUtility.FromJson<PackageRequirementsManifestDto>(
                            asset.text);
                    var module = new UnityArchitectModulePackages(dto, path);

                    if (!moduleIds.Add(module.Id))
                    {
                        throw new InvalidOperationException(
                            $"Module id '{module.Id}' is registered more " +
                            "than once.");
                    }

                    modules.Add(module);
                }
                catch (Exception exception)
                {
                    issues.Add(exception.Message);
                }
            }

            modules.Sort(
                (left, right) => string.Compare(
                    left.Name,
                    right.Name,
                    StringComparison.OrdinalIgnoreCase));
            ValidateCompatibility(modules, issues);
            _modules = modules.ToArray();
            _issues = issues.ToArray();
        }

        public static bool HasConflict(
            UnityArchitectPackageRequirement requirement)
        {
            if (requirement == null)
            {
                return false;
            }

            for (int index = 0; index < _modules.Length; index++)
            {
                UnityArchitectPackageRequirement[] requirements =
                    _modules[index].Requirements;

                for (int packageIndex = 0;
                     packageIndex < requirements.Length;
                     packageIndex++)
                {
                    UnityArchitectPackageRequirement other =
                        requirements[packageIndex];

                    if (string.Equals(
                            other.PackageName,
                            requirement.PackageName,
                            StringComparison.Ordinal) &&
                        (!string.Equals(
                             other.Version,
                             requirement.Version,
                             StringComparison.Ordinal) ||
                         !string.Equals(
                             other.InstallIdentifier,
                             requirement.InstallIdentifier,
                             StringComparison.Ordinal)))
                    {
                        return true;
                    }

                    if (!string.IsNullOrEmpty(
                            requirement.CompatibilityGroup) &&
                        string.Equals(
                            other.CompatibilityGroup,
                            requirement.CompatibilityGroup,
                            StringComparison.Ordinal) &&
                        !string.Equals(
                            other.Version,
                            requirement.Version,
                            StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void ValidateCompatibility(
            List<UnityArchitectModulePackages> modules,
            List<string> issues)
        {
            var packages = new Dictionary<
                string,
                UnityArchitectPackageRequirement>(StringComparer.Ordinal);
            var groups = new Dictionary<
                string,
                UnityArchitectPackageRequirement>(StringComparer.Ordinal);

            for (int index = 0; index < modules.Count; index++)
            {
                UnityArchitectModulePackages module = modules[index];
                for (int packageIndex = 0;
                     packageIndex < module.Requirements.Length;
                     packageIndex++)
                {
                    UnityArchitectPackageRequirement requirement =
                        module.Requirements[packageIndex];

                    if (packages.TryGetValue(
                            requirement.PackageName,
                            out UnityArchitectPackageRequirement existing) &&
                        (!string.Equals(
                             existing.Version,
                             requirement.Version,
                             StringComparison.Ordinal) ||
                         !string.Equals(
                             existing.InstallIdentifier,
                             requirement.InstallIdentifier,
                             StringComparison.Ordinal)))
                    {
                        issues.Add(
                            $"Package '{requirement.PackageName}' has " +
                            $"conflicting recommendations " +
                            $"'{existing.Version}' and " +
                            $"'{requirement.Version}'.");
                    }
                    else
                    {
                        packages[requirement.PackageName] = requirement;
                    }

                    if (string.IsNullOrEmpty(
                            requirement.CompatibilityGroup))
                    {
                        continue;
                    }

                    if (groups.TryGetValue(
                            requirement.CompatibilityGroup,
                            out existing) &&
                        !string.Equals(
                            existing.Version,
                            requirement.Version,
                            StringComparison.Ordinal))
                    {
                        issues.Add(
                            $"Compatibility group " +
                            $"'{requirement.CompatibilityGroup}' mixes " +
                            $"versions '{existing.Version}' and " +
                            $"'{requirement.Version}'.");
                    }
                    else
                    {
                        groups[requirement.CompatibilityGroup] = requirement;
                    }
                }
            }
        }

    }

    [Serializable]
    internal sealed class PackageRequirementsManifestDto
    {
        public int schemaVersion = 0;
        public string moduleId = string.Empty;
        public string displayName = string.Empty;
        public string description = string.Empty;
        public PackageRequirementDto[] packages =
            Array.Empty<PackageRequirementDto>();
    }

    [Serializable]
    internal sealed class PackageRequirementDto
    {
        public string packageName = string.Empty;
        public string displayName = string.Empty;
        public string recommendedVersion = string.Empty;
        public string source = string.Empty;
        public string installIdentifier = string.Empty;
        public string localArchivePath = string.Empty;
        public string compatibilityGroup = string.Empty;
        public string releasePageUrl = string.Empty;
    }
}
