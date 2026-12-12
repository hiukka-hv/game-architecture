using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Editor;
using NUnit.Framework;

namespace Game.Tests
{
    public sealed class UnityCloudCodeModuleDeploymentTests
    {
        private string _root;
        private UnityCloudCodeDeploymentOptions _options;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string project = Path.Combine(_root, UnityCloudCodeDeploymentOptions.ProjectPath);
            Directory.CreateDirectory(Path.GetDirectoryName(project));
            File.WriteAllText(project, "test project");
            _options = new UnityCloudCodeDeploymentOptions(project, project, Guid.NewGuid().ToString(),
                "sandbox", "PlayerProgressQa", "Lookup", 30);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_root, true);
            Assert.That(UnityCloudCodeModuleDeployment.IsBusy, Is.False);
        }

        [Test]
        public void ValidateArtifact_WhenUntrustedOrMissingChecksum_RejectsDownload()
        {
            Assert.Throws<InvalidOperationException>(() => UnityCloudCodeToolSetup.ValidateArtifact(
                "https://untrusted.invalid/sdk.tar.gz", new string('a', 128), true));
            Assert.Throws<InvalidOperationException>(() => UnityCloudCodeToolSetup.ValidateArtifact(
                "https://github.com/other/releases/download/tool", new string('a', 64), false));
            Assert.Throws<InvalidOperationException>(() => UnityCloudCodeToolSetup.ValidateArtifact(
                "https://builds.dotnet.microsoft.com/sdk.tar.gz", null, true));
        }

        [Test]
        public void VerifyHash_WhenDownloadCorrupt_RejectsInstallation()
        {
            string file = Path.Combine(_root, "download");
            File.WriteAllText(file, "corrupt");
            Assert.Throws<InvalidOperationException>(() =>
                UnityCloudCodeToolSetup.VerifyHash(file, new string('0', 64), false));
        }

        [Test]
        public void FindExecutable_WhenExplicitPathExists_PreservesUserSelection()
        {
            Assert.That(UnityCloudCodeToolSetup.FindExecutable(_options.DotnetPath, "dotnet"),
                Is.EqualTo(_options.DotnetPath));
        }

        [Test]
        public async Task PrepareAsync_WhenCanceled_DoesNotInstallAndReleasesBusyState()
        {
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                await AsyncAssert.CatchAsync<OperationCanceledException>(async () =>
                    await new UnityCloudCodeToolSetup().PrepareAsync(null, null, true, _ => { }, cancellation.Token).ConfigureAwait(false));
                Assert.That(UnityCloudCodeToolSetup.IsBusy, Is.False);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task RunAsync_WhenBuildSucceeds_DeploysOnlyWhenRequestedAndCleansWorkspace(bool deploy)
        {
            List<string[]> calls = new List<string[]>();
            string workspace = null;
            UnityCloudCodeModuleDeployment service = new UnityCloudCodeModuleDeployment(
                (executable, arguments, directory, timeout, cancellation) =>
                {
                    string[] args = arguments.ToArray();
                    calls.Add(args);
                    if (args[0] == "publish")
                    {
                        string publish = args[Array.IndexOf(args, "-o") + 1];
                        workspace = Path.GetDirectoryName(publish);
                        Directory.CreateDirectory(publish);
                        File.WriteAllText(Path.Combine(publish, "PlayerProgressQa.dll"), "assembly");
                        File.WriteAllText(Path.Combine(publish, "PlayerProgressQa.deps.json"), "{}");
                    }
                    if (args[0] == "deploy")
                    {
                        Assert.That(File.Exists(args[1]), Is.True);
                        Assert.That(args, Does.Not.Contain("--reconcile"));
                        Assert.That(args, Does.Contain(_options.ProjectId));
                        Assert.That(args, Does.Contain("sandbox"));
                    }
                    return Task.FromResult(args.Contains("get-spec")
                        ? "{\"paths\":{\"/Lookup\":{\"post\":{}}}}" : "2.0.0");
                });
            string result = await service.RunAsync(_options, deploy, _root, CancellationToken.None);
            Assert.That(calls.Count, Is.EqualTo(deploy ? 5 : 3));
            Assert.That(result, Does.Contain(deploy ? "read back" : "Nothing was deployed"));
            Assert.That(Directory.Exists(workspace), Is.False);
        }

        [Test]
        public async Task RunAsync_WhenBuildFails_ReleasesOperationWithoutCallingDeployment()
        {
            int calls = 0;
            UnityCloudCodeModuleDeployment service = new UnityCloudCodeModuleDeployment(
                (executable, arguments, directory, timeout, cancellation) =>
                {
                    calls++;
                    if (arguments[0] == "publish")
                    {
                        throw new InvalidOperationException("build failed");
                    }
                    return Task.FromResult("2.0.0");
                });
            InvalidOperationException error = await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () =>
                await service.RunAsync(_options, true, _root, CancellationToken.None).ConfigureAwait(false));
            Assert.That(error.Message, Is.EqualTo("build failed"));
            Assert.That(calls, Is.EqualTo(3));
        }

        [Test]
        public async Task RunAsync_WhenAnotherOperationIsActive_RejectsReentry()
        {
            TaskCompletionSource<string> pending = new TaskCompletionSource<string>();
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                UnityCloudCodeModuleDeployment service = new UnityCloudCodeModuleDeployment(
                    (executable, arguments, directory, timeout, token) => pending.Task);
                Task<string> first = service.RunAsync(_options, false, _root, cancellation.Token);
                Assert.That(UnityCloudCodeModuleDeployment.IsBusy, Is.True);
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () =>
                    await service.RunAsync(_options, false, _root, CancellationToken.None).ConfigureAwait(false));
                cancellation.Cancel();
                pending.SetCanceled();
                try
                {
                    await first;
                    Assert.Fail("Canceled operation completed.");
                }
                catch (OperationCanceledException)
                {
                }
            }
        }

        [TestCase("{}")]
        [TestCase("{\"paths\":{\"/Other\":{\"post\":{}}}}")]
        public void VerifySpecification_WhenEndpointMissing_RejectsSuccess(string json)
        {
            Assert.Throws<InvalidOperationException>(() =>
                UnityCloudCodeModuleDeployment.VerifySpecification(json, "Lookup"));
        }

        [Test]
        public void JoinArguments_WhenShellCharactersPresent_KeepsLiteralArguments()
        {
            Assert.That(UnityCloudCodeDeploymentProcess.JoinArguments(new[] { "a b", "$(command)", "" }),
                Is.EqualTo("\"a b\" \"$(command)\" \"\""));
            Assert.Throws<ArgumentException>(() =>
                UnityCloudCodeDeploymentProcess.JoinArguments(new[] { "invalid\nargument" }));
        }
    }
}
