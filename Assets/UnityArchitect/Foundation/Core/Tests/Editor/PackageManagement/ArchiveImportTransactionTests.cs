using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using static UnityArchitect.Editor.PackageManagement.Tests.PackageTestFixture;

namespace UnityArchitect.Editor.PackageManagement.Tests
{
    public sealed class ArchiveImportTransactionTests
    {
        private static UnityArchitectPackageRequirement LocalRequirement(PackageFileFixture files, string file, string name = PackageName)
        {
            return new UnityArchitectPackageRequirement(Package(source: "LocalArchive", identifier: "file:" + file, name: name, archivePath: file),
                ManifestPath, files.Root);
        }

        private static string Manifest(string name = PackageName, string version = RecommendedVersion)
        {
            return $"{{\"name\":\"{name}\",\"version\":\"{version}\"}}";
        }

        [Test]
        public void ValidArchive_CommitsWithoutTemporaryFiles()
        {
            using var files = new PackageFileFixture();
            var requirement = LocalRequirement(files, "destination/fixture.tgz");
            string source = files.Archive("source/fixture.tgz", Manifest());
            var sources = new Dictionary<string, string> { ["fixture.tgz"] = source };
            Assert.That(
                UnityArchitectArchiveImportTransaction.TryCopyArchives(new[] { requirement }, sources, out string error),
                Is.True,
                error);
            Assert.That(File.ReadAllBytes(requirement.LocalArchiveFullPath), Is.EqualTo(File.ReadAllBytes(source)));
            AssertNoTemporaryFiles(files);
        }

        [Test]
        public void ExistingDestination_IsPreserved()
        {
            using var files = new PackageFileFixture();
            var requirement = LocalRequirement(files, "destination/fixture.tgz");
            files.WriteText("destination/fixture.tgz", "existing");
            var sources = new Dictionary<string, string> { ["fixture.tgz"] = files.Archive("source/fixture.tgz", Manifest()) };
            Assert.That(UnityArchitectArchiveImportTransaction.TryCopyArchives(new[] { requirement }, sources, out string error), Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(File.ReadAllText(requirement.LocalArchiveFullPath), Is.EqualTo("existing"));
            AssertNoTemporaryFiles(files);
        }

        [TestCase("com.example.other", RecommendedVersion)]
        [TestCase(PackageName, "9.0.0")]
        public void WrongStagedIdentity_IsRejected(string name, string version)
        {
            using var files = new PackageFileFixture();
            var requirement = LocalRequirement(files, "destination/fixture.tgz");
            var sources = new Dictionary<string, string> { ["fixture.tgz"] = files.Archive("source/fixture.tgz", Manifest(name, version)) };
            Assert.That(UnityArchitectArchiveImportTransaction.TryCopyArchives(new[] { requirement }, sources, out string error), Is.False);
            StringAssert.Contains("no longer matches", error);
            Assert.That(File.Exists(requirement.LocalArchiveFullPath), Is.False);
            AssertNoTemporaryFiles(files);
        }

        [Test]
        public void SecondSourceMissing_RollsBackStagedFiles()
        {
            using var files = new PackageFileFixture();
            var first = LocalRequirement(files, "destination/first.tgz");
            var second = LocalRequirement(files, "destination/second.tgz", "com.example.second");
            var sources = new Dictionary<string, string>
            {
                ["first.tgz"] = files.Archive("source/first.tgz", Manifest()),
                ["second.tgz"] = files.FilePath("source/missing.tgz")
            };
            Assert.That(
                UnityArchitectArchiveImportTransaction.TryCopyArchives(new[] { first, second }, sources, out string error),
                Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(File.Exists(first.LocalArchiveFullPath), Is.False);
            Assert.That(File.Exists(second.LocalArchiveFullPath), Is.False);
            AssertNoTemporaryFiles(files);
        }

        [Test]
        public void SecondCommitBlocked_RollsBackFirstCommittedFile()
        {
            using var files = new PackageFileFixture();
            var first = LocalRequirement(files, "destination/first.tgz");
            var second = LocalRequirement(files, "destination/second.tgz", "com.example.second");
            Directory.CreateDirectory(second.LocalArchiveFullPath);
            var sources = new Dictionary<string, string>
            {
                ["first.tgz"] = files.Archive("source/first.tgz", Manifest()),
                ["second.tgz"] = files.Archive("source/second.tgz", Manifest("com.example.second"))
            };
            Assert.That(
                UnityArchitectArchiveImportTransaction.TryCopyArchives(new[] { first, second }, sources, out string error),
                Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(File.Exists(first.LocalArchiveFullPath), Is.False);
            Assert.That(Directory.Exists(second.LocalArchiveFullPath), Is.True);
            AssertNoTemporaryFiles(files);
        }

        [Test]
        public void OutsideProjectDestination_IsRejected()
        {
            using var files = new PackageFileFixture();
            Assert.Throws<System.InvalidOperationException>(() => LocalRequirement(files, "../outside.tgz"));
        }

        private static void AssertNoTemporaryFiles(PackageFileFixture files)
        {
            Assert.That(Directory.GetFiles(files.Root, "*.tmp", SearchOption.AllDirectories), Is.Empty);
        }
    }
}
