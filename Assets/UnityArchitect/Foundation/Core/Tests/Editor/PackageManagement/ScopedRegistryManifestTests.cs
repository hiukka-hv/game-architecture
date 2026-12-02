using System;
using System.IO;
using UnityEngine;
using NUnit.Framework;
using static UnityArchitect.Editor.PackageManagement.Tests.PackageTestFixture;

namespace UnityArchitect.Editor.PackageManagement.Tests
{
    public sealed class ScopedRegistryManifestTests
    {
        private const string RegistryName = "Fixture Registry";
        private const string RegistryUrl = "https://registry.example.invalid";
        private const string Scope = "com.example";
        private const string EmptyManifest = "{\"dependencies\":{\"com.other.package\":\"1.0.0\"}}";

        private static UnityArchitectScopedRegistryRequirement Requirement()
        {
            return new UnityArchitectScopedRegistryRequirement(new ScopedRegistryRequirementDto
            {
                name = RegistryName,
                url = RegistryUrl,
                scopes = new[] { Scope }
            }, ManifestPath);
        }

        private static string Entry(string name, string url, params string[] scopes)
        {
            return JsonUtility.ToJson(new RegistryDto { name = name, url = url, scopes = scopes });
        }

        private static string Manifest(params string[] registries)
        {
            return "{\"dependencies\":{\"com.other.package\":\"1.0.0\"},\"scopedRegistries\":[" + string.Join(",", registries) + "]}";
        }

        [Test]
        public void ReadyRegistry_DoesNotWriteManifest()
        {
            using var files = new PackageFileFixture();
            string path = files.WriteText("manifest.json", Manifest(Entry(RegistryName, RegistryUrl, Scope)));
            byte[] original = File.ReadAllBytes(path);
            var requirement = Requirement();
            Assert.That(UnityArchitectScopedRegistryManifest.Inspect(path, requirement).IsReady, Is.True);
            byte[] reviewed = Review(path, requirement, out string confirmation);
            Assert.That(confirmation, Is.Empty);
            Assert.That(
                UnityArchitectScopedRegistryManifest.TryEnsure(path, new[] { requirement }, reviewed, out bool changed, out string error),
                Is.True,
                error);
            Assert.That(changed, Is.False);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
        }

        [Test]
        public void MissingRegistry_IsAddedWithoutLosingDependencies()
        {
            using var files = new PackageFileFixture();
            string path = files.WriteText("manifest.json", EmptyManifest);
            var requirement = Requirement();
            Assert.That(
                UnityArchitectScopedRegistryManifest.Inspect(path, requirement).State,
                Is.EqualTo(UnityArchitectScopedRegistryState.Missing));
            byte[] reviewed = Review(path, requirement, out string confirmation);
            StringAssert.Contains(RegistryUrl, confirmation);
            Commit(path, requirement, reviewed);
            string manifest = File.ReadAllText(path);
            StringAssert.IsMatch(@"""com\.other\.package""\s*:\s*""1\.0\.0""", manifest);
            Assert.That(UnityArchitectScopedRegistryManifest.Inspect(path, requirement).IsReady, Is.True);
            Assert.That(Directory.GetFiles(files.Root).Length, Is.EqualTo(1));
        }

        [Test]
        public void MissingScope_MergesIntoExistingUrlAndPreservesOtherRegistry()
        {
            using var files = new PackageFileFixture();
            string path = files.WriteText("manifest.json", Manifest(
                Entry("Existing Name", RegistryUrl + "/", "com.other.scope"),
                Entry("Other Registry", "https://other.example.invalid", "com.other")));
            var requirement = Requirement();
            Assert.That(
                UnityArchitectScopedRegistryManifest.Inspect(path, requirement).State,
                Is.EqualTo(UnityArchitectScopedRegistryState.MissingScopes));
            Commit(path, requirement, Review(path, requirement, out _));
            RegistryDto[] registries = JsonUtility.FromJson<ManifestDto>(File.ReadAllText(path)).scopedRegistries;
            Assert.That(registries.Length, Is.EqualTo(2));
            Assert.That(registries[0].name, Is.EqualTo("Existing Name"));
            Assert.That(registries[0].scopes, Is.EquivalentTo(new[] { "com.other.scope", Scope }));
            Assert.That(registries[1].scopes, Is.EqualTo(new[] { "com.other" }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ConflictingRegistry_IsRejectedEvenAfterMatchingEntry(bool duplicateUrl)
        {
            using var files = new PackageFileFixture();
            string conflict = duplicateUrl
                ? Entry("Other Name", RegistryUrl, Scope)
                : Entry(RegistryName, "https://other.example.invalid", Scope);
            string path = files.WriteText("manifest.json", Manifest(Entry(RegistryName, RegistryUrl, Scope), conflict));
            var requirement = Requirement();
            Assert.That(
                UnityArchitectScopedRegistryManifest.Inspect(path, requirement).State,
                Is.EqualTo(UnityArchitectScopedRegistryState.Conflict));
            Assert.That(
                UnityArchitectScopedRegistryManifest.TryBuildConfirmation(path, new[] { requirement }, out _, out _, out string error),
                Is.False);
            Assert.That(error, Is.Not.Empty);
        }

        [TestCase("not json")]
        [TestCase("{\"scopedRegistries\":{}}")]
        [TestCase("{\"scopedRegistries\":[{\"name\":\"fixture\",\"url\":\"https://registry.example.invalid\",\"scopes\":[42]}]}")]
        public void MalformedManifest_IsRejected(string json)
        {
            using var files = new PackageFileFixture();
            string path = files.WriteText("manifest.json", json);
            Assert.That(
                UnityArchitectScopedRegistryManifest.Inspect(path, Requirement()).State,
                Is.EqualTo(UnityArchitectScopedRegistryState.InvalidManifest));
        }

        [Test]
        public void ManifestChangedAfterReview_IsNotOverwritten()
        {
            using var files = new PackageFileFixture();
            string path = files.WriteText("manifest.json", EmptyManifest);
            var requirement = Requirement();
            byte[] reviewed = Review(path, requirement, out _);
            const string edited = "{\"dependencies\":{\"com.other.package\":\"9.0.0\"}}";
            files.WriteText("manifest.json", edited);
            Assert.That(
                UnityArchitectScopedRegistryManifest.TryEnsure(path, new[] { requirement }, reviewed, out bool changed, out string error),
                Is.False);
            Assert.That(changed, Is.False);
            StringAssert.Contains("changed since review", error);
            Assert.That(File.ReadAllText(path), Is.EqualTo(edited));
        }

        [Serializable]
        private sealed class ManifestDto
        {
            public RegistryDto[] scopedRegistries = Array.Empty<RegistryDto>();
        }

        [Serializable]
        private sealed class RegistryDto
        {
            public string name = string.Empty;
            public string url = string.Empty;
            public string[] scopes = Array.Empty<string>();
        }

        private static byte[] Review(string path, UnityArchitectScopedRegistryRequirement requirement, out string confirmation)
        {
            Assert.That(
                UnityArchitectScopedRegistryManifest.TryBuildConfirmation(
                    path,
                    new[] { requirement },
                    out confirmation,
                    out byte[] bytes,
                    out string error),
                Is.True,
                error);
            return bytes;
        }

        private static void Commit(string path, UnityArchitectScopedRegistryRequirement requirement, byte[] reviewed)
        {
            Assert.That(
                UnityArchitectScopedRegistryManifest.TryEnsure(path, new[] { requirement }, reviewed, out bool changed, out string error),
                Is.True,
                error);
            Assert.That(changed, Is.True);
        }
    }
}
