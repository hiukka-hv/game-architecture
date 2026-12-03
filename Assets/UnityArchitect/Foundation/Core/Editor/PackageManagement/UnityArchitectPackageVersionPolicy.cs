using System;
using System.Collections.Generic;

namespace UnityArchitect.Editor.PackageManagement
{
    internal static class UnityArchitectPackageVersionPolicy
    {
        internal static bool HasConflict(IReadOnlyList<UnityArchitectModulePackages> modules, UnityArchitectPackageRequirement requirement)
        {
            if (requirement == null)
            {
                return false;
            }

            for (int index = 0; index < modules.Count; index++)
            {
                UnityArchitectPackageRequirement[] requirements = modules[index].Requirements;

                for (int packageIndex = 0; packageIndex < requirements.Length; packageIndex++)
                {
                    UnityArchitectPackageRequirement other = requirements[packageIndex];

                    if (string.Equals(
                            other.PackageName,
                            requirement.PackageName,
                            StringComparison.Ordinal) &&
                        !HasSameRecommendation(other, requirement))
                    {
                        return true;
                    }

                    if (!string.IsNullOrEmpty(
                            requirement.CompatibilityGroup) &&
                        string.Equals(other.CompatibilityGroup, requirement.CompatibilityGroup, StringComparison.Ordinal) &&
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

        internal static bool HasSameRecommendation(UnityArchitectPackageRequirement left, UnityArchitectPackageRequirement right)
        {
            return left.Source == right.Source &&
                   string.Equals(left.PackageName, right.PackageName, StringComparison.Ordinal) &&
                   string.Equals(left.Version, right.Version, StringComparison.Ordinal) &&
                   string.Equals(left.InstallIdentifier, right.InstallIdentifier, StringComparison.Ordinal) &&
                   (!left.RequiresLocalArchive ||
                    string.Equals(left.LocalArchiveFullPath, right.LocalArchiveFullPath, StringComparison.Ordinal));
        }

        internal static bool IsInstalledVersionSatisfied(UnityArchitectPackageRequirement requirement, string installedVersion)
        {
            if (requirement == null)
            {
                return false;
            }

            return IsInstalledVersionSatisfied(
                requirement.Source,
                requirement.PackageName,
                requirement.InstallIdentifier,
                installedVersion,
                requirement.Version);
        }

        internal static bool IsInstalledVersionSatisfied(
            UnityArchitectPackageSource source,
            string packageName,
            string installIdentifier,
            string installedVersion,
            string recommendedVersion)
        {
            if (source == UnityArchitectPackageSource.LocalArchive)
            {
                return !string.IsNullOrWhiteSpace(installedVersion);
            }

            return IsInstalledVersionSatisfied(packageName, installIdentifier, installedVersion, recommendedVersion);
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

            if (string.Equals(installedVersion, recommendedVersion, StringComparison.Ordinal))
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

        internal static void ValidateCompatibility(List<UnityArchitectModulePackages> modules, List<string> issues)
        {
            var packages = new Dictionary<string, UnityArchitectPackageRequirement>(StringComparer.Ordinal);
            var groups = new Dictionary<string, UnityArchitectPackageRequirement>(StringComparer.Ordinal);

            for (int index = 0; index < modules.Count; index++)
            {
                UnityArchitectModulePackages module = modules[index];
                for (int packageIndex = 0; packageIndex < module.Requirements.Length; packageIndex++)
                {
                    UnityArchitectPackageRequirement requirement = module.Requirements[packageIndex];

                    if (packages.TryGetValue(
                            requirement.PackageName,
                            out UnityArchitectPackageRequirement existing) &&
                        !HasSameRecommendation(existing, requirement))
                    {
                        issues.Add(
                            $"Package '{requirement.PackageName}' has " +
                            $"conflicting recommendations " +
                            $"'{existing.Source}:{existing.Version} ({existing.InstallIdentifier})' and " +
                            $"'{requirement.Source}:{requirement.Version} ({requirement.InstallIdentifier})'.");
                    }
                    else
                    {
                        packages[requirement.PackageName] = requirement;
                    }

                    if (string.IsNullOrEmpty(requirement.CompatibilityGroup))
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

        internal static void ResolveSharedVersions(List<UnityArchitectModulePackages> modules)
        {
            var selectedVersions = new Dictionary<string, UnityArchitectPackageRequirement>(StringComparer.Ordinal);

            for (int moduleIndex = 0; moduleIndex < modules.Count; moduleIndex++)
            {
                UnityArchitectPackageRequirement[] requirements = modules[moduleIndex].Requirements;
                for (int index = 0; index < requirements.Length; index++)
                {
                    UnityArchitectPackageRequirement requirement = requirements[index];
                    if (!selectedVersions.TryGetValue(requirement.PackageName, out UnityArchitectPackageRequirement selected))
                    {
                        selectedVersions.Add(requirement.PackageName, requirement);
                        continue;
                    }

                    if (TrySelectHigherVersion(selected, requirement, out UnityArchitectPackageRequirement higher))
                    {
                        selectedVersions[requirement.PackageName] = higher;
                    }
                }
            }

            for (int moduleIndex = 0; moduleIndex < modules.Count; moduleIndex++)
            {
                UnityArchitectPackageRequirement[] requirements = modules[moduleIndex].Requirements;
                for (int index = 0; index < requirements.Length; index++)
                {
                    UnityArchitectPackageRequirement requirement = requirements[index];
                    UnityArchitectPackageRequirement selected = selectedVersions[requirement.PackageName];
                    if (TrySelectHigherVersion(requirement, selected, out _))
                    {
                        requirements[index] = requirement.WithSelectedVersion(selected);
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

        private static bool CanShareSelectedVersion(UnityArchitectPackageRequirement left, UnityArchitectPackageRequirement right)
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
                   string.Equals(left.InstallIdentifier, right.InstallIdentifier, StringComparison.Ordinal) &&
                   HasUnpinnedGitIdentifier(left.InstallIdentifier);
        }

        private static bool HasCanonicalRegistryIdentifier(UnityArchitectPackageRequirement requirement)
        {
            return HasCanonicalRegistryIdentifier(requirement.PackageName, requirement.Version, requirement.InstallIdentifier);
        }

        private static bool HasCanonicalRegistryIdentifier(string packageName, string version, string installIdentifier)
        {
            return string.Equals(installIdentifier, packageName + "@" + version, StringComparison.Ordinal);
        }

        private static bool HasUnpinnedGitIdentifier(string installIdentifier)
        {
            if (string.IsNullOrWhiteSpace(installIdentifier) || installIdentifier.IndexOf("#", StringComparison.Ordinal) >= 0)
            {
                return false;
            }

            return (installIdentifier.StartsWith(
                        "https://",
                        StringComparison.OrdinalIgnoreCase) ||
                    installIdentifier.StartsWith(
                        "http://",
                        StringComparison.OrdinalIgnoreCase)) &&
                   installIdentifier.IndexOf(".git", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool TryCompareStableVersions(string left, string right, out int comparison)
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
    }
}
