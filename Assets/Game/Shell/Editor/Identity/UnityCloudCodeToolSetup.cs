using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Game.Editor
{
    internal sealed class UnityCloudCodeToolSetup
    {
        internal const string SdkMetadata =
            "https://builds.dotnet.microsoft.com/dotnet/release-metadata/9.0/releases.json";
        internal const string CliMetadata =
            "https://api.github.com/repos/Unity-Technologies/unity-gaming-services-cli/releases/tags/v2.0.0";
        private const long MaximumDownloadBytes = 1024L * 1024 * 1024;
        private static int _active;
        private readonly UnityCloudCodeDeploymentProcess _process = new UnityCloudCodeDeploymentProcess();

        internal static bool IsBusy => Volatile.Read(ref _active) != 0;
        internal static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal),
            ".local", "share", "unity-architect", "tools");
        internal static bool IsWindows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        internal static string FindExecutable(string configured, string tool)
        {
            string name = tool + (IsWindows ? ".exe" : string.Empty);
            IEnumerable<string> candidates = new[] { configured, Path.Combine(Root, tool, name) }
                .Concat((Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator)
                    .Where(path => !string.IsNullOrWhiteSpace(path)).Select(path => Path.Combine(path, name)));
            return candidates.FirstOrDefault(path => !string.IsNullOrWhiteSpace(path) &&
                Path.IsPathRooted(path) && File.Exists(path)) ?? Path.Combine(Root, tool, name);
        }

        internal async Task<string[]> PrepareAsync(string dotnet, string cli, bool install,
            Action<string> progress, CancellationToken cancellationToken)
        {
            if (Interlocked.CompareExchange(ref _active, 1, 0) != 0)
            {
                throw new InvalidOperationException("Tool setup is already running.");
            }
            try
            {
                string[] tools = { FindExecutable(dotnet, "dotnet"), FindExecutable(cli, "ugs") };
                for (int index = 0; index < tools.Length; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    bool sdk = index == 0;
                    progress("Checking " + (sdk ? ".NET SDK 9" : "UGS CLI 2") + "...");
                    if (await IsCompatibleAsync(tools[index], sdk, cancellationToken))
                    {
                        continue;
                    }
                    if (!install)
                    {
                        throw new InvalidOperationException((sdk ? ".NET SDK 9" : "UGS CLI 2") +
                            " is missing or incompatible. Use Install Missing Tools, or select another executable.");
                    }
                    tools[index] = await InstallAsync(sdk, progress, cancellationToken);
                }
                return tools;
            }
            finally
            {
                Interlocked.Exchange(ref _active, 0);
            }
        }

        private async Task<bool> IsCompatibleAsync(string executable, bool sdk, CancellationToken token)
        {
            if (!File.Exists(executable))
            {
                return false;
            }
            try
            {
                string output = await _process.RunAsync(executable, new[] { sdk ? "--list-sdks" : "--version" },
                    Path.GetTempPath(), TimeSpan.FromSeconds(30), token);
                return output.Split('\n').Any(line => line.Trim().StartsWith(sdk ? "9." : "2.",
                    StringComparison.Ordinal));
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private async Task<string> InstallAsync(bool sdk, Action<string> progress, CancellationToken token)
        {
            string tool = sdk ? "dotnet" : "ugs";
            string destination = Path.Combine(Root, tool);
            if (Directory.Exists(destination))
            {
                throw new InvalidOperationException("An incompatible managed installation exists at " + destination +
                    ". Select a compatible executable or move that folder aside before retrying.");
            }
            Directory.CreateDirectory(Root);
            string staging = Path.Combine(Root, ".setup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            try
            {
                using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromMinutes(15) })
                {
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("UnityArchitect-CloudCode-Setup/1.0");
                    string executable = await DownloadAndExtractAsync(client, sdk, staging, progress, token);
                    progress("Checking installed " + tool + "...");
                    if (!await IsCompatibleAsync(executable, sdk, token))
                    {
                        throw new InvalidOperationException("Downloaded " + tool + " could not run. " +
                            "On Apple Silicon, UGS CLI x64 requires Rosetta. Check OS prerequisites and retry.");
                    }
                    token.ThrowIfCancellationRequested();
                    string content = Path.GetDirectoryName(executable);
                    Directory.Move(content, destination);
                    return Path.Combine(destination, Path.GetFileName(executable));
                }
            }
            finally
            {
                if (Directory.Exists(staging))
                {
                    Directory.Delete(staging, true);
                }
            }
        }

        /// <summary>Downloads and verifies the official artifact, then unpacks it; returns the executable path.</summary>
        private async Task<string> DownloadAndExtractAsync(
            HttpClient client, bool sdk, string staging, Action<string> progress, CancellationToken token)
        {
            string tool = sdk ? "dotnet" : "ugs";
            progress("Reading official " + tool + " release metadata...");
            string metadataPath = Path.Combine(staging, "release.json");
            await DownloadAsync(client, sdk ? SdkMetadata : CliMetadata, metadataPath, 8 * 1024 * 1024, token);
            JObject metadata = JObject.Parse(File.ReadAllText(metadataPath));
            string rid = PlatformRid();
            JObject artifact = SelectArtifact(metadata, sdk, rid);
            string url = (string)artifact[sdk ? "url" : "browser_download_url"];
            string hash = (string)artifact[sdk ? "hash" : "digest"];
            if (!sdk && hash != null && hash.StartsWith("sha256:", StringComparison.Ordinal))
            {
                hash = hash.Substring(7);
            }
            ValidateArtifact(url, hash, sdk);
            string archive = Path.Combine(staging, "download");
            progress("Downloading " + tool + " for " + rid + "...");
            await DownloadAsync(client, url, archive, MaximumDownloadBytes, token);
            progress("Verifying " + tool + " checksum...");
            await Task.Run(() => VerifyHash(archive, hash, sdk), token);
            token.ThrowIfCancellationRequested();
            string content = Path.Combine(staging, "content");
            Directory.CreateDirectory(content);
            string executable = Path.Combine(content, tool + (IsWindows ? ".exe" : string.Empty));
            await ExtractAsync(archive, content, executable, sdk, staging, progress, token);
            return executable;
        }

        private async Task ExtractAsync(string archive, string content, string executable, bool sdk,
            string staging, Action<string> progress, CancellationToken token)
        {
            if (sdk)
            {
                progress("Extracting .NET SDK...");
                if (IsWindows)
                {
                    await Task.Run(() => ZipFile.ExtractToDirectory(archive, content), token);
                }
                else
                {
                    await _process.RunAsync("/usr/bin/tar", new[] { "-xzf", archive, "-C", content },
                        staging, TimeSpan.FromMinutes(5), token);
                }
                return;
            }
            File.Move(archive, executable);
            if (!IsWindows)
            {
                await _process.RunAsync("/bin/chmod", new[] { "u+x", executable },
                    staging, TimeSpan.FromSeconds(30), token);
            }
        }

        internal static JObject SelectArtifact(JObject metadata, bool sdk, string rid)
        {
            if (sdk)
            {
                string version = (string)metadata["latest-sdk"];
                foreach (JObject release in metadata["releases"] ?? new JArray())
                {
                    IEnumerable<JToken> sdks = release["sdks"] as JArray ?? new JArray(release["sdk"]);
                    foreach (JToken candidate in sdks)
                    {
                        if ((string)candidate["version"] == version)
                        {
                            JObject file = candidate["files"]?.OfType<JObject>().FirstOrDefault(item =>
                                (string)item["rid"] == rid && ((string)item["url"])?.EndsWith(
                                    rid.StartsWith("win-", StringComparison.Ordinal) ? ".zip" : ".tar.gz",
                                    StringComparison.Ordinal) == true);
                            if (file != null)
                            {
                                return file;
                            }
                        }
                    }
                }
            }
            else
            {
                string name = rid.StartsWith("osx-", StringComparison.Ordinal) ? "ugs-macos-x64" :
                    rid == "win-x64" ? "ugs-windows-x64.exe" : rid == "linux-x64" ? "ugs-linux-x64" : null;
                JObject file = metadata["assets"]?.OfType<JObject>()
                    .FirstOrDefault(item => (string)item["name"] == name);
                if (name != null && file != null)
                {
                    return file;
                }
            }
            throw new PlatformNotSupportedException("No supported official tool artifact was found for " + rid + ".");
        }

        internal static void ValidateArtifact(string url, string hash, bool sdk)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri) || uri.Scheme != "https" ||
                (sdk ? uri.Host != "builds.dotnet.microsoft.com" && uri.Host != "dotnetcli.azureedge.net" :
                    uri.Host != "github.com" || !uri.AbsolutePath.StartsWith(
                        "/Unity-Technologies/unity-gaming-services-cli/releases/download/",
                        StringComparison.Ordinal)) ||
                hash == null || hash.Length != (sdk ? 128 : 64) || !hash.All(Uri.IsHexDigit))
            {
                throw new InvalidOperationException("Official download URL or checksum is invalid.");
            }
        }

        internal static void VerifyHash(string file, string expected, bool sdk)
        {
            using (HashAlgorithm algorithm = sdk ? (HashAlgorithm)SHA512.Create() : SHA256.Create())
            using (FileStream stream = File.OpenRead(file))
            {
                string actual = BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", string.Empty);
                if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("Tool download checksum mismatch; installation was canceled.");
                }
            }
        }

        private static string PlatformRid()
        {
            string platform = IsWindows ? "win" : RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "osx" : "linux";
            string architecture = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "arm64" :
                RuntimeInformation.OSArchitecture == Architecture.X64 ? "x64" : "unsupported";
            return platform + "-" + architecture;
        }

        private static async Task DownloadAsync(HttpClient client, string url, string path, long limit,
            CancellationToken token)
        {
            using (HttpResponseMessage response = await client.GetAsync(url,
                HttpCompletionOption.ResponseHeadersRead, token))
            {
                response.EnsureSuccessStatusCode();
                using (Stream input = await response.Content.ReadAsStreamAsync())
                using (FileStream output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] buffer = new byte[65536];
                    long size = 0;
                    int count;
                    while ((count = await input.ReadAsync(buffer, 0, buffer.Length, token)) != 0)
                    {
                        size += count;
                        if (size > limit)
                        {
                            throw new InvalidOperationException("Tool download exceeded its size limit.");
                        }
                        await output.WriteAsync(buffer, 0, count, token);
                    }
                }
            }
        }
    }
}
