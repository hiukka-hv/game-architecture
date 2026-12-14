using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Game.Editor
{
    internal sealed class UnityCloudCodeModuleDeployment
    {
        private static int _active;
        private readonly Func<string, IReadOnlyList<string>, string, TimeSpan, CancellationToken, Task<string>> _run;

        internal UnityCloudCodeModuleDeployment(
            Func<string, IReadOnlyList<string>, string, TimeSpan, CancellationToken, Task<string>> run = null)
        {
            _run = run ?? new UnityCloudCodeDeploymentProcess().RunAsync;
        }

        internal static bool IsBusy => Volatile.Read(ref _active) != 0;

        internal async Task<string> RunAsync(UnityCloudCodeDeploymentOptions options, bool deploy,
            string repository, CancellationToken cancellationToken)
        {
            if (Interlocked.CompareExchange(ref _active, 1, 0) != 0)
            {
                throw new InvalidOperationException("Another Cloud Code operation is running.");
            }
            string workspace = Path.Combine(
                Path.GetTempPath(), "UnityArchitectCloudCode", Guid.NewGuid().ToString("N"));
            bool remoteStarted = false;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                string project = Path.Combine(repository, UnityCloudCodeDeploymentOptions.ProjectPath);
                if (!File.Exists(project))
                {
                    throw new FileNotFoundException("The Cloud Code module project is missing.");
                }
                Directory.CreateDirectory(workspace);
                await VerifyToolsAsync(options, repository, cancellationToken);
                string archive = await BuildArchiveAsync(options, project, workspace, repository, cancellationToken);
                if (!deploy)
                {
                    return "Local build and packaging passed. Nothing was deployed; cloud access remains unverified.";
                }
                cancellationToken.ThrowIfCancellationRequested();
                remoteStarted = true;
                await DeployAndVerifyAsync(options, archive, repository, cancellationToken);
                return "Deploy command completed and the endpoint specification was read back. " +
                    "QA caller access and player data lookup still require an in-game test.";
            }
            catch (Exception error)
            {
                if (remoteStarted)
                {
                    throw new InvalidOperationException(
                        "Deployment outcome is uncertain: the server may already be updated. " +
                        "Check the selected module in Dashboard before retrying. " +
                        "Endpoint verification did not complete.", error);
                }
                throw;
            }
            finally
            {
                try
                {
                    if (Directory.Exists(workspace))
                    {
                        Directory.Delete(workspace, true);
                    }
                }
                finally
                {
                    Interlocked.Exchange(ref _active, 0);
                }
            }
        }

        private async Task VerifyToolsAsync(
            UnityCloudCodeDeploymentOptions options, string repository, CancellationToken cancellationToken)
        {
            await _run(options.DotnetPath, new[] { "--version" }, repository, options.Timeout, cancellationToken);
            string cliVersion = await _run(options.CliPath, new[] { "--version" },
                repository, options.Timeout, cancellationToken);
            if (!cliVersion.Trim().StartsWith("2.", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "UGS CLI 2.x is required for module specification verification.");
            }
        }

        private async Task<string> BuildArchiveAsync(UnityCloudCodeDeploymentOptions options, string project,
            string workspace, string repository, CancellationToken cancellationToken)
        {
            string publish = Path.Combine(workspace, "publish");
            await _run(options.DotnetPath, BuildArguments(options, project, workspace),
                repository, options.Timeout, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            string archive = Path.Combine(workspace, options.Module + ".ccm");
            await Task.Run(() => CreateArchive(options, publish, archive), cancellationToken);
            return archive;
        }

        private static void CreateArchive(UnityCloudCodeDeploymentOptions options, string publish, string archive)
        {
            if (!File.Exists(Path.Combine(publish, options.Module + ".dll")) ||
                !File.Exists(Path.Combine(publish, options.Module + ".deps.json")))
            {
                throw new InvalidOperationException("Build did not produce the expected module artifacts.");
            }
            ZipFile.CreateFromDirectory(publish, archive);
            if (new FileInfo(archive).Length > UnityCloudCodeDeploymentOptions.MaximumArchiveBytes)
            {
                throw new InvalidOperationException("Module archive exceeds the Cloud Code 10 MB limit.");
            }
        }

        private async Task DeployAndVerifyAsync(UnityCloudCodeDeploymentOptions options, string archive,
            string repository, CancellationToken cancellationToken)
        {
            await _run(options.CliPath, DeployArguments(options, archive),
                repository, options.Timeout, cancellationToken);
            string specification = await _run(options.CliPath, SpecArguments(options),
                repository, options.Timeout, cancellationToken);
            VerifySpecification(specification, options.Function);
        }

        internal static string[] BuildArguments(UnityCloudCodeDeploymentOptions options, string project,
            string workspace) => new[]
        {
            "publish", project, "-c", "Release", "-r", "linux-x64", "--self-contained", "false",
            "-p:PublishReadyToRun=true", "-p:AssemblyName=" + options.Module,
            "--artifacts-path", Path.Combine(workspace, "artifacts"), "-o", Path.Combine(workspace, "publish"),
            "--disable-build-servers", "-p:UseSharedCompilation=false", "-nodeReuse:false"
        };

        internal static string[] DeployArguments(UnityCloudCodeDeploymentOptions options, string archive)
            => new[] { "deploy", archive, "--project-id", options.ProjectId,
                "--environment-name", options.Environment, "--json" };

        internal static string[] SpecArguments(UnityCloudCodeDeploymentOptions options)
            => new[] { "cloud-code", "modules", "get-spec", options.Module, "--project-id", options.ProjectId,
                "--environment-name", options.Environment, "--json" };

        internal static void VerifySpecification(string json, string function)
        {
            JObject spec = JObject.Parse(json);
            if (spec["paths"]?["/" + function]?["post"] == null)
            {
                throw new InvalidOperationException(
                    "The published specification does not expose the selected endpoint.");
            }
        }
    }
}
