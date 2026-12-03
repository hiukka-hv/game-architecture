using System;
using System.IO;
using UnityEngine;

namespace UnityArchitect.Editor.PackageManagement
{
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

        public bool RequiresLocalArchive => Source == UnityArchitectPackageSource.LocalArchive;

        public bool SupportsOnlineVersionCheck => Source == UnityArchitectPackageSource.Registry;

        public UnityArchitectPackageRequirement(PackageRequirementDto source, string manifestPath)
            : this(source, manifestPath, Path.GetFullPath(Path.Combine(Application.dataPath, "..")))
        {
        }

        internal UnityArchitectPackageRequirement(PackageRequirementDto source, string manifestPath, string projectRoot)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            PackageName = RequireText(source.packageName, "packageName", manifestPath);
            DisplayName = string.IsNullOrWhiteSpace(source.displayName)
                ? PackageName
                : source.displayName.Trim();
            Version = RequireText(source.recommendedVersion, "recommendedVersion", manifestPath);
            InstallIdentifier = RequireText(source.installIdentifier, "installIdentifier", manifestPath);
            CompatibilityGroup = source.compatibilityGroup?.Trim() ??
                                 string.Empty;
            ReleasePageUrl = source.releasePageUrl?.Trim() ??
                             string.Empty;

            if (!Enum.TryParse(
                    source.source,
                    true,
                    out UnityArchitectPackageSource parsedSource) ||
                !Enum.IsDefined(typeof(UnityArchitectPackageSource), parsedSource))
            {
                throw new InvalidOperationException(
                    $"Package '{PackageName}' in '{manifestPath}' has " +
                    $"unsupported source '{source.source}'.");
            }

            Source = parsedSource;
            LocalArchivePath = source.localArchivePath?.Trim() ??
                               string.Empty;
            LocalArchiveFullPath = string.Empty;

            if (RequiresLocalArchive && string.IsNullOrEmpty(LocalArchivePath))
            {
                throw new InvalidOperationException($"Package '{PackageName}' in '{manifestPath}' must declare localArchivePath.");
            }

            if (RequiresLocalArchive)
            {
                projectRoot = Path.GetFullPath(projectRoot);
                LocalArchiveFullPath = Path.GetFullPath(Path.Combine(projectRoot, LocalArchivePath));
                string projectPrefix = projectRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                    Path.DirectorySeparatorChar;

                if (!LocalArchiveFullPath.StartsWith(projectPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Package '{PackageName}' in '{manifestPath}' " +
                        "references a local archive outside the project.");
                }
            }
        }

        public UnityArchitectPackageRequirement WithSelectedVersion(UnityArchitectPackageRequirement versionSource)
        {
            if (versionSource == null)
            {
                throw new ArgumentNullException(nameof(versionSource));
            }

            return new UnityArchitectPackageRequirement(this, versionSource.Version, versionSource.InstallIdentifier);
        }

        private UnityArchitectPackageRequirement(UnityArchitectPackageRequirement source, string version, string installIdentifier)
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

        /// <summary>
        /// Returns the trimmed value, or throws when a required manifest field is empty.
        /// </summary>
        internal static string RequireText(string value, string field, string manifestPath)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException($"Package requirements manifest '{manifestPath}' has an empty '{field}'.");
            }

            return value.Trim();
        }
    }
}
