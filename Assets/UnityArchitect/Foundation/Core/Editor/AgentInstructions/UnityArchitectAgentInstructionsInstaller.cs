using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

[assembly: InternalsVisibleTo("UnityArchitect.Core.Tests")]

namespace UnityArchitect.Editor.AgentInstructions
{
    /// <summary>Keeps a consumer project's root AGENTS.md equal to the Core package's managed copy.</summary>
    /// <remarks>
    /// Runs after domain reload, package registration or the menu command. The
    /// root file is package-owned; project rules belong in nested AGENTS.md
    /// files. A root file that differs from the last synchronized copy holds
    /// local edits, so it is backed up (the first time as
    /// AGENTS.md.pre-unityarchitect, later with a timestamp) and a warning is
    /// logged before it is replaced. A root CLAUDE.md that loads AGENTS.md is
    /// created when missing and never overwritten. The last synchronized hash
    /// lives in Library, so a fresh clone treats the existing file as edited
    /// once.
    /// </remarks>
    internal static class UnityArchitectAgentInstructionsInstaller
    {
        private const string PackageName = "com.unityarchitect.core";
        private const string InstructionsFileName = "AGENTS.md";
        private const string BackupFileName = "AGENTS.md.pre-unityarchitect";
        private const string HostEntryFileName = "CLAUDE.md";
        private const string HostEntryContent =
            "# Claude Code Entry\n\n@AGENTS.md\n\n" +
            "<!-- Created by com.unityarchitect.core because the file was missing. " +
            "It is never overwritten. -->\n";
        private const int MaximumRetryAttempts = 120;

        private static int _retryAttemptsRemaining;
        private static string _retryTrigger;
        private static bool _logUnchangedOnRetry;

        [InitializeOnLoadMethod]
        private static void Initialize()
        {
            Events.registeredPackages -= HandleRegisteredPackages;
            Events.registeredPackages += HandleRegisteredPackages;

            TrySynchronize("domain reload", false, false);
        }

        [MenuItem("Tools/Unity Architect/Synchronize Agent Instructions")]
        private static void SynchronizeFromMenu()
        {
            BeginRetry("manual command", true);
        }

        private static void HandleRegisteredPackages(PackageRegistrationEventArgs eventArgs)
        {
            BeginRetry("package registration", false);
        }

        private static void BeginRetry(string trigger, bool logUnchanged)
        {
            _retryAttemptsRemaining = MaximumRetryAttempts;
            _retryTrigger = trigger;
            _logUnchangedOnRetry = logUnchanged;
            EditorApplication.update -= PollSynchronization;
            EditorApplication.update += PollSynchronization;
            PollSynchronization();
        }

        private static void PollSynchronization()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            if (TrySynchronize(
                    _retryTrigger,
                    _logUnchangedOnRetry,
                    true))
            {
                StopRetry();
                return;
            }

            _retryAttemptsRemaining--;
            if (_retryAttemptsRemaining > 0)
            {
                return;
            }

            string trigger = _retryTrigger;
            StopRetry();
            Debug.LogError(
                $"Unity Architect could not synchronize AGENTS.md after " +
                $"{MaximumRetryAttempts} Editor updates triggered by {trigger}: " +
                $"the {PackageName} package was not registered yet.");
        }

        private static void StopRetry()
        {
            EditorApplication.update -= PollSynchronization;
            _retryAttemptsRemaining = 0;
            _retryTrigger = null;
            _logUnchangedOnRetry = false;
        }

