using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityArchitect.Editor.AgentInstructions;

namespace UnityArchitect.Core.Tests
{
    /// <summary>
    /// File-level contract of the consumer AGENTS.md synchronization: local edits
    /// are never lost silently, and CLAUDE.md is created only when missing.
    /// </summary>
    public sealed class AgentInstructionsSynchronizationTests
    {
        private static readonly DateTime Now =
            new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);

        private string _root;
        private string _state;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(
                Path.GetTempPath(),
                "UnityArchitectAgentSync_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            _state = Path.Combine(_root, "Library", "state.sha256");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, true);
            }
        }

        [Test]
        public void Synchronize_WhenFilesAreMissing_CreatesManagedCopyAndHostEntry()
        {
            var outcome = Sync("managed v1");

            Assert.That(outcome.Result, Is.EqualTo(UnityArchitectAgentInstructionsInstaller.SynchronizationResult.Changed));
            Assert.That(outcome.BackupPath, Is.Null);
            Assert.That(outcome.CreatedHostEntry, Is.True);
            Assert.That(Read("AGENTS.md"), Is.EqualTo("managed v1"));
            StringAssert.Contains("@AGENTS.md", Read("CLAUDE.md"));
        }

        [Test]
        public void Synchronize_WhenManagedCopyIsUnmodified_ReplacesWithoutBackup()
        {
            Sync("managed v1");

            var outcome = Sync("managed v2");

            Assert.That(outcome.BackupPath, Is.Null);
            Assert.That(Read("AGENTS.md"), Is.EqualTo("managed v2"));
            Assert.That(BackupFiles(), Is.Empty);
        }

        [Test]
        public void Synchronize_WhenLocalEditsRepeat_BacksUpEveryEditedVersion()
        {
            Write("AGENTS.md", "original project rules");
            var first = Sync("managed v1");

            Write("AGENTS.md", "edited after first sync");
            var second = Sync("managed v1");

            Assert.That(Path.GetFileName(first.BackupPath), Is.EqualTo("AGENTS.md.pre-unityarchitect"));
            Assert.That(Read("AGENTS.md.pre-unityarchitect"), Is.EqualTo("original project rules"));
            Assert.That(Path.GetFileName(second.BackupPath), Is.EqualTo("AGENTS.md.20261128120000.bak"));
            Assert.That(File.ReadAllText(second.BackupPath), Is.EqualTo("edited after first sync"));
            Assert.That(Read("AGENTS.md"), Is.EqualTo("managed v1"));
        }

        [Test]
        public void Synchronize_WhenHostEntryExists_NeverOverwritesIt()
        {
            Write("CLAUDE.md", "my own entry");

            var outcome = Sync("managed v1");

            Assert.That(outcome.CreatedHostEntry, Is.False);
            Assert.That(Read("CLAUDE.md"), Is.EqualTo("my own entry"));
        }

        private UnityArchitectAgentInstructionsInstaller.SynchronizationOutcome Sync(string managed)
        {
            return UnityArchitectAgentInstructionsInstaller.SynchronizeFiles(
                Encoding.UTF8.GetBytes(managed),
                _root,
                _state,
                Now);
        }

        // Directory.GetFiles("AGENTS.md.*") also matches AGENTS.md on Mono, so
        // filter by exact prefix.
        private string[] BackupFiles()
        {
            return Array.FindAll(
                Directory.GetFiles(_root),
                path => Path.GetFileName(path).StartsWith(
                    "AGENTS.md.",
                    StringComparison.Ordinal));
        }

        private void Write(string name, string content)
        {
            File.WriteAllText(Path.Combine(_root, name), content);
        }

        private string Read(string name)
        {
            return File.ReadAllText(Path.Combine(_root, name));
        }
    }
}
