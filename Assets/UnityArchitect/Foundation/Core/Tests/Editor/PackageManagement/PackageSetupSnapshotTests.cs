using System;
using System.Collections.Generic;
using NUnit.Framework;
using static UnityArchitect.Editor.PackageManagement.Tests.PackageTestFixture;

namespace UnityArchitect.Editor.PackageManagement.Tests
{
    public sealed class PackageSetupSnapshotTests
    {
        private static UnityArchitectPackageSetupSnapshot Capture(IReadOnlyList<UnityArchitectModulePackages> modules,
            bool hasInstalledSnapshot = true, Func<string, string> installedVersion = null, Func<string, bool> archiveExists = null,
            Func<UnityArchitectScopedRegistryRequirement, UnityArchitectScopedRegistryStatus> inspectRegistry = null,
            IReadOnlyList<string> issues = null, Func<string, string> latestVersion = null)
        {
            return UnityArchitectPackageSetupSnapshot.Capture(modules, issues ?? Array.Empty<string>(), hasInstalledSnapshot,
                installedVersion ?? (_ => null), latestVersion ?? (_ => null), archiveExists ?? (_ => false),
                inspectRegistry ?? (_ => new UnityArchitectScopedRegistryStatus(UnityArchitectScopedRegistryState.Ready, string.Empty)));
        }

        private static PackageRequirementDto LocalArchive(string name = PackageName)
        {
            return Package(source: "LocalArchive", identifier: "file:fixture.tgz", name: name, archivePath: "fixture.tgz");
        }

        private static UnityArchitectModulePackages ModuleWithRegistry()
        {
            return new UnityArchitectModulePackages(new PackageRequirementsManifestDto
            {
                schemaVersion = 2,
                moduleId = "registry-fixture",
                displayName = "Registry fixture",
                packages = new[] { Package() },
                scopedRegistries = new[]
                {
                    new ScopedRegistryRequirementDto
                    {
                        name = "Fixture Registry",
                        url = "https://registry.example.invalid",
                        scopes = new[] { "com.example" }
                    }
                }
            }, ManifestPath);
        }

        [Test]
        public void UnknownInstalledSnapshot_DoesNotReadInstalledVersionOrArchive()
        {
            var snapshot = Capture(new[] { Module("fixture", LocalArchive()) }, hasInstalledSnapshot: false,
                installedVersion: _ => throw new InvalidOperationException("Installed state must not be queried."),
                archiveExists: _ => throw new InvalidOperationException("Archive state must not be queried."));
            var module = snapshot.Modules[0];
            Assert.That(snapshot.HasInstalledSnapshot, Is.False);
            Assert.That(module.IsReady, Is.False);
            Assert.That(module.Requirements[0].HasInstalledSnapshot, Is.False);
            Assert.That(module.Requirements[0].InstalledVersion, Is.Null);
            Assert.That(module.Requirements[0].IsSatisfied, Is.False);
            Assert.That(snapshot.HasMissingArchives, Is.False);
        }

        [Test]
        public void SatisfiedPackage_IsReadyAndPreservesVersionInformation()
        {
            var snapshot = Capture(new[] { Module("fixture", Package()) }, installedVersion: _ => RecommendedVersion,
                latestVersion: _ => "3.0.0");
            var state = snapshot.Modules[0].Requirements[0];
            Assert.That(state.IsSatisfied, Is.True);
            Assert.That(state.InstalledVersion, Is.EqualTo(RecommendedVersion));
            Assert.That(state.LatestVersion, Is.EqualTo("3.0.0"));
            Assert.That(snapshot.Modules[0].IsReady, Is.True);
        }

        [Test]
        public void UninstalledPackage_IsNotReady()
        {
            var snapshot = Capture(new[] { Module("fixture", Package()) });
            Assert.That(snapshot.Modules[0].Requirements[0].IsSatisfied, Is.False);
            Assert.That(snapshot.Modules[0].IsReady, Is.False);
        }

        [Test]
        public void LowerInstalledVersion_IsNotSatisfied()
        {
            var snapshot = Capture(new[] { Module("fixture", Package()) }, installedVersion: _ => "1.0.0");
            Assert.That(snapshot.Modules[0].Requirements[0].IsSatisfied, Is.False);
            Assert.That(snapshot.Modules[0].IsReady, Is.False);
        }

        [Test]
        public void MissingLocalArchive_IsReportedAcrossSnapshot()
        {
            var snapshot = Capture(new[] { Module("fixture", LocalArchive()) });
            Assert.That(snapshot.Modules[0].Requirements[0].ArchiveMissing, Is.True);
            Assert.That(snapshot.Modules[0].HasMissingArchives, Is.True);
            Assert.That(snapshot.HasMissingArchives, Is.True);
            Assert.That(snapshot.Modules[0].IsReady, Is.False);
        }

