using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    [InitializeOnLoad]
    internal static class UnitySkillSource
    {
        internal const string DefaultUrl =
            "https://github.com/Unity-Technologies/unity-agent-plugin.git";

        [Serializable]
        private sealed class SourceSettings
        {
            public int schemaVersion = 1;
            public string repositoryUrl = DefaultUrl;
        }

        private static Process active;
        public static readonly List<string> Folders = new List<string>();
        public static string Revision { get; private set; }
        public static bool Busy { get; private set; }
        private static string SettingsPath => Path.Combine(
            WorkspaceStoragePaths.DataRoot, "Skills", "skill-source.v1.json");
        private static string CacheRoot => Path.Combine(
            WorkspaceStoragePaths.DataRoot, "Skills", "Sources");
        private static string lastLoadedUrl = "";
        private static string currentUrl;

        internal static string RepositoryUrl
        {
            get
            {
                if (currentUrl != null) return currentUrl;
                if (!File.Exists(SettingsPath)) return currentUrl = DefaultUrl;
                if (new FileInfo(SettingsPath).Length > 4096)
                    throw new InvalidDataException("Skill source settings exceed size limit.");
                var data = JsonUtility.FromJson<SourceSettings>(
                    File.ReadAllText(SettingsPath));
                if (data == null || data.schemaVersion != 1)
                    throw new InvalidDataException("Invalid Skill source settings; file preserved.");
                return currentUrl = ValidateUrl(data.repositoryUrl);
            }
        }

        internal static void SetRepositoryUrl(string url)
        {
            if (Busy) throw new InvalidOperationException(
                "Cannot change the source while its catalog is downloading.");
            var value = ValidateUrl(url);
            if (string.Equals(value, RepositoryUrl, StringComparison.Ordinal)) return;
            var data = new SourceSettings { repositoryUrl = value };
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            var temporary = SettingsPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, JsonUtility.ToJson(data, true),
                    new UTF8Encoding(false));
                if (File.Exists(SettingsPath))
                    File.Replace(temporary, SettingsPath, SettingsPath + ".bak");
                else File.Move(temporary, SettingsPath);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
            currentUrl = value;
            Folders.Clear();
            Revision = null;
            lastLoadedUrl = "";
        }

        internal static void ResetToUnity() => SetRepositoryUrl(DefaultUrl);

        // User-provided repositories are data sources, never executable commands.
        private static string ValidateUrl(string text)
        {
            var url = (text ?? "").Trim();
            if (url.Length < 12 || url.Length > 1024 ||
                url.Any(char.IsControl) || url.Any(char.IsWhiteSpace) ||
                url.IndexOf('"') >= 0 || url.IndexOf('\\') >= 0)
                throw new ArgumentException("Enter a valid HTTPS Git repository URL.");
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps ||
                string.IsNullOrWhiteSpace(uri.Host) ||
                !string.IsNullOrEmpty(uri.UserInfo) ||
                uri.Port != 443 ||
                !string.IsNullOrEmpty(uri.Query) ||
                !string.IsNullOrEmpty(uri.Fragment) ||
                !System.Text.RegularExpressions.Regex.IsMatch(
                    uri.AbsolutePath, @"^/[A-Za-z0-9_.-]+(/[A-Za-z0-9_.-]+)+/?$"))
                throw new ArgumentException(
                    "Use an HTTPS Git repository URL, for example github.com/owner/repo.git.");
            return url.TrimEnd('/');
        }

        private static string Checkout(string url)
        {
            using (var sha = SHA256.Create())
            {
                var hash = BitConverter.ToString(sha.ComputeHash(
                    Encoding.UTF8.GetBytes(url))).Replace("-", "").ToLowerInvariant();
                return Path.Combine(CacheRoot, "repo-" + hash.Substring(0, 16));
            }
        }

        static UnitySkillSource()
        {
            AssemblyReloadEvents.beforeAssemblyReload += Cancel;
            EditorApplication.quitting += Cancel;
        }

        private static void Cancel()
        {
            try { if (active != null && !active.HasExited) active.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        public static async Task Refresh()
        {
            if (Busy) throw new InvalidOperationException(
                "Skill source refresh is already running.");
            var url = RepositoryUrl;
            var checkout = Checkout(url);
            Busy = true;
            try
            {
                Directory.CreateDirectory(CacheRoot);
                if (!Directory.Exists(Path.Combine(checkout, ".git")))
                {
                    if (Directory.Exists(checkout))
                        throw new InvalidDataException(
                            "Cached Skill source is incomplete. Remove it manually before retrying.");
                    await Git("clone --depth 1 -- " + Quote(url) + " " + Quote(checkout));
                }
                else
                {
                    var origin = (await Git("-C " + Quote(checkout) +
                        " remote get-url origin")).Trim();
                    if (!string.Equals(origin.TrimEnd('/'), url,
                        StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(
                            "Cached repository origin differs from the configured source.");
                    await Git("-C " + Quote(checkout) + " pull --ff-only");
                }

                var revision = (await Git("-C " + Quote(checkout) +
                    " rev-parse HEAD")).Trim();
                if (!System.Text.RegularExpressions.Regex.IsMatch(
                    revision, "^[a-f0-9]{40,64}$"))
                    throw new InvalidDataException("Invalid source revision.");

                var root = Path.Combine(checkout, "skills");
                if (!Directory.Exists(root))
                    throw new InvalidDataException(
                        "Repository does not contain a skills/ directory.");
                var loaded = Directory.GetDirectories(root)
                    .Where(folder => File.Exists(Path.Combine(folder, "SKILL.md")))
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                    .Take(256).ToArray();
                Folders.Clear();
                Folders.AddRange(loaded);
                Revision = revision;
                lastLoadedUrl = url;
            }
            finally { Busy = false; }
        }

        private static async Task<string> Git(string arguments)
        {
            using (var process = new Process
            {
                StartInfo = new ProcessStartInfo("git", arguments)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true
                }
            })
            {
                active = process;
                process.StartInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
                try
                {
                    if (!process.Start())
                        throw new InvalidOperationException("Git could not start.");
                    var output = process.StandardOutput.ReadToEndAsync();
                    var error = process.StandardError.ReadToEndAsync();
                    if (!await Task.Run(() => process.WaitForExit(120000)))
                    {
                        Cancel();
                        throw new TimeoutException("Skill repository download timed out.");
                    }
                    await Task.WhenAll(output, error);
                    if (process.ExitCode != 0)
                        throw new InvalidOperationException(
                            "Git download failed (exit " + process.ExitCode +
                            "). Check Git installation, URL and network.");
                    return await output;
                }
                finally { active = null; }
            }
        }

        private static string Quote(string value) =>
            "\"" + value.Replace("\"", "\\\"") + "\"";
    }
}
