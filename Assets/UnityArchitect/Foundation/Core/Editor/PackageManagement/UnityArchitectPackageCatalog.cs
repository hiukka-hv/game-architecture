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

        public UnityArchitectPackageRequirement WithSelectedVersion(
            UnityArchitectPackageRequirement versionSource)
        {
            if (versionSource == null)
            {
                throw new ArgumentNullException(nameof(versionSource));
            }

            return new UnityArchitectPackageRequirement(
                this,
                versionSource.Version,
                versionSource.InstallIdentifier);
        }

        private UnityArchitectPackageRequirement(
            UnityArchitectPackageRequirement source,
            string version,
            string installIdentifier)
        {
            PackageName = source.PackageName;
            DisplayName = source.DisplayName;
            Version = version;
            InstallIdentifier = installIdentifier;
            LocalArchivePath = source.LocalArchivePath;
            LocalArchiveFullPath = source.LocalArchiveFullPath;
            CompatibilityGroup = source.CompatibilityGroup;
            ReleasePageUrl = source.ReleasePageUrl;
            Source = source.Source;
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

    internal sealed class UnityArchitectScopedRegistryRequirement
    {
        public string Name { get; }
        public string Url { get; }
        public string[] Scopes { get; }

        public UnityArchitectScopedRegistryRequirement(
            ScopedRegistryRequirementDto source,
            string manifestPath)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            Name = RequireText(source.name, "name", manifestPath);
            Url = NormalizeUrl(
                RequireText(source.url, "url", manifestPath),
                manifestPath);

            string[] sourceScopes = source.scopes ?? Array.Empty<string>();
            if (sourceScopes.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Scoped registry '{Name}' in '{manifestPath}' must " +
                    "declare at least one scope.");
            }

            var scopes = new SortedSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < sourceScopes.Length; index++)
            {
                string scope = RequireText(
                    sourceScopes[index],
                    $"scopes[{index}]",
                    manifestPath);
                if (!scope.Contains("."))
                {
                    throw new InvalidOperationException(
                        $"Scoped registry '{Name}' in '{manifestPath}' has " +
                        $"invalid scope '{scope}'. Use a reverse-domain " +
                        "package scope such as 'com.vendor'.");
                }

                scopes.Add(scope);
            }

            Scopes = new string[scopes.Count];
            scopes.CopyTo(Scopes);
        }

        private static string NormalizeUrl(
            string value,
            string manifestPath)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out Uri uri) ||
                !string.Equals(
                    uri.Scheme,
                    Uri.UriSchemeHttps,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Scoped registry URL '{value}' in '{manifestPath}' " +
                    "must be an absolute HTTPS URL.");
            }

            return value.TrimEnd('/');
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
                    $"an empty scoped registry '{field}'.");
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
        public UnityArchitectScopedRegistryRequirement[] ScopedRegistries
        {
            get;
        }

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

            if (source.schemaVersion != 1 && source.schemaVersion != 2)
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

            ScopedRegistryRequirementDto[] registryDtos =
                source.schemaVersion >= 2
                    ? source.scopedRegistries ??
                      Array.Empty<ScopedRegistryRequirementDto>()
                    : Array.Empty<ScopedRegistryRequirementDto>();
            ScopedRegistries =
                new UnityArchitectScopedRegistryRequirement[
                    registryDtos.Length];
            var registryNames = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            var registryUrls = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < registryDtos.Length; index++)
            {
                var registry = new UnityArchitectScopedRegistryRequirement(
                    registryDtos[index],
                    manifestPath);
                if (!registryNames.Add(registry.Name))
                {
                    throw new InvalidOperationException(
                        $"Scoped registry name '{registry.Name}' appears " +
                        $"more than once in '{manifestPath}'.");
                }

                if (!registryUrls.Add(registry.Url))
                {
                    throw new InvalidOperationException(
                        $"Scoped registry URL '{registry.Url}' appears " +
                        $"more than once in '{manifestPath}'.");
                }

                ScopedRegistries[index] = registry;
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
            ResolveSharedVersions(modules);
            ValidateCompatibility(modules, issues);
            ValidateScopedRegistries(modules, issues);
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

        internal static bool IsInstalledVersionSatisfied(
            UnityArchitectPackageRequirement requirement,
            string installedVersion)
        {
            if (requirement == null)
            {
                return false;
            }

            if (requirement.RequiresLocalArchive)
            {
                return !string.IsNullOrWhiteSpace(installedVersion);
            }

            return IsInstalledVersionSatisfied(
                requirement.PackageName,
                requirement.InstallIdentifier,
                installedVersion,
                requirement.Version);
        }

        internal static bool IsInstalledVersionSatisfied(
            string packageName,
            string installIdentifier,
            string installedVersion,
            string recommendedVersion)
        {
            if (string.IsNullOrEmpty(recommendedVersion))
            {
                return true;
            }

            if (string.Equals(
                    installedVersion,
                    recommendedVersion,
                    StringComparison.Ordinal))
            {
                return true;
            }

            if ((!HasCanonicalRegistryIdentifier(
                     packageName,
                     recommendedVersion,
                     installIdentifier) &&
                 !HasUnpinnedGitIdentifier(installIdentifier)) ||
                !TryCompareStableVersions(
                    installedVersion,
                    recommendedVersion,
                    out int comparison))
            {
                return false;
            }

            return comparison >= 0;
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

        private static void ResolveSharedVersions(
            List<UnityArchitectModulePackages> modules)
        {
            var selectedVersions = new Dictionary<
                string,
                UnityArchitectPackageRequirement>(StringComparer.Ordinal);

            for (int moduleIndex = 0;
                 moduleIndex < modules.Count;
                 moduleIndex++)
            {
                UnityArchitectPackageRequirement[] requirements =
                    modules[moduleIndex].Requirements;
                for (int index = 0; index < requirements.Length; index++)
                {
                    UnityArchitectPackageRequirement requirement =
                        requirements[index];
                    if (!selectedVersions.TryGetValue(
                            requirement.PackageName,
                            out UnityArchitectPackageRequirement selected))
                    {
                        selectedVersions.Add(
                            requirement.PackageName,
                            requirement);
                        continue;
                    }

                    if (TrySelectHigherVersion(
                            selected,
                            requirement,
                            out UnityArchitectPackageRequirement higher))
                    {
                        selectedVersions[requirement.PackageName] = higher;
                    }
                }
            }

            for (int moduleIndex = 0;
                 moduleIndex < modules.Count;
                 moduleIndex++)
            {
                UnityArchitectPackageRequirement[] requirements =
                    modules[moduleIndex].Requirements;
                for (int index = 0; index < requirements.Length; index++)
                {
                    UnityArchitectPackageRequirement requirement =
                        requirements[index];
                    UnityArchitectPackageRequirement selected =
                        selectedVersions[requirement.PackageName];
                    if (TrySelectHigherVersion(
                            requirement,
                            selected,
                            out _))
                    {
                        requirements[index] =
                            requirement.WithSelectedVersion(selected);
                    }
                }
            }
        }

        private static bool TrySelectHigherVersion(
            UnityArchitectPackageRequirement left,
            UnityArchitectPackageRequirement right,
            out UnityArchitectPackageRequirement higher)
        {
            higher = left;
            if (!string.Equals(
                    left.PackageName,
                    right.PackageName,
                    StringComparison.Ordinal) ||
                !CanShareSelectedVersion(left, right) ||
                !TryCompareStableVersions(
                    left.Version,
                    right.Version,
                    out int comparison))
            {
                return false;
            }

            higher = comparison >= 0
                ? left
                : right;
            return true;
        }

        private static bool CanShareSelectedVersion(
            UnityArchitectPackageRequirement left,
            UnityArchitectPackageRequirement right)
        {
            if (left.Source != right.Source)
            {
                return false;
            }

            if (left.Source == UnityArchitectPackageSource.Registry)
            {
                return HasCanonicalRegistryIdentifier(left) &&
                       HasCanonicalRegistryIdentifier(right);
            }

            return left.Source == UnityArchitectPackageSource.Git &&
                   string.Equals(
                       left.InstallIdentifier,
                       right.InstallIdentifier,
                       StringComparison.Ordinal) &&
                   HasUnpinnedGitIdentifier(left.InstallIdentifier);
        }

        private static bool HasCanonicalRegistryIdentifier(
            UnityArchitectPackageRequirement requirement)
        {
            return HasCanonicalRegistryIdentifier(
                requirement.PackageName,
                requirement.Version,
                requirement.InstallIdentifier);
        }

        private static bool HasCanonicalRegistryIdentifier(
            string packageName,
            string version,
            string installIdentifier)
        {
            return string.Equals(
                installIdentifier,
                packageName + "@" + version,
                StringComparison.Ordinal);
        }

        private static bool HasUnpinnedGitIdentifier(
            string installIdentifier)
        {
            if (string.IsNullOrWhiteSpace(installIdentifier) ||
                installIdentifier.IndexOf(
                    "#",
                    StringComparison.Ordinal) >= 0)
            {
                return false;
            }

            return (installIdentifier.StartsWith(
                        "https://",
                        StringComparison.OrdinalIgnoreCase) ||
                    installIdentifier.StartsWith(
                        "http://",
                        StringComparison.OrdinalIgnoreCase)) &&
                   installIdentifier.IndexOf(
                       ".git",
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool TryCompareStableVersions(
            string left,
            string right,
            out int comparison)
        {
            comparison = 0;
            if (!System.Version.TryParse(
                    left,
                    out System.Version leftVersion) ||
                !System.Version.TryParse(
                    right,
                    out System.Version rightVersion))
            {
                return false;
            }

            comparison = leftVersion.CompareTo(rightVersion);
            return true;
        }

        private static void ValidateScopedRegistries(
            List<UnityArchitectModulePackages> modules,
            List<string> issues)
        {
            var byName = new Dictionary<
                string,
                UnityArchitectScopedRegistryRequirement>(
                StringComparer.OrdinalIgnoreCase);

            for (int moduleIndex = 0;
                 moduleIndex < modules.Count;
                 moduleIndex++)
            {
                UnityArchitectScopedRegistryRequirement[] registries =
                    modules[moduleIndex].ScopedRegistries;
                for (int index = 0; index < registries.Length; index++)
                {
                    UnityArchitectScopedRegistryRequirement registry =
                        registries[index];

                    if (byName.TryGetValue(
                            registry.Name,
                            out UnityArchitectScopedRegistryRequirement named) &&
                        !string.Equals(
                            named.Url,
                            registry.Url,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        issues.Add(
                            $"Scoped registry name '{registry.Name}' uses " +
                            $"conflicting URLs '{named.Url}' and " +
                            $"'{registry.Url}'.");
                    }
                    else
                    {
                        byName[registry.Name] = registry;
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
        public ScopedRegistryRequirementDto[] scopedRegistries =
            Array.Empty<ScopedRegistryRequirementDto>();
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

    [Serializable]
    internal sealed class ScopedRegistryRequirementDto
    {
        public string name = string.Empty;
        public string url = string.Empty;
        public string[] scopes = Array.Empty<string>();
    }
}
