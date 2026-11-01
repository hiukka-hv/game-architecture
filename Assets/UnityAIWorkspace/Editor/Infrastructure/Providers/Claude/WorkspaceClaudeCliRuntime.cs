using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityAIWorkspace.Core.Agents;

namespace UnityAIWorkspace.Editor
{
    // Direct Claude Code CLI transport. Does not start or call the Workspace MCP
    // listener, the Python runner, or any Unity tool. One bounded read-only turn.
    [InitializeOnLoad]
    internal static class WorkspaceClaudeCliRuntime
    {
        private const int TimeoutMilliseconds = 180000;
        private const int MaxOutputCharacters = 262144;
        private static int running;
        private static volatile bool authenticated;
        private static volatile string status = "Not checked. Use Agent > Claude Setup.";
        private static Process child;
        internal static bool CheckingOrRunning => Interlocked.CompareExchange(ref running, 0, 0) != 0;
        internal static bool Authenticated => authenticated;
        internal static string Status => status;
        internal static bool CanStart => authenticated && !CheckingOrRunning &&
            !EditorApplication.isCompiling &&
            File.Exists(WorkspaceAgentCliProfiles.GetExecutable("claude"));

        static WorkspaceClaudeCliRuntime()
        {
            AssemblyReloadEvents.beforeAssemblyReload += StopOnDomainReload;
        }

        private static void StopOnDomainReload()
        {
            TryKill(child);
            authenticated = false;
        }

        internal static void Invalidate()
        {
            if (CheckingOrRunning)
                throw new InvalidOperationException("Claude CLI is running. Finish or cancel the current operation.");
            authenticated = false;
            status = "CLI configuration changed. Check Claude sign-in again.";
        }

        internal static async void BeginAuthCheck()
        {
            if (Interlocked.CompareExchange(ref running, 1, 0) != 0) return;
            authenticated = false;
            status = "Checking Claude CLI sign-in...";
            var executable = WorkspaceAgentCliProfiles.GetExecutable("claude");
            try
            {
                if (!File.Exists(executable))
                    throw new FileNotFoundException("Native claude executable not found. Select it in Claude Setup.");
                var result = await ExecuteAsync(executable, "auth status", null, CancellationToken.None);
                authenticated = !result.TimedOut && result.ExitCode == 0;
                status = authenticated ?
                    "Claude CLI authenticated (local check). No model turn has been verified." :
                    result.TimedOut ? "Claude auth status timed out." :
                    "Claude CLI is not signed in. Run 'claude auth login' in a terminal, then check again.";
            }
            catch (Exception ex)
            {
                authenticated = false;
                status = "Claude CLI check failed: " + ex.GetType().Name + ": " + ex.Message;
            }
            finally { Interlocked.Exchange(ref running, 0); }
        }

