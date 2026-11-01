using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;

namespace UnityAIWorkspace.Editor
{
    // Shared local CLI executable profiles. These are runtime settings, not
    // IWorkspaceAgentProvider registrations or MCP permissions.
    internal static class WorkspaceAgentCliProfiles
    {
        private static string Key => "UnityAIWorkspace." +
            WorkspaceProjectIdentity.ProjectId + ".Agent.Cli.";
        internal static string CodexExecutableKey => Key + "codex.Executable";
        internal static string ConfiguredClaudeExecutable =>
            EditorPrefs.GetString(Key + "claude.Executable", "");

        internal static void SetClaudeExecutable(string path)
        {
            if (WorkspaceClaudeCliRuntime.CheckingOrRunning || WorkspaceAgentTurnRunner.Busy)
                throw new InvalidOperationException(
                    "Stop the local runner and CLI check before changing the executable.");
            var selected = (path ?? "").Trim();
            if (selected.Length != 0)
            {
                selected = Path.GetFullPath(selected);
                if (!File.Exists(selected) ||
                    !string.Equals(Path.GetFileName(selected),
                        "claude.exe", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(Path.GetFileName(selected),
                        "claude", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(
                        "Select an existing native Claude executable, not a .cmd or .bat wrapper.");
            }
            EditorPrefs.SetString(Key + "claude.Executable", selected);
            WorkspaceClaudeCliRuntime.Invalidate();
        }

        internal static string GetExecutable(string backend)
        {
            if (backend == "claude")
            {
                var configured = ConfiguredClaudeExecutable;
                return !string.IsNullOrWhiteSpace(configured) ?
                    configured : FindNative("claude") ?? "claude";
            }
            if (backend == "codex")
            {
                var configured = EditorPrefs.GetString(CodexExecutableKey, "");
                if (!string.IsNullOrWhiteSpace(configured)) return configured;
                if (File.Exists(ManagedAgentRuntime.Executable))
                    return ManagedAgentRuntime.Executable;
                return FindNative("codex") ?? "codex";
            }
            throw new ArgumentException("Unsupported CLI profile.", nameof(backend));
        }

        internal static string DescribeClaudeExecutable()
        {
            var saved = ConfiguredClaudeExecutable;
            if (!string.IsNullOrWhiteSpace(saved))
                return File.Exists(saved) ?
                    "Configured native Claude executable: " + saved :
                    "Configured Claude executable was not found: " + saved;
            var detected = FindNative("claude");
            return detected == null ?
                "No native Claude executable detected. Choose claude.exe in Agent setup." :
                "Auto-detected native Claude executable: " + detected;
        }

        // Bounded installation discovery: no recursive disk scan or process execution.
        // A valid saved selection wins; stale selections are preserved if nothing is found.
        internal static string FindInstalledCodex()
        {
            string configured = EditorPrefs.GetString(CodexExecutableKey, "");
            if (IsNativeExecutable(configured))
            {
                return Path.GetFullPath(configured);
            }
            if (IsNativeExecutable(ManagedAgentRuntime.Executable))
            {
                return ManagedAgentRuntime.Executable;
            }
            string executable = Path.DirectorySeparatorChar == '\\' ? "codex.exe" : "codex";
            List<string> directories = new List<string>(
                (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator));
            string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(user))
            {
                directories.Add(Path.Combine(user, ".local", "bin"));
                directories.Add(Path.Combine(user, "bin"));
            }
            if (Path.DirectorySeparatorChar != '\\')
            {
                // Standard Unix/Homebrew installation roots; technical discovery defaults.
                directories.Add("/opt/homebrew/bin");
                directories.Add("/usr/local/bin");
                directories.Add("/usr/bin");
            }
            // npm entrypoints may be JavaScript wrappers. Inspect their packaged
            // native binaries without invoking npm, a shell, or the wrapper.
            if (Path.DirectorySeparatorChar != '\\')
            {
                List<string> prefixes = new List<string> { "/opt/homebrew", "/usr/local" };
                if (!string.IsNullOrEmpty(user))
                {
                    prefixes.Add(Path.Combine(user, ".npm-global"));
                }
                foreach (string prefix in prefixes)
                {
                    string package = Path.Combine(prefix, "lib", "node_modules", "@openai", "codex");
                    string architecture = System.Runtime.InteropServices.RuntimeInformation.OSArchitecture ==
                        System.Runtime.InteropServices.Architecture.Arm64 ? "aarch64-apple-darwin" :
                        "x86_64-apple-darwin";
                    foreach (string target in new[] { architecture })
                    {
                        string native = Path.Combine(package, "vendor", target, "codex", "codex");
                        // Match the host CPU; Connect verifies runtime compatibility.
                        if (IsNativeExecutable(native))
                        {
                            return native;
                        }
                    }
                }
            }
            foreach (string directory in directories)
            {
                if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathRooted(directory.Trim().Trim('"')))
                {
                    continue;
                }
                try
                {
                    string candidate = Path.Combine(directory.Trim().Trim('"'), executable);
                    if (IsNativeExecutable(candidate))
                    {
                        return Path.GetFullPath(candidate);
                    }
                }
                catch (ArgumentException) { }
            }
            return null;
        }

        private static bool IsNativeExecutable(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path))
            {
                return false;
            }
            try
            {
                using (FileStream stream = File.OpenRead(path))
                {
                    byte[] header = new byte[4];
                    if (stream.Read(header, 0, header.Length) != header.Length)
                    {
                        return false;
                    }
                    // PE, ELF, Mach-O and universal Mach-O. A script wrapper cannot
                    // be launched as the native App Server executable.
                    return header[0] == 0x4d && header[1] == 0x5a ||
                        header[0] == 0x7f && header[1] == 0x45 && header[2] == 0x4c && header[3] == 0x46 ||
                        header[0] == 0xcf && header[1] == 0xfa && header[2] == 0xed && header[3] == 0xfe ||
                        header[0] == 0xce && header[1] == 0xfa && header[2] == 0xed && header[3] == 0xfe ||
                        header[0] == 0xfe && header[1] == 0xed && header[2] == 0xfa &&
                            (header[3] == 0xce || header[3] == 0xcf) ||
                        header[0] == 0xca && header[1] == 0xfe && header[2] == 0xba &&
                            (header[3] == 0xbe || header[3] == 0xbf);
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (ArgumentException) { return false; }
        }

        private static string FindNative(string name)
        {
            var executable = name + (Path.DirectorySeparatorChar == '\\' ? ".exe" : "");
            foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "")
                .Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(directory)) continue;
                try
                {
                    var candidate = Path.Combine(directory.Trim().Trim('"'), executable);
                    if (File.Exists(candidate)) return candidate;
                }
                catch (ArgumentException) { }
            }
            var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(user))
            {
                var native = Path.Combine(user, ".local", "bin", executable);
                if (File.Exists(native)) return native;
            }
            return null;
        }
    }
}
