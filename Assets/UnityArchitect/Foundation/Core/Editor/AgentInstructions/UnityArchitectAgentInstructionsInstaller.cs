using System;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace UnityArchitect.Editor.AgentInstructions
{
    internal static class UnityArchitectAgentInstructionsInstaller
    {
        private const string PackageName = "com.unityarchitect.core";
        private const string InstructionsFileName = "AGENTS.md";
        private const string BackupFileName = "AGENTS.md.pre-unityarchitect";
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

        private static void HandleRegisteredPackages(
            PackageRegistrationEventArgs eventArgs)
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

            StopRetry();
            Debug.LogError(
                $"Unity Architect could not synchronize AGENTS.md after " +
                $"{MaximumRetryAttempts} Editor updates triggered by {_retryTrigger}: " +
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
            var destination = Path.Combine(projectRoot, InstructionsFileName);
            var sourceBytes = File.ReadAllBytes(packageInstructions);
            if (File.Exists(destination) && FilesEqual(destination, sourceBytes))
            {
                return SynchronizationResult.Unchanged;
            }

            var backup = Path.Combine(projectRoot, BackupFileName);
            if (File.Exists(destination) && !File.Exists(backup))
            {
                File.Copy(destination, backup, false);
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

            return SynchronizationResult.Changed;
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

        internal enum SynchronizationResult
        {
            Unavailable = 0,
            Unchanged = 1,
            Changed = 2
        }
    }
}
