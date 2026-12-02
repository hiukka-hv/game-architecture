using System;
using System.Collections.Generic;
using NUnit.Framework;
using static UnityArchitect.Editor.PackageManagement.Tests.PackageTestFixture;

namespace UnityArchitect.Editor.PackageManagement.Tests
{
    public sealed class PackageInstallationQueueTests
    {
        private static UnityArchitectModulePackages[] Catalog()
        {
            return new[] { Module("fixture", Package()) };
        }

        private static UnityArchitectQueuedPackage Entry(string displayName = null)
        {
            return QueueEntry(Requirement(Package()), displayName);
        }

        private static string SerializeEntry()
        {
            return UnityArchitectPackageInstallationQueue.Serialize(new[] { Entry() });
        }

        [Test]
        public void JsonRoundTrip_PreservesFieldsIncludingSeparators()
        {
            var entry = Entry("SDK\tfixture\n\"quoted\"");
            var restored = UnityArchitectPackageInstallationQueue.Deserialize(
                UnityArchitectPackageInstallationQueue.Serialize(new[] { entry }), Catalog(), Array.Empty<string>());
            Assert.That(restored, Has.Count.EqualTo(1));
            Assert.That(restored[0].Name, Is.EqualTo(entry.Name));
            Assert.That(restored[0].DisplayName, Is.EqualTo(entry.DisplayName));
            Assert.That(restored[0].Version, Is.EqualTo(entry.Version));
            Assert.That(restored[0].Identifier, Is.EqualTo(entry.Identifier));
            Assert.That(restored[0].Source, Is.EqualTo(entry.Source));
        }

        [Test]
        public void LegacyRecord_ResolvesSourceFromCatalogAndMigratesToJson()
        {
            var entry = Entry();
            string legacy = string.Join("\t", entry.Name, entry.DisplayName, entry.Version, entry.Identifier);
            var restored = UnityArchitectPackageInstallationQueue.Deserialize(legacy, Catalog(), Array.Empty<string>());
            Assert.That(restored, Has.Count.EqualTo(1));
            Assert.That(restored[0].Source, Is.EqualTo(entry.Source));
            StringAssert.Contains("\"schemaVersion\":1", UnityArchitectPackageInstallationQueue.Serialize(restored));
        }

        [Test]
        public void UnsupportedSchema_IsRejected()
        {
            string serialized = SerializeEntry().Replace("\"schemaVersion\":1", "\"schemaVersion\":999");
            Assert.That(serialized, Is.Not.EqualTo(SerializeEntry()));
            Assert.Throws<InvalidOperationException>(
                () => UnityArchitectPackageInstallationQueue.Deserialize(serialized, Catalog(), Array.Empty<string>()));
        }

        [TestCase("Unknown")]
        [TestCase("999")]
        [TestCase("0")]
        public void InvalidSerializedSource_IsRejected(string source)
        {
            string serialized = SerializeEntry().Replace("\"source\":\"Registry\"", "\"source\":\"" + source + "\"");
            Assert.That(serialized, Is.Not.EqualTo(SerializeEntry()));
            Assert.Throws<InvalidOperationException>(
                () => UnityArchitectPackageInstallationQueue.Deserialize(serialized, Catalog(), Array.Empty<string>()));
        }

        [Test]
        public void DuplicatePackageNames_AreRejectedOnWriteAndRead()
        {
            var entry = Entry();
            Assert.Throws<InvalidOperationException>(() => UnityArchitectPackageInstallationQueue.Serialize(new[] { entry, entry }));
            string legacy = string.Join("\t", entry.Name, entry.DisplayName, entry.Version, entry.Identifier);
            Assert.Throws<InvalidOperationException>(
                () => UnityArchitectPackageInstallationQueue.Deserialize(legacy + "\n" + legacy, Catalog(), Array.Empty<string>()));
        }

        [Test]
        public void RemovedRequirement_IsRejected()
        {
            Assert.Throws<InvalidOperationException>(() => UnityArchitectPackageInstallationQueue.Deserialize(
                SerializeEntry(), Array.Empty<UnityArchitectModulePackages>(), Array.Empty<string>()));
        }

        [TestCase("3.0.0", "Registry", "com.example.fixture@3.0.0")]
        [TestCase(RecommendedVersion, "Git", "com.example.fixture@2.0.0")]
        [TestCase(RecommendedVersion, "Registry", "com.example.fixture@other")]
        public void ChangedRecommendation_IsRejected(string version, string source, string identifier)
        {
            var modules = new[] { Module("fixture", Package(version, source, identifier)) };
            Assert.Throws<InvalidOperationException>(
                () => UnityArchitectPackageInstallationQueue.Deserialize(SerializeEntry(), modules, Array.Empty<string>()));
        }

        [Test]
        public void CatalogConflict_IsRejected()
        {
            Assert.Throws<InvalidOperationException>(() => UnityArchitectPackageInstallationQueue.Deserialize(
                SerializeEntry(), Catalog(), new[] { "Fixture conflict" }));
        }

        [Test]
        public void AmbiguousLegacySource_IsRejected()
        {
            var entry = Entry();
            string legacy = string.Join("\t", entry.Name, entry.DisplayName, entry.Version, entry.Identifier);
            var modules = new[] { Module("a", Package()), Module("b", Package(source: "Git")) };
            Assert.Throws<InvalidOperationException>(
                () => UnityArchitectPackageInstallationQueue.Deserialize(legacy, modules, Array.Empty<string>()));
        }

        [Test]
        public void MalformedLegacyRecord_IsRejected()
        {
            Assert.Throws<InvalidOperationException>(
                () => UnityArchitectPackageInstallationQueue.Deserialize("invalid", Catalog(), Array.Empty<string>()));
        }

        [Test]
        public void EmptyQueue_RestoresAsEmpty()
        {
            Assert.That(UnityArchitectPackageInstallationQueue.Deserialize("", Catalog(), Array.Empty<string>()), Is.Empty);
        }
    }
}
