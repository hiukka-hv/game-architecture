using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    [InitializeOnLoad]
    internal static class ManagedAgentRuntime
    {
        private static CancellationTokenSource cancellation;
        private static Task<string> preparation;
        private static Process child;
        private static string UserDataRoot =>
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        private static string Root => Path.Combine(
            UserDataRoot, "UnityAIWorkspace", "Runtime", "Codex");
        public static string Executable => Path.Combine(Root, "bin",
            Application.platform == RuntimePlatform.WindowsEditor ? "codex.exe" : "codex");
        private static string status = "Ready";
        public static string Status
        {
            get => status;
            private set { status = value; WriteCheck("running", value); }
        }
        static ManagedAgentRuntime()
        {
            AssemblyReloadEvents.beforeAssemblyReload += Cancel;
            EditorApplication.quitting += Cancel;
        }

        public static void Cancel()
        {
            cancellation?.Cancel();
            try { if (child != null && !child.HasExited) child.Kill(); } catch (Exception) { }
        }
        private static void WriteCheck(string status, string message)
        {
            var folder = WorkspaceStoragePaths.RuntimeExchangePath;
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "runtime_setup.json"),
                PlaytesterJson.Stringify(PlaytesterJson.Map("utc", DateTime.UtcNow.ToString("o"), "status", status, "message", message, "transport", "native HTTPS package; no PowerShell")));
        }
        public static Task<string> EnsureCodex()
        {
            if (preparation == null || preparation.IsCompleted)
                preparation = PrepareCodex(false);
            return preparation;
        }

        // Explicit setup action: never replace a running runtime, a login
        // profile, or an unknown installation without user initiation.
        public static Task<string> UpdateCodex()
        {
            if (preparation == null || preparation.IsCompleted)
                preparation = PrepareCodex(true);
            return preparation;
        }

        private static async Task<string> PrepareCodex(bool update)
        {
            bool isMac = Application.platform == RuntimePlatform.OSXEditor;
            if (!isMac && Application.platform != RuntimePlatform.WindowsEditor)
            {
                throw new InvalidOperationException("Native setup supports Windows and macOS.");
            }

            if (!update && File.Exists(Executable) &&
                File.Exists(Path.Combine(Root, "verified.json"))) return Executable;
            cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(30));
            var token = cancellation.Token;
            var parent = Path.GetDirectoryName(Root);
            Directory.CreateDirectory(parent);
            var staging = Path.Combine(parent, "staging-" + Guid.NewGuid().ToString("N"));
            var archive = staging + ".tar.gz";
            try
            {
                Status = "Reading official native release metadata";
                var architecture = RuntimeInformation.OSArchitecture;
                string platform = isMac ? "apple-darwin" : "pc-windows-msvc";
                string cpu = architecture == Architecture.X64 ? "x86_64" :
                    architecture == Architecture.Arm64 ? "aarch64" :
                    throw new InvalidOperationException("Codex requires x64 or ARM64.");
                string target = cpu + "-" + platform;
                var assetName = "codex-package-" + target + ".tar.gz";
                using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }))
                {
                    client.Timeout = TimeSpan.FromMinutes(6);
                    var metadataBytes = await Download(client, "https://releases.openai.com/codex/channels/latest", null, 2000000, token);
                    var metadata = PlaytesterJson.Parse(System.Text.Encoding.UTF8.GetString(metadataBytes)) as Dictionary<string, object>;
                    Dictionary<string, object> asset = null;
                    if (metadata != null && metadata.TryGetValue("assets", out var list) && list is List<object> assets)
                        foreach (var entry in assets)
                            if (entry is Dictionary<string, object> item && item.TryGetValue("name", out var name) && name as string == assetName) { asset = item; break; }
                    if (asset == null) throw new InvalidOperationException("Official release does not contain package " + assetName);
                    var url = asset["browser_download_url"] as string;
                    var digest = asset["digest"] as string;
                    if (digest == null || !System.Text.RegularExpressions.Regex.IsMatch(digest, "^sha256:[0-9a-fA-F]{64}$"))
                        throw new InvalidOperationException("Official package checksum missing.");

                    if (update && File.Exists(Executable) &&
                        File.Exists(Path.Combine(Root, "verified.json")))
                    {
                        var installed = PlaytesterJson.Parse(File.ReadAllText(
                            Path.Combine(Root, "verified.json"))) as Dictionary<string, object>;
                        if (installed != null &&
                            installed.TryGetValue("sha256", out var previousHash) &&
                            string.Equals(previousHash as string, digest.Substring(7),
                                StringComparison.OrdinalIgnoreCase))
                        {
                            Status = "Installed native Codex is already the latest verified release.";
                            WriteCheck("pass", "No update needed; installed release hash matches latest.");
                            return Executable;
                        }
                    }
                    archive = Path.Combine(parent, digest.Substring(7).ToLowerInvariant() + ".tar.gz.part");
                    Status = "Downloading official native package";
                    await Download(client, url, archive, 536870912, token);
                    string actual;
                    using (var stream = File.OpenRead(archive))
                    using (var sha = SHA256.Create()) actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                    if (!string.Equals(actual, digest.Substring(7), StringComparison.OrdinalIgnoreCase))
                        { File.Delete(archive); throw new InvalidDataException("Package SHA-256 mismatch; invalid download removed. Runtime will not be executed."); }
                    Status = "Extracting verified native package";
                    Directory.CreateDirectory(staging);
                    string tar = isMac ? "/usr/bin/tar" :
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "tar.exe");
                    if (!File.Exists(tar))
                    {
                        throw new FileNotFoundException("System tar is required to extract the native package.");
                    }
                    await Run(tar, "-xzf " + Quote(archive) + " -C " + Quote(staging), token, 60000);
                    string[] requiredFiles = isMac
                        ? new[] { "codex-package.json", "bin/codex" }
                        : new[] { "codex-package.json", "bin/codex.exe", "bin/codex-code-mode-host.exe",
                            "codex-path/rg.exe", "codex-resources/codex-command-runner.exe",
                            "codex-resources/codex-windows-sandbox-setup.exe" };
                    foreach (string relative in requiredFiles)
                        if (!File.Exists(Path.Combine(staging, relative))) throw new InvalidDataException("Native package is incomplete: " + relative);
                    Status = "Checking Codex executable";
                    await Run(Path.Combine(staging, "bin", isMac ? "codex" : "codex.exe"),
                        "--version", token, 15000);
                    File.WriteAllText(Path.Combine(staging, "verified.json"), PlaytesterJson.Stringify(PlaytesterJson.Map("asset", assetName, "sha256", actual)));
                    string backup = null;
                    if (Directory.Exists(Root))
                    {
                        if (!update)
                            throw new InvalidOperationException(
                                "An incomplete native directory exists. Refusing to overwrite it.");
                        // Preserve the entire prior runtime for explicit rollback.
                        backup = Path.Combine(parent,
                            "native-backup-" + Guid.NewGuid().ToString("N"));
                        Directory.Move(Root, backup);
                    }
                    try
                    {
                        Directory.Move(staging, Root);
                    }
                    catch
                    {
                        if (backup != null && !Directory.Exists(Root) &&
                            Directory.Exists(backup))
                            Directory.Move(backup, Root);
                        throw;
                    }
                    File.Delete(archive);
                    Status = backup == null ? "Native runtime verified" :
                        "Native runtime updated; previous installation preserved.";
                    WriteCheck("pass", "Official SHA-256 and codex --version verified. " +
                        "Codex login profiles were not changed; no turns were started.");
                    return Executable;
                }
            }
            catch (OperationCanceledException)
            {
                WriteCheck("error", "Native runtime download timed out or was interrupted. Partial download retained; retry will resume if the server supports it. Login was not attempted.");
                throw new TimeoutException("Native runtime download timed out or was interrupted. Check runtime_setup.json for the last byte count. Login was not attempted.");
            }
            catch (Exception ex)
            {
                WriteCheck("error", ex.Message);
                throw;
            }
            finally
            {
                cancellation.Dispose(); cancellation = null;
                if (Directory.Exists(staging)) Directory.Delete(staging, true);
            }
        }
        private static async Task<byte[]> Download(HttpClient client, string url, string destination, long limit, CancellationToken token)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "releases.openai.com")
                throw new InvalidOperationException("Download URL is not an official release endpoint.");
            var offset = destination != null && File.Exists(destination) ? new FileInfo(destination).Length : 0;
            using (var request = new HttpRequestMessage(HttpMethod.Get, uri))
            {
            if (offset > 0) request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(offset, null);
            using (var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token))
            using (token.Register(() => response.Dispose()))
            {
                if (response.StatusCode == System.Net.HttpStatusCode.RequestedRangeNotSatisfiable &&
                    response.Content.Headers.ContentRange?.Length == offset && offset > 0) return null;
                response.EnsureSuccessStatusCode();
                var append = offset > 0 && response.StatusCode == System.Net.HttpStatusCode.PartialContent;
                if (response.StatusCode == System.Net.HttpStatusCode.PartialContent &&
                    response.Content.Headers.ContentRange?.From != offset)
                    throw new InvalidDataException("Server returned an unexpected resume offset.");
                if (!append) offset = 0;
                var expectedTotal = response.Content.Headers.ContentLength + offset;
                if (expectedTotal > limit) throw new InvalidDataException("Download exceeds size limit.");
                if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException("Download exceeds size limit.");
                using (var input = await response.Content.ReadAsStreamAsync())
                using (Stream output = destination == null ? (Stream)new MemoryStream() : new FileStream(destination, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read))
                {
                    var buffer = new byte[65536]; long total = offset; int count;
                    var report = Stopwatch.StartNew();
                    if (destination != null) Status = "Downloading runtime: " + offset + " / " + expectedTotal + " bytes";
                    while (true)
                    {
                        var read = input.ReadAsync(buffer, 0, buffer.Length, token);
                        if (await Task.WhenAny(read, Task.Delay(60000, token)) != read)
                        {
                            response.Dispose();
                            token.ThrowIfCancellationRequested();
                            throw new TimeoutException("Runtime download received no data for 60 seconds.");
                        }
                        count = await read;
                        if (count == 0) break;
                        total += count;
                        if (total > limit) throw new InvalidDataException("Download exceeds size limit.");
                        await output.WriteAsync(buffer, 0, count, token);
                        if (destination != null && report.ElapsedMilliseconds >= 2000)
                        { Status = "Downloading runtime: " + total + " / " + expectedTotal + " bytes"; report.Restart(); }
                    }
                    return destination == null ? ((MemoryStream)output).ToArray() : null;
                }
            }
            }
        }
        private static async Task Run(string executable, string arguments, CancellationToken token, int timeout)
        {
            using (var process = new Process { StartInfo = new ProcessStartInfo(executable, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true } })
            {
                child = process;
                try
                {
                    if (!process.Start()) throw new InvalidOperationException("Cannot start native setup check.");
                    var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync();
                    using (token.Register(() => { try { if (!process.HasExited) process.Kill(); } catch (Exception) { } }))
                    {
                        if (!await Task.Run(() => process.WaitForExit(timeout)))
                        { process.Kill(); throw new TimeoutException("Native setup check timed out."); }
                        await Task.WhenAll(output, error);
                        token.ThrowIfCancellationRequested();
                        if (process.ExitCode != 0) throw new InvalidOperationException("Native setup check failed (exit " + process.ExitCode + "). " + (await error).Substring(0, Math.Min(800, (await error).Length)));
                    }
                }
                finally { child = null; }
            }
        }
        private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";
    }
}
