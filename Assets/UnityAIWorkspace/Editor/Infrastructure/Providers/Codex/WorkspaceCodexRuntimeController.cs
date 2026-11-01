using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    // One Codex runtime serves Chat and approved Tasks. Setup is always explicit.
    internal sealed class WorkspaceCodexRuntimeController : IDisposable
    {
        private bool busy, disposed;
        private string status = "Choose or install Codex, then connect.";
        internal string DetectedExecutable => WorkspaceAgentCliProfiles.GetExecutable("codex");
        internal bool HasDetectedExecutable => File.Exists(DetectedExecutable);
        internal bool ManagedInstallAvailable => Application.platform == RuntimePlatform.WindowsEditor ||
            Application.platform == RuntimePlatform.OSXEditor;
        internal bool SetupBusy => busy;
        internal string SetupStatus => busy ? ManagedAgentRuntime.Status : status;
        internal bool CanChangeCodexRuntime => !busy && !WorkspaceCodexPlanningHost.Ready &&
            !WorkspaceCodexPlanningHost.Busy && !WorkspaceAgentTurnRunner.Busy;

        public void Dispose() { disposed = true; }

        internal void FindInstalledCodex()
        {
            if (!CanChangeCodexRuntime)
            {
                status = "Disconnect Codex and wait for active operations before searching.";
                return;
            }
            try
            {
                string found = WorkspaceAgentCliProfiles.FindInstalledCodex();
                if (found == null)
                {
                    status = "No native Codex found in PATH or standard installation folders. " +
                        "Select it manually or install Codex. Existing selection was preserved.";
                    return;
                }
                EditorPrefs.SetString(WorkspaceAgentCliProfiles.CodexExecutableKey, found);
                status = "Found Codex: " + found + ". Connect to verify this executable.";
            }
            catch (Exception error)
            {
                status = "Codex search failed: " + error.Message +
                    ". Select the executable manually or retry after checking access.";
            }
        }

        internal void SelectCodexExecutable()
        {
            if (!CanChangeCodexRuntime) throw new InvalidOperationException("Disconnect Codex before changing its executable.");
            var current = DetectedExecutable;
            var selected = EditorUtility.OpenFilePanel("Choose native Codex executable",
                File.Exists(current) ? Path.GetDirectoryName(current) : "", "");
            if (string.IsNullOrEmpty(selected)) return;
            var name = Path.GetFileName(selected);
            if (!File.Exists(selected) || (name != "codex" && name != "codex.exe"))
                throw new ArgumentException("Choose the native codex executable.");
            EditorPrefs.SetString(WorkspaceAgentCliProfiles.CodexExecutableKey, Path.GetFullPath(selected));
            status = "Executable selected. Connect to continue.";
        }

        internal async void UpdateCodexFromSetup()
        {
            if (!CanChangeCodexRuntime || !ManagedInstallAvailable) return;
            busy = true;
            try
            {
                var path = await ManagedAgentRuntime.UpdateCodex();
                EditorPrefs.SetString(WorkspaceAgentCliProfiles.CodexExecutableKey, path);
                if (!disposed) status = "Codex installed. Connect to continue.";
            }
            catch (Exception ex) { status = ex.Message; }
            finally { busy = false; }
        }

        internal void ConnectTaskPlanning() => Try(() =>
        {
            if (busy || WorkspaceCodexPlanningHost.Ready) return;
            if (!HasDetectedExecutable) throw new InvalidOperationException("Choose or install a native Codex executable.");
            WorkspaceCodexPlanningHost.Connect(DetectedExecutable);
            status = "Connecting Codex for Chat and Tasks.";
        });

        internal void SignInTaskPlanning() => Try(WorkspaceCodexPlanningHost.Login);
        internal void RefreshTaskPlanning() => Try(WorkspaceCodexPlanningHost.RefreshAccount);
        internal void OpenTaskPlanningLoginPage() => Try(WorkspaceCodexPlanningHost.OpenLoginPage);
        internal void DisconnectTaskPlanning() => Try(() =>
        {
            if (WorkspaceAgentTurnRunner.Busy || WorkspaceTaskSessionRunner.Busy)
                throw new InvalidOperationException("Request stop and wait for the current turn before disconnecting.");
            WorkspaceCodexPlanningHost.Disconnect();
            status = "Codex disconnected.";
        });
        internal void DisconnectCodexForSetup() => DisconnectTaskPlanning();
        internal void CancelRuntimeSetup() { if (busy) ManagedAgentRuntime.Cancel(); }

        private void Try(Action action)
        {
            try { action(); }
            catch (Exception ex) { status = ex.Message; }
        }
    }
}
