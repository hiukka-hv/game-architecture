using System;
using System.Collections.Generic;
using System.IO;

namespace UnityArchitect.Editor.PackageManagement
{
    internal sealed class UnityArchitectPackageSetupSnapshot
    {
        public IReadOnlyList<ModuleState> Modules { get; }
        public IReadOnlyList<UnityArchitectModulePackages> CatalogModules { get; }
        public IReadOnlyList<string> Issues { get; }
        public bool HasInstalledSnapshot { get; }
        public bool HasMissingArchives { get; }
        public bool AreRegistriesReady { get; }

        private UnityArchitectPackageSetupSnapshot(IReadOnlyList<UnityArchitectModulePackages> catalogModules, IReadOnlyList<string> issues,
            bool hasInstalledSnapshot, Func<string, string> installedVersion, Func<string, string> latestVersion,
            Func<string, bool> archiveExists,
            Func<UnityArchitectScopedRegistryRequirement, UnityArchitectScopedRegistryStatus> inspectRegistry)
        {
            HasInstalledSnapshot = hasInstalledSnapshot;
            CatalogModules = new List<UnityArchitectModulePackages>(catalogModules).AsReadOnly();
            Issues = new List<string>(issues).AsReadOnly();
            var modules = new List<ModuleState>(CatalogModules.Count);
            bool archivesMissing = false;
            bool registriesReady = true;
            foreach (UnityArchitectModulePackages module in CatalogModules)
            {
                var registries = new List<RegistryState>(module.ScopedRegistries.Length);
                foreach (UnityArchitectScopedRegistryRequirement registry in module.ScopedRegistries)
                {
                    registries.Add(new RegistryState(registry, inspectRegistry(registry)));
                }

                var requirements = new List<RequirementState>(module.Requirements.Length);
                foreach (UnityArchitectPackageRequirement requirement in module.Requirements)
                {
                    string installed = hasInstalledSnapshot ? installedVersion(requirement.PackageName) : null;
                    bool conflict = UnityArchitectPackageVersionPolicy.HasConflict(CatalogModules, requirement);
                    requirements.Add(new RequirementState(requirement, hasInstalledSnapshot, conflict, installed,
                        latestVersion(requirement.PackageName), archiveExists));
                }

                var state = new ModuleState(module, hasInstalledSnapshot, requirements, registries);
                modules.Add(state);
                archivesMissing |= state.HasMissingArchives;
                registriesReady &= state.AreRegistriesReady;
            }

            Modules = modules.AsReadOnly();
            HasMissingArchives = archivesMissing;
            AreRegistriesReady = registriesReady;
        }

        public static UnityArchitectPackageSetupSnapshot Capture()
        {
            return Capture(UnityArchitectPackageCatalog.Modules, UnityArchitectPackageCatalog.Issues,
                UnityArchitectPackageInstaller.HasInstalledPackageSnapshot,
                name => UnityArchitectPackageInstaller.TryGetInstalledVersion(name, out string version) ? version : null,
                name => UnityArchitectPackageInstaller.TryGetLatestVersion(name, out string version) ? version : null,
                File.Exists, UnityArchitectScopedRegistryManifest.Inspect);
        }

        internal static UnityArchitectPackageSetupSnapshot Capture(IReadOnlyList<UnityArchitectModulePackages> modules,
            IReadOnlyList<string> issues, bool hasInstalledSnapshot, Func<string, string> installedVersion,
            Func<string, string> latestVersion, Func<string, bool> archiveExists,
            Func<UnityArchitectScopedRegistryRequirement, UnityArchitectScopedRegistryStatus> inspectRegistry)
        {
            return new UnityArchitectPackageSetupSnapshot(
                modules,
                issues,
                hasInstalledSnapshot,
                installedVersion,
                latestVersion,
                archiveExists,
                inspectRegistry);
        }

        internal sealed class ModuleState
        {
            public UnityArchitectModulePackages Module { get; }
            public IReadOnlyList<RequirementState> Requirements { get; }
            public IReadOnlyList<RegistryState> Registries { get; }
            public bool AreRegistriesReady { get; }
            public bool IsReady { get; }
            public bool HasMissingArchives { get; }
            public bool HasConflict { get; }

            internal ModuleState(UnityArchitectModulePackages module, bool hasInstalledSnapshot,
                List<RequirementState> requirements, List<RegistryState> registries)
            {
                Module = module;
                bool registriesReady = true;
                bool conflict = false;
                foreach (RegistryState state in registries)
                {
                    registriesReady &= state.Status.IsReady;
                    conflict |= !state.Status.IsReady && !state.Status.CanRepair;
                }

                bool ready = hasInstalledSnapshot && registriesReady;
                bool archiveMissing = false;
                foreach (RequirementState state in requirements)
                {
                    ready &= state.IsSatisfied;
                    archiveMissing |= state.ArchiveMissing;
                    conflict |= state.HasConflict;
                }

                Registries = registries.AsReadOnly();
                Requirements = requirements.AsReadOnly();
                AreRegistriesReady = registriesReady;
                IsReady = ready && !conflict;
                HasMissingArchives = archiveMissing;
                HasConflict = conflict;
            }
        }

        internal sealed class RequirementState
        {
            public UnityArchitectPackageRequirement Requirement { get; }
            public bool HasInstalledSnapshot { get; }
            public bool IsSatisfied { get; }
            public bool ArchiveMissing { get; }
            public bool HasConflict { get; }
            public string InstalledVersion { get; }
            public string LatestVersion { get; }

            internal RequirementState(UnityArchitectPackageRequirement requirement, bool hasInstalledSnapshot, bool hasConflict,
                string installedVersion, string latestVersion, Func<string, bool> archiveExists)
            {
                Requirement = requirement;
                HasInstalledSnapshot = hasInstalledSnapshot;
                HasConflict = hasConflict;
                InstalledVersion = installedVersion;
                LatestVersion = latestVersion;
                IsSatisfied = hasInstalledSnapshot && installedVersion != null &&
                    UnityArchitectPackageVersionPolicy.IsInstalledVersionSatisfied(requirement, installedVersion);
                ArchiveMissing = hasInstalledSnapshot && !IsSatisfied && requirement.RequiresLocalArchive && !archiveExists(
                    requirement.LocalArchiveFullPath);
            }
        }

        internal sealed class RegistryState
        {
            public UnityArchitectScopedRegistryRequirement Requirement { get; }
            public UnityArchitectScopedRegistryStatus Status { get; }

            internal RegistryState(UnityArchitectScopedRegistryRequirement requirement, UnityArchitectScopedRegistryStatus status)
            {
                Requirement = requirement;
                Status = status;
            }
        }
    }
}
