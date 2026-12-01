using System;
using System.Collections.Generic;

namespace UnityArchitect.Editor.PackageManagement
{
    internal sealed class UnityArchitectModulePackages
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public string ManifestPath { get; }
        public UnityArchitectPackageRequirement[] Requirements { get; }
        public UnityArchitectScopedRegistryRequirement[] ScopedRegistries { get; }

        public bool IsInstalledPackageManifest =>
            ManifestPath.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase);

        public UnityArchitectModulePackages(PackageRequirementsManifestDto source, string manifestPath)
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
            Name = RequireText(source.displayName, "displayName", manifestPath);
            Description = source.description?.Trim() ?? string.Empty;
            ManifestPath = manifestPath;

            PackageRequirementDto[] packages = source.packages ??
                                               Array.Empty<PackageRequirementDto>();
            Requirements = new UnityArchitectPackageRequirement[
                packages.Length];
            var packageNames = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < packages.Length; index++)
            {
                var requirement = new UnityArchitectPackageRequirement(packages[index], manifestPath);

                if (!packageNames.Add(requirement.PackageName))
                {
                    throw new InvalidOperationException(
                        $"Package '{requirement.PackageName}' appears more " +
                        $"than once in '{manifestPath}'.");
                }

                Requirements[index] = requirement;
            }

            ScopedRegistryRequirementDto[] registryDtos = source.schemaVersion >= 2
                    ? source.scopedRegistries ??
                      Array.Empty<ScopedRegistryRequirementDto>()
                    : Array.Empty<ScopedRegistryRequirementDto>();
            ScopedRegistries = new UnityArchitectScopedRegistryRequirement[
                    registryDtos.Length];
            var registryNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var registryUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < registryDtos.Length; index++)
            {
                var registry = new UnityArchitectScopedRegistryRequirement(registryDtos[index], manifestPath);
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

        private static string RequireText(string value, string field, string manifestPath)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException($"Package requirements manifest '{manifestPath}' has " + $"an empty '{field}'.");
            }

            return value.Trim();
        }
    }
}
