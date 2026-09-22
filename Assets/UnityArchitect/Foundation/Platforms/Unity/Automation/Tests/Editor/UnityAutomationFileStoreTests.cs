using System;
using System.IO;
using NUnit.Framework;

namespace UnityArchitect.Platforms.Unity.Automation.Editor.Tests
{
    public sealed class UnityAutomationFileStoreTests
    {
        private string _temporaryDirectory;
        private UnityAutomationFileStore _store;

        [SetUp]
        public void SetUp()
        {
            _temporaryDirectory = Path.Combine(
                Path.GetTempPath(),
                "UnityArchitectAutomationTests",
                Guid.NewGuid().ToString("N"));
            _store = new UnityAutomationFileStore(_temporaryDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_temporaryDirectory))
            {
                Directory.Delete(_temporaryDirectory, true);
            }
        }

        [Test]
        public void WriteActive_WhenReadBack_PreservesRequestIdentity()
        {
            UnityAutomationProtocol.ActiveState active =
                CreateActive("0123456789abcdef0123456789abcdef");

            _store.WriteActive(active);
            bool passed = _store.TryReadActive(
                out UnityAutomationProtocol.ActiveState restored,
                out string reason);

            Assert.That(passed, Is.True, reason);
            Assert.That(
                restored.Request.Token,
                Is.EqualTo(active.Request.Token));
            Assert.That(
                restored.Request.SourceHash,
                Is.EqualTo(active.Request.SourceHash));
        }

        [Test]
        public void WriteActive_WhenTestReloads_PreservesDiscoveryAndRunIdentity()
        {
            UnityAutomationProtocol.ActiveState active =
                CreateActive("0123456789abcdef0123456789abcdef");
            active.MarkTesting("run-before-reload");
            active.SetTestDiscovery(4, new[] { "Missing.Tests" });
            _store.WriteActive(active);

            UnityAutomationFileStore restoredStore = new UnityAutomationFileStore(_temporaryDirectory);
            Assert.That(restoredStore.TryReadActive(out UnityAutomationProtocol.ActiveState restored, out _), Is.True);
            Assert.That(restored.Stage, Is.EqualTo(UnityAutomationProtocol.TestingStage));
            Assert.That(restored.TestRunId, Is.EqualTo("run-before-reload"));
            Assert.That(restored.HasTestDiscovery, Is.True);
            Assert.That(restored.DiscoveredTestCount, Is.EqualTo(4));
            Assert.That(restored.MissingTestAssemblies, Is.EqualTo(new[] { "Missing.Tests" }));
        }

        [Test]
        public void WriteActive_WhenDiscoveryHasNotRun_DoesNotInventDiscovery()
        {
            UnityAutomationProtocol.ActiveState active =
                CreateActive("0123456789abcdef0123456789abcdef");
            active.MarkTesting("pending-run");
            _store.WriteActive(active);

            Assert.That(_store.TryReadActive(out UnityAutomationProtocol.ActiveState restored, out _), Is.True);
            Assert.That(restored.HasTestDiscovery, Is.False);
            Assert.That(restored.DiscoveredTestCount, Is.Zero);
        }

        [Test]
        public void DeleteActiveIfToken_WhenTokenDoesNotMatch_PreservesFile()
        {
            _store.WriteActive(
                CreateActive("0123456789abcdef0123456789abcdef"));

            _store.DeleteActiveIfToken(
                "fedcba9876543210fedcba9876543210");

            Assert.That(_store.HasActive, Is.True);
        }

        [Test]
        public void DeleteActiveIfToken_WhenTokenMatches_RemovesFile()
        {
            const string token =
                "0123456789abcdef0123456789abcdef";
            _store.WriteActive(CreateActive(token));

            _store.DeleteActiveIfToken(token);

            Assert.That(_store.HasActive, Is.False);
        }

        [Test]
        public void WriteResult_WhenWritten_UsesTerminalIdentity()
        {
            UnityAutomationProtocol.ActiveState active =
                CreateActive("0123456789abcdef0123456789abcdef");
            UnityAutomationProtocol.Result result =
                new UnityAutomationProtocol.Result(
                    active,
                    UnityAutomationProtocol.PassedStatus,
                    "Passed.",
                    UnityAutomationProtocol.UtcTimestamp(DateTime.UtcNow),
                    new[] { "Tests" });

            _store.WriteResult(result);
            string json = File.ReadAllText(_store.ResultPath);

            Assert.That(json, Does.Contain("\"schemaVersion\": 1"));
            Assert.That(json, Does.Contain(active.Request.Token));
            Assert.That(json, Does.Contain(active.Request.SourceHash));
            Assert.That(
                json,
                Does.Contain(UnityAutomationProtocol.PassedStatus));
        }

        private static UnityAutomationProtocol.ActiveState CreateActive(
            string token)
        {
            UnityAutomationProtocol.SourceEntry[] entries =
            {
                new UnityAutomationProtocol.SourceEntry(
                    "Assets/Example.cs",
                    false,
                    string.Empty)
            };
            UnityAutomationProtocol.Request request =
                new UnityAutomationProtocol.Request(
                    token,
                    UnityAutomationProtocol.CompileOperation,
                    UnityAutomationSourceSnapshot.ComputeAggregateHash(
                        entries),
                    entries,
                    new[] { "Tests" },
                    null,
                    Array.Empty<string>(),
                    60,
                    UnityAutomationProtocol.UtcTimestamp(DateTime.UtcNow));
            return new UnityAutomationProtocol.ActiveState(
                request,
                UnityAutomationProtocol.UtcTimestamp(DateTime.UtcNow));
        }
    }
}
