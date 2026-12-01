using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using PackageManagerPackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace UnityArchitect.Editor.PackageManagement
{
    internal static class UnityArchitectPackageCatalog
    {
        private const string ManifestFileName = "package-requirements.json";
        private const string SourceRoot = "Assets/UnityArchitect";

        private static UnityArchitectModulePackages[] _modules = Array.Empty<UnityArchitectModulePackages>();
        private static string[] _issues = Array.Empty<string>();

        public static IReadOnlyList<UnityArchitectModulePackages> Modules => _modules;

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
                if (!string.Equals(Path.GetFileName(path), ManifestFileName, StringComparison.Ordinal))
                {
                    continue;
                }

                manifestPaths.Add(path);
            }

            PackageManagerPackageInfo[] registeredPackages = PackageManagerPackageInfo.GetAllRegisteredPackages();
            for (int index = 0; index < registeredPackages.Length; index++)
            {
                PackageManagerPackageInfo package = registeredPackages[index];
                if (string.IsNullOrEmpty(package.name) ||
                    !package.name.StartsWith("com.unityarchitect.", StringComparison.Ordinal) ||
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
                    TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
                    if (asset == null)
                    {
                        throw new InvalidOperationException($"Could not load manifest '{path}'.");
                    }

                    PackageRequirementsManifestDto dto = JsonUtility.FromJson<PackageRequirementsManifestDto>(asset.text);
                    var module = new UnityArchitectModulePackages(dto, path);

                    if (!moduleIds.Add(module.Id))
                    {
                        throw new InvalidOperationException($"Module id '{module.Id}' is registered more " + "than once.");
                    }

                    modules.Add(module);
                }
                catch (Exception exception)
                {
                    issues.Add(exception.Message);
                }
            }

            modules.Sort((left, right) => string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase));
            UnityArchitectPackageVersionPolicy.ResolveSharedVersions(modules);
            UnityArchitectPackageVersionPolicy.ValidateCompatibility(modules, issues);
            ValidateScopedRegistries(modules, issues);
            _modules = modules.ToArray();
            _issues = issues.ToArray();
        }

        public static bool HasConflict(UnityArchitectPackageRequirement requirement)
        {
            return UnityArchitectPackageVersionPolicy.HasConflict(_modules, requirement);
        }

        internal static bool IsInstalledVersionSatisfied(UnityArchitectPackageRequirement requirement, string installedVersion)
        {
            return UnityArchitectPackageVersionPolicy.IsInstalledVersionSatisfied(requirement, installedVersion);
        }

        internal static bool IsInstalledVersionSatisfied(string packageName, string installIdentifier, string installedVersion, string recommendedVersion)
        {
            return UnityArchitectPackageVersionPolicy.IsInstalledVersionSatisfied(packageName, installIdentifier, installedVersion, recommendedVersion);
        }

        private static void ValidateScopedRegistries(List<UnityArchitectModulePackages> modules, List<string> issues)
        {
            var byName = new Dictionary<string, UnityArchitectScopedRegistryRequirement>(StringComparer.OrdinalIgnoreCase);

            for (int moduleIndex = 0; moduleIndex < modules.Count; moduleIndex++)
            {
                UnityArchitectScopedRegistryRequirement[] registries = modules[moduleIndex].ScopedRegistries;
                for (int index = 0; index < registries.Length; index++)
                {
                    UnityArchitectScopedRegistryRequirement registry = registries[index];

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
}
