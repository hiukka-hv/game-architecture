using System;
using System.Collections.Generic;
using NUnit.Framework;
using static UnityArchitect.Editor.PackageManagement.Tests.PackageTestFixture;

namespace UnityArchitect.Editor.PackageManagement.Tests
{
    public sealed class PackageVersionPolicyTests
    {
        [TestCase("1.9.0", false)]
        [TestCase("2.0.0", true)]
        [TestCase("2.1.0", true)]
        [TestCase("2.1.0-preview.1", false)]
        [TestCase(null, false)]
        public void Registry_RequiresRecommendedOrNewerStableVersion(string installed, bool expected)
        {
            Assert.That(
                UnityArchitectPackageVersionPolicy.IsInstalledVersionSatisfied(Requirement(Package()), installed),
                Is.EqualTo(expected));
        }

        [TestCase("https://example.invalid/sdk.git", "2.1.0", true)]
        [TestCase("https://example.invalid/sdk.git", "1.0.0", false)]
        [TestCase("https://example.invalid/sdk.git#v2", "2.0.0", true)]
        [TestCase("https://example.invalid/sdk.git#v2", "2.1.0", false)]
        public void Git_UsesExistingVersionContract(string identifier, string installed, bool expected)
        {
            var requirement = Requirement(Package(source: "Git", identifier: identifier));
            Assert.That(UnityArchitectPackageVersionPolicy.IsInstalledVersionSatisfied(requirement, installed), Is.EqualTo(expected));
        }

        [TestCase("1.0.0", true)]
        [TestCase("3.0.0", true)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void LocalArchive_IsPresenceManaged(string installed, bool expected)
        {
            var requirement = Requirement(Package(source: "LocalArchive", identifier: "file:fixture.tgz", archivePath: "fixture.tgz"));
            Assert.That(UnityArchitectPackageVersionPolicy.IsInstalledVersionSatisfied(requirement, installed), Is.EqualTo(expected));
        }

        [Test]
        public void DifferentSources_ConflictEvenWithSameIdentifier()
        {
            var modules = new List<UnityArchitectModulePackages>
            {
                Module("registry", Package()),
                Module("git", Package(source: "Git"))
            };
            var issues = new List<string>();
            UnityArchitectPackageVersionPolicy.ValidateCompatibility(modules, issues);
            Assert.That(issues, Is.Not.Empty);
            Assert.That(UnityArchitectPackageVersionPolicy.HasConflict(modules, modules[0].Requirements[0]), Is.True);
        }

        [Test]
        public void DifferentArchiveDestinations_Conflict()
        {
            var left = Requirement(Package(source: "LocalArchive", identifier: "file:fixture.tgz", archivePath: "a/fixture.tgz"));
            var right = Requirement(Package(source: "LocalArchive", identifier: "file:fixture.tgz", archivePath: "b/fixture.tgz"));
            Assert.That(UnityArchitectPackageVersionPolicy.HasSameRecommendation(left, right), Is.False);
        }

        [Test]
        public void SharedCanonicalRegistry_ResolvesHigherVersionForEveryOwner()
        {
            var modules = new List<UnityArchitectModulePackages> { Module("a", Package("1.0.0")), Module("b", Package()) };
            UnityArchitectPackageVersionPolicy.ResolveSharedVersions(modules);
            foreach (var module in modules)
            {
                Assert.That(module.Requirements[0].Version, Is.EqualTo(RecommendedVersion));
                Assert.That(module.Requirements[0].InstallIdentifier, Is.EqualTo(PackageName + "@" + RecommendedVersion));
            }

            var issues = new List<string>();
            UnityArchitectPackageVersionPolicy.ValidateCompatibility(modules, issues);
            Assert.That(issues, Is.Empty);
        }

        [Test]
        public void SharedUnpinnedGit_ResolvesHigherVersionWithoutChangingUrl()
        {
            const string url = "https://example.invalid/sdk.git";
            var modules = new List<UnityArchitectModulePackages>
            {
                Module("a", Package("1.0.0", "Git", url)),
                Module("b", Package(RecommendedVersion, "Git", url))
            };
            UnityArchitectPackageVersionPolicy.ResolveSharedVersions(modules);
            foreach (var module in modules)
            {
                Assert.That(module.Requirements[0].Version, Is.EqualTo(RecommendedVersion));
                Assert.That(module.Requirements[0].InstallIdentifier, Is.EqualTo(url));
            }
        }

        [Test]
        public void CompatibilityGroup_MixedVersionsAreRejected()
        {
            var modules = new List<UnityArchitectModulePackages>
            {
                Module("a", Package("1.0.0", name: "com.example.a", group: "sdk")),
                Module("b", Package(name: "com.example.b", group: "sdk"))
            };
            var issues = new List<string>();
            UnityArchitectPackageVersionPolicy.ValidateCompatibility(modules, issues);
            Assert.That(issues, Has.Count.EqualTo(1));
            StringAssert.Contains("Compatibility group", issues[0]);
        }

        [TestCase("999")]
        [TestCase("Unknown")]
        public void UnsupportedSource_IsRejected(string source)
        {
            Assert.Throws<InvalidOperationException>(() => Requirement(Package(source: source)));
        }
    }
}
