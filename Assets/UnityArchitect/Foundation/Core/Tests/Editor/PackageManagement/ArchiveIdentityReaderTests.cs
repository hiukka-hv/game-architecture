using NUnit.Framework;
using static UnityArchitect.Editor.PackageManagement.Tests.PackageTestFixture;

namespace UnityArchitect.Editor.PackageManagement.Tests
{
    public sealed class ArchiveIdentityReaderTests
    {
        private const string ValidManifest = "{\"name\":\"com.example.fixture\",\"version\":\"2.0.0\"}";

        [TestCase(false)]
        [TestCase(true)]
        public void Archive_ReadsIdentityWithOrWithoutPrecedingEntry(bool includePrecedingEntry)
        {
            using var files = new PackageFileFixture();
            string path = files.Archive("fixture.tgz", ValidManifest, includePrecedingEntry);
            Assert.That(
                UnityArchitectArchiveIdentityReader.TryReadPackageIdentity(path, out string name, out string version, out string error),
                Is.True,
                error);
            Assert.That(name, Is.EqualTo(PackageName));
            Assert.That(version, Is.EqualTo(RecommendedVersion));
        }

        [Test]
        public void MissingPackageManifest_IsRejected()
        {
            using var files = new PackageFileFixture();
            AssertRejected(files.Archive("fixture.tgz", ValidManifest, entryName: "package/other.json"));
        }

        [TestCase("{\"name\":\"com.example.fixture\"}")]
        [TestCase("{\"version\":\"2.0.0\"}")]
        [TestCase("{}")]
        public void IncompleteIdentity_IsRejected(string manifest)
        {
            using var files = new PackageFileFixture();
            AssertRejected(files.Archive("fixture.tgz", manifest));
        }

        [Test]
        public void InvalidGzip_IsRejected()
        {
            using var files = new PackageFileFixture();
            AssertRejected(files.WriteText("fixture.tgz", "not a gzip archive"));
        }

        [Test]
        public void TruncatedTar_IsRejected()
        {
            using var files = new PackageFileFixture();
            AssertRejected(files.TruncatedTar("fixture.tgz"));
        }

        [Test]
        public void OversizedManifest_IsRejected()
        {
            using var files = new PackageFileFixture();
            AssertRejected(files.Archive("fixture.tgz", new string(' ', 1024 * 1024 + 1)));
        }

        private static void AssertRejected(string path)
        {
            Assert.That(
                UnityArchitectArchiveIdentityReader.TryReadPackageIdentity(path, out string name, out string version, out string error),
                Is.False);
            Assert.That(name, Is.Empty);
            Assert.That(version, Is.Empty);
            Assert.That(error, Is.Not.Empty);
        }
    }
}