        [Test]
        public void InstalledLocalArchive_DoesNotRequireSourceFile()
        {
            var snapshot = Capture(new[] { Module("fixture", LocalArchive()) }, installedVersion: _ => "1.0.0",
                archiveExists: _ => throw new InvalidOperationException("Installed archive must not require source file."));
            Assert.That(snapshot.Modules[0].Requirements[0].IsSatisfied, Is.True);
            Assert.That(snapshot.HasMissingArchives, Is.False);
            Assert.That(snapshot.Modules[0].IsReady, Is.True);
        }

        [Test]
        public void ConflictingPackageRecommendations_PreventReadiness()
        {
            var snapshot = Capture(new[] { Module("a", Package()), Module("b", Package(source: "Git")) },
                installedVersion: _ => RecommendedVersion);
            Assert.That(snapshot.Modules[0].Requirements[0].HasConflict, Is.True);
            Assert.That(snapshot.Modules[1].HasConflict, Is.True);
            Assert.That(snapshot.Modules[0].IsReady, Is.False);
            Assert.That(snapshot.Modules[1].IsReady, Is.False);
        }

        [Test]
        public void RepairableRegistry_PreventsReadinessWithoutConflict()
        {
            var snapshot = Capture(new[] { ModuleWithRegistry() }, installedVersion: _ => RecommendedVersion,
                inspectRegistry: _ => new UnityArchitectScopedRegistryStatus(
                    UnityArchitectScopedRegistryState.MissingScopes,
                    "Missing scope"));
            var module = snapshot.Modules[0];
            Assert.That(module.Registries[0].Status.CanRepair, Is.True);
            Assert.That(module.AreRegistriesReady, Is.False);
            Assert.That(module.HasConflict, Is.False);
            Assert.That(module.IsReady, Is.False);
        }

        [Test]
        public void RegistryConflict_IsPropagatedToModule()
        {
            var snapshot = Capture(new[] { ModuleWithRegistry() }, installedVersion: _ => RecommendedVersion,
                inspectRegistry: _ => new UnityArchitectScopedRegistryStatus(UnityArchitectScopedRegistryState.Conflict, "Conflict"));
            Assert.That(snapshot.AreRegistriesReady, Is.False);
            Assert.That(snapshot.Modules[0].HasConflict, Is.True);
            Assert.That(snapshot.Modules[0].IsReady, Is.False);
        }

        [Test]
        public void MultipleRequirements_ModuleIsReadyOnlyWhenAllSatisfied()
        {
            var modules = new[] { Module("fixture", Package(), Package(name: "com.example.second")) };
            var incomplete = Capture(modules, installedVersion: name => name == PackageName ? RecommendedVersion : null);
            Assert.That(incomplete.Modules[0].Requirements[0].IsSatisfied, Is.True);
            Assert.That(incomplete.Modules[0].Requirements[1].IsSatisfied, Is.False);
            Assert.That(incomplete.Modules[0].IsReady, Is.False);
            var complete = Capture(modules, installedVersion: _ => RecommendedVersion);
            Assert.That(complete.Modules[0].IsReady, Is.True);
        }

        [Test]
        public void MultipleModules_AggregateArchiveAndRegistryStates()
        {
            var snapshot = Capture(new[] { Module("archive", LocalArchive("com.example.archive")), ModuleWithRegistry() },
                installedVersion: name => name == PackageName ? RecommendedVersion : null,
                inspectRegistry: _ => new UnityArchitectScopedRegistryStatus(UnityArchitectScopedRegistryState.Missing, "Missing"));
            Assert.That(snapshot.Modules.Count, Is.EqualTo(2));
            Assert.That(snapshot.Modules[0].HasMissingArchives, Is.True);
            Assert.That(snapshot.Modules[1].AreRegistriesReady, Is.False);
            Assert.That(snapshot.HasMissingArchives, Is.True);
            Assert.That(snapshot.AreRegistriesReady, Is.False);
        }

        [Test]
        public void CatalogIssues_ArePreservedIndependentlyOfInputList()
        {
            var modules = new List<UnityArchitectModulePackages> { Module("fixture", Package()) };
            var issues = new List<string> { "Catalog conflict" };
            var snapshot = Capture(modules, issues: issues);
            modules.Clear();
            issues.Clear();
            Assert.That(snapshot.CatalogModules.Count, Is.EqualTo(1));
            Assert.That(snapshot.Modules.Count, Is.EqualTo(1));
            Assert.That(snapshot.Issues, Is.EqualTo(new[] { "Catalog conflict" }));
        }
    }
}