        internal static async Task<WorkspaceAgentTurnResult> RunReadOnlyAsync(
            WorkspaceAgentTurnRequest request, CancellationToken token)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (request.Prompt.Length > 16000)
                throw new ArgumentException("Claude prompt exceeds the 16000 character read-only limit.");
            if (!string.IsNullOrWhiteSpace(request.Model) ||
                !string.IsNullOrWhiteSpace(request.Effort))
                throw new InvalidOperationException(
                    "Claude direct CLI model and effort selection are not validated yet. Use provider defaults.");
            token.ThrowIfCancellationRequested();
            if (Interlocked.CompareExchange(ref running, 1, 0) != 0)
                throw new InvalidOperationException("Claude CLI is already checking or running a turn.");
            try
            {
                if (!authenticated)
                    throw new InvalidOperationException("Check Claude CLI authentication in Agent Setup first.");
                var executable = WorkspaceAgentCliProfiles.GetExecutable("claude");
                if (!File.Exists(executable))
                    throw new FileNotFoundException("Configured Claude executable not found.");
                status = "Claude read-only turn running...";
                // Safe mode disables hooks, skills, plugins and MCP. The explicit
                // empty tool surface and deny-all rules prevent project writes,
                // command execution and implicit external MCP access.
                const string args = "-p --safe-mode --strict-mcp-config " +
                    "--tools \"\" --disallowedTools \"*\" " +
                    "--permission-mode dontAsk --no-session-persistence --output-format json";
                var response = await ExecuteAsync(executable, args, request.Prompt, token);
                token.ThrowIfCancellationRequested();
                if (response.TimedOut)
                    throw new InvalidOperationException(
                        "Claude CLI exceeded the turn deadline. Outcome is unknown; do not auto-retry.");
                if (response.Stdout.Length > MaxOutputCharacters)
                    throw new InvalidOperationException(
                        "Claude response exceeded the output limit. Review before retrying.");
                var parsed = PlaytesterJson.Parse(response.Stdout) as Dictionary<string, object>;
                if (parsed == null)
                    throw new InvalidOperationException(
                        "Claude CLI returned no valid JSON. Check CLI compatibility and authentication.");
                string value(string key) => parsed.TryGetValue(key, out var raw) ? raw as string ?? "" : "";
                var text = value("result");
                var sessionId = value("session_id");
                var error = parsed.TryGetValue("is_error", out var err) && err is bool b && b;
                if (response.ExitCode != 0 || error || string.IsNullOrWhiteSpace(text))
                {
                    status = "Claude CLI turn failed. Inspect authentication and CLI compatibility.";
                    return new WorkspaceAgentTurnResult(
                        "claude", request.TaskId, request.ModuleId,
                        sessionId, Guid.NewGuid().ToString("N"), "failed", text,
                        "Claude CLI returned a failed or incomplete result.", false);
                }
                // One-shot CLI has a session ID but no separate turn ID. The host
                // generates a unique local turn correlation identifier.
                if (string.IsNullOrWhiteSpace(sessionId))
                    throw new InvalidOperationException("Claude JSON result has no session_id.");
                status = "Claude model responded to one restricted read-only turn.";
                return new WorkspaceAgentTurnResult(
                    "claude", request.TaskId, request.ModuleId, sessionId,
                    Guid.NewGuid().ToString("N"), "completed", text, "", false);
            }
            catch (OperationCanceledException)
            {
                status = "Claude turn cancelled. Review uncertain outcome before retrying.";
                throw;
            }
            catch (Exception ex)
            {
                status = "Claude CLI turn not verified: " + ex.Message;
                throw;
            }
            finally { Interlocked.Exchange(ref running, 0); }
        }

        private sealed class CliResult
        {
            internal int ExitCode;
            internal bool TimedOut;
            internal string Stdout;
        }

        private static Task<CliResult> ExecuteAsync(
            string executable, string arguments, string input, CancellationToken token)
        {
            // UnityEngine.Application must be accessed on the Editor thread,
            // never from the worker running the native CLI process.
            var projectDirectory = Path.GetDirectoryName(Application.dataPath);
            return Task.Run(() =>
            {
                token.ThrowIfCancellationRequested();
                var psi = new ProcessStartInfo(executable, arguments)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = projectDirectory
                };
                using (var process = new Process { StartInfo = psi })
                {
                    if (!process.Start())
                        throw new InvalidOperationException("Claude CLI process could not be started.");
                    child = process;
                    using (token.Register(() => TryKill(process)))
                    {
                        try
                        {
                            var stdoutTask = process.StandardOutput.ReadToEndAsync();
                            var stderrTask = process.StandardError.ReadToEndAsync();
                            if (input != null) process.StandardInput.Write(input);
                            process.StandardInput.Close();
                            var finished = process.WaitForExit(TimeoutMilliseconds);
                            if (!finished) TryKill(process);
                            Task.WaitAll(new Task[] { stdoutTask, stderrTask }, 5000);
                            token.ThrowIfCancellationRequested();
                            return new CliResult
                            {
                                ExitCode = finished ? process.ExitCode : -1,
                                TimedOut = !finished,
                                Stdout = stdoutTask.IsCompleted ? stdoutTask.Result : ""
                            };
                        }
                        finally { if (ReferenceEquals(child, process)) child = null; }
                    }
                }
            }, token);
        }

        private static void TryKill(Process process)
        {
            if (process == null) return;
            try { if (!process.HasExited) process.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }
    }
}