        private static bool TrySynchronize(
            string trigger,
            bool logUnchanged,
            bool retryWhenUnavailable)
        {
            try
            {
                SynchronizationResult result = Synchronize();
                if (result == SynchronizationResult.Unavailable)
                {
                    return !retryWhenUnavailable;
                }

                if (result == SynchronizationResult.Changed)
                {
                    Debug.Log(
                        $"Unity Architect synchronized the project AGENTS.md " +
                        $"instructions after {trigger}.");
                }
                else if (logUnchanged)
                {
                    Debug.Log(
                        "Unity Architect agent instructions are already synchronized.");
                }

                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"Unity Architect could not synchronize AGENTS.md after " +
                    $"{trigger}: {exception}");
                return true;
            }
        }

        internal static SynchronizationResult Synchronize()
        {
            var packageInfo = UnityEditor.PackageManager.PackageInfo.FindForPackageName(PackageName);
            if (packageInfo == null || string.IsNullOrWhiteSpace(packageInfo.resolvedPath))
            {
                return SynchronizationResult.Unavailable;
            }

            var packageInstructions = Path.Combine(packageInfo.resolvedPath, InstructionsFileName);
            if (!File.Exists(packageInstructions))
            {
                throw new FileNotFoundException(
                    $"The {PackageName} package does not contain {InstructionsFileName}.",
                    packageInstructions);
            }

            var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var stateFile = Path.Combine(
                projectRoot,
                "Library",
                "UnityArchitect",
                "AgentInstructions",
                "last-synchronized.sha256");

            SynchronizationOutcome outcome = SynchronizeFiles(
                File.ReadAllBytes(packageInstructions),
                projectRoot,
                stateFile,
                DateTime.UtcNow);

            if (outcome.BackupPath != null)
            {
                Debug.LogWarning(
                    "Unity Architect replaced local edits in AGENTS.md with the " +
                    "package's managed instructions. The previous content was saved " +
                    $"to '{Path.GetFileName(outcome.BackupPath)}'. Put project rules " +
                    "in a nested AGENTS.md closer to the code they govern.");
            }

            if (outcome.CreatedHostEntry)
            {
                Debug.Log(
                    "Unity Architect created CLAUDE.md so Claude Code loads AGENTS.md.");
            }

            return outcome.Result;
        }

        internal static SynchronizationOutcome SynchronizeFiles(
            byte[] sourceBytes,
            string projectRoot,
            string stateFile,
            DateTime utcNow)
        {
            if (sourceBytes == null)
            {
                throw new ArgumentNullException(nameof(sourceBytes));
            }

            bool createdHostEntry = EnsureHostEntry(projectRoot);
            var destination = Path.Combine(projectRoot, InstructionsFileName);
            string sourceHash = ComputeHash(sourceBytes);

            if (File.Exists(destination) && FilesEqual(destination, sourceBytes))
            {
                WriteState(stateFile, sourceHash);
                return new SynchronizationOutcome(
                    createdHostEntry
                        ? SynchronizationResult.Changed
                        : SynchronizationResult.Unchanged,
                    null,
                    createdHostEntry);
            }

            string backup = null;
            if (File.Exists(destination))
            {
                byte[] current = File.ReadAllBytes(destination);
                bool isUnmodifiedManagedCopy =
                    ReadState(stateFile) == ComputeHash(current);

                if (!isUnmodifiedManagedCopy)
                {
                    backup = WriteBackup(projectRoot, current, utcNow);
                }
            }

            var temporary = destination + ".unityarchitect.tmp";
            try
            {
                File.WriteAllBytes(temporary, sourceBytes);
                if (File.Exists(destination))
                {
                    File.Replace(temporary, destination, null);
                }
                else
                {
                    File.Move(temporary, destination);
                }
            }
            finally
            {
                if (File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }

            WriteState(stateFile, sourceHash);
            return new SynchronizationOutcome(
                SynchronizationResult.Changed,
                backup,
                createdHostEntry);
        }

        private static bool EnsureHostEntry(string projectRoot)
        {
            var hostEntry = Path.Combine(projectRoot, HostEntryFileName);
            if (File.Exists(hostEntry))
            {
                return false;
            }

            File.WriteAllText(hostEntry, HostEntryContent);
            return true;
        }

        private static string WriteBackup(
            string projectRoot,
            byte[] content,
            DateTime utcNow)
        {
            var backup = Path.Combine(projectRoot, BackupFileName);
            if (File.Exists(backup))
            {
                string stamp = utcNow.ToString(
                    "yyyyMMddHHmmss",
                    System.Globalization.CultureInfo.InvariantCulture);
                backup = Path.Combine(projectRoot, $"AGENTS.md.{stamp}.bak");

                for (int suffix = 2; File.Exists(backup); suffix++)
                {
                    backup = Path.Combine(
                        projectRoot,
                        $"AGENTS.md.{stamp}-{suffix}.bak");
                }
            }

            File.WriteAllBytes(backup, content);
            return backup;
        }

        private static string ReadState(string stateFile)
        {
            return File.Exists(stateFile)
                ? File.ReadAllText(stateFile).Trim()
                : null;
        }

        private static void WriteState(string stateFile, string hash)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(stateFile));
            File.WriteAllText(stateFile, hash);
        }

        private static string ComputeHash(byte[] content)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return BitConverter
                    .ToString(sha.ComputeHash(content))
                    .Replace("-", string.Empty);
            }
        }

        private static bool FilesEqual(string path, byte[] expected)
        {
            var info = new FileInfo(path);
            if (info.Length != expected.LongLength)
            {
                return false;
            }

            var actual = File.ReadAllBytes(path);
            for (var index = 0; index < actual.Length; index++)
            {
                if (actual[index] != expected[index])
                {
                    return false;
                }
            }

            return true;
        }

        internal readonly struct SynchronizationOutcome
        {
            public SynchronizationOutcome(
                SynchronizationResult result,
                string backupPath,
                bool createdHostEntry)
            {
                Result = result;
                BackupPath = backupPath;
                CreatedHostEntry = createdHostEntry;
            }

            public SynchronizationResult Result { get; }

            /// <summary>Backup of replaced local edits; null when nothing local was replaced.</summary>
            public string BackupPath { get; }

            public bool CreatedHostEntry { get; }
        }

        internal enum SynchronizationResult
        {
            Unavailable = 0,
            Unchanged = 1,
            Changed = 2
        }
    }
}
