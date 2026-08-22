using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Automation.Editor.Tests
{
    public sealed class UnityAutomationSourceSnapshotTests
    {
        [Test]
        public void ComputeAggregateHash_WhenEntriesAreUnordered_IsCanonical()
        {
            UnityAutomationProtocol.SourceEntry[] entries =
            {
                new UnityAutomationProtocol.SourceEntry(
                    "Assets/B.cs",
                    false,
                    string.Empty),
                new UnityAutomationProtocol.SourceEntry(
                    "Assets/A.cs",
                    true,
                    new string('a', 64))
            };

            string hash =
                UnityAutomationSourceSnapshot.ComputeAggregateHash(entries);

            Assert.That(
                hash,
                Is.EqualTo(
                    "843a745d669992397f89c75997a8918c0382f30683a998264faf1e65a17231d0"));
        }

        [Test]
        public void TryResolvePath_WhenPathTraversesProject_ReturnsFalse()
        {
            bool passed = UnityAutomationSourceSnapshot.TryResolvePath(
                "../Outside.cs",
                out _,
                out string reason);

            Assert.That(passed, Is.False);
            Assert.That(reason, Does.Contain("invalid segment"));
        }

        [Test]
        public void TryResolvePath_WhenPathIsDirectory_ReturnsFalse()
        {
            bool passed = UnityAutomationSourceSnapshot.TryResolvePath(
                "Assets",
                out _,
                out string reason);

            Assert.That(passed, Is.False);
            Assert.That(reason, Does.Contain("directory"));
        }

        [Test]
        public void TryVerifyCurrent_WhenFileMatches_ReturnsTrue()
        {
            const string relativePath =
                "ProjectSettings/ProjectVersion.txt";
            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            string fullPath = Path.Combine(
                projectRoot,
                relativePath.Replace(
                    '/',
                    Path.DirectorySeparatorChar));
            UnityAutomationProtocol.SourceEntry[] entries =
            {
                new UnityAutomationProtocol.SourceEntry(
                    relativePath,
                    true,
                    UnityAutomationSourceSnapshot.FileSha256(fullPath))
            };
            UnityAutomationProtocol.Request request =
                CreateRequest(entries);

            bool passed =
                UnityAutomationSourceSnapshot.TryVerifyCurrent(
                    request,
                    out string reason);

            Assert.That(passed, Is.True, reason);
        }

        [Test]
        public void TryVerifyCurrent_WhenExistenceChanged_ReturnsFalse()
        {
            UnityAutomationProtocol.SourceEntry[] entries =
            {
                new UnityAutomationProtocol.SourceEntry(
                    "ProjectSettings/ProjectVersion.txt",
                    false,
                    string.Empty)
            };
            UnityAutomationProtocol.Request request =
                CreateRequest(entries);

            bool passed =
                UnityAutomationSourceSnapshot.TryVerifyCurrent(
                    request,
                    out string reason);

            Assert.That(passed, Is.False);
            Assert.That(reason, Does.Contain("state changed"));
        }

        private static UnityAutomationProtocol.Request CreateRequest(
            UnityAutomationProtocol.SourceEntry[] entries)
        {
            return new UnityAutomationProtocol.Request(
                "0123456789abcdef0123456789abcdef",
                UnityAutomationProtocol.CompileOperation,
                UnityAutomationSourceSnapshot.ComputeAggregateHash(entries),
                entries,
                new[] { "Tests" },
                null,
                Array.Empty<string>(),
                60,
                UnityAutomationProtocol.UtcTimestamp(DateTime.UtcNow));
        }
    }
}
