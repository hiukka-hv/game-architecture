using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;

namespace Game.PlayerProgress.Tests
{
    public sealed class UnityCloudCodeProgressQaLookupProviderTests
    {
        [TestCase("sandbox", "source", "Observed", PlayerProgressCloudReadStatus.ObservedEmpty)]
        [TestCase("other", "source", "Observed", PlayerProgressCloudReadStatus.IdentityMismatch)]
        [TestCase("sandbox", "other", "Observed", PlayerProgressCloudReadStatus.IdentityMismatch)]
        [TestCase("sandbox", "source", "Incomplete", PlayerProgressCloudReadStatus.Incomplete)]
        [TestCase("sandbox", "source", "Denied", PlayerProgressCloudReadStatus.Incomplete)]
        public void DecodeResponse_WhenWireVaries_NeverTreatsFailureAsEmpty(string environment, string player,
            string status, PlayerProgressCloudReadStatus expected)
        {
            byte[] response = Response(environment, player, status);
            PlayerProgressCloudReadResult result = UnityCloudCodeProgressQaLookupProvider.DecodeResponse(
                UnityCloudSaveProgressSnapshotDecoderTests.Profile, response,
                UnityCloudSaveProgressSnapshotDecoderTests.Options);
            Assert.That(result.Status, Is.EqualTo(expected));
            Assert.That(result.Candidates, Is.Empty);
        }

        [TestCase("identity", PlayerProgressCloudReadStatus.StaleSession)]
        [TestCase("cancel", PlayerProgressCloudReadStatus.Canceled)]
        public async Task FetchAsync_WhenCallerChanges_RejectsLateReply(string scenario,
            PlayerProgressCloudReadStatus expected)
        {
            PlayerAuthenticationSession session = new PlayerAuthenticationSession(
                "ugs/project", "sandbox", "caller", "test.login");
            TaskCompletionSource<byte[]> completion = new TaskCompletionSource<byte[]>();
            UnityCloudCodeProgressQaLookupProvider provider = new UnityCloudCodeProgressQaLookupProvider(
                () => session, () => "caller-token", new Dispatcher(), "Lookup",
                UnityCloudSaveProgressSnapshotDecoderTests.Options, new UnityCloudSaveTimingOptions(),
                (uri, token, body, ct) =>
                {
                    Assert.That(uri.Host, Is.EqualTo("cloud-code.services.api.unity.com"));
                    Assert.That(token, Is.EqualTo("caller-token"));
                    StringAssert.Contains("source", Encoding.UTF8.GetString(body));
                    return completion.Task;
                });
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                Task<PlayerProgressCloudReadResult> fetch = provider.FetchAsync("source", cancellation.Token);
                if (scenario == "identity")
                {
                    session = null;
                }
                else
                {
                    cancellation.Cancel();
                }
                completion.SetResult(Response("sandbox", "source", "Observed"));
                Assert.That((await fetch).Status, Is.EqualTo(expected));
            }
            await provider.CloseAsync();
            await provider.CloseAsync();
        }

        [TestCase("")]
        [TestCase("../Lookup")]
        [TestCase("loókup")]
        public void Constructor_WhenScriptNameInvalid_RejectsDirectAdapterUse(string name)
        {
            Assert.Throws<InvalidOperationException>(() => new UnityCloudCodeProgressQaLookupProvider(
                () => null, () => null, new Dispatcher(), name,
                UnityCloudSaveProgressSnapshotDecoderTests.Options, new UnityCloudSaveTimingOptions()));
        }

        [Test]
        public async Task FetchAsync_WhenModuleConfigured_UsesModuleEndpointAndPlayerIdParameter()
        {
            PlayerAuthenticationSession session = new PlayerAuthenticationSession(
                "ugs/project", "sandbox", "caller", "test.login");
            UnityCloudCodeProgressQaLookupProvider provider = new UnityCloudCodeProgressQaLookupProvider(
                () => session, () => "caller-token", new Dispatcher(), "PlayerProgressQa",
                UnityCloudSaveProgressSnapshotDecoderTests.Options, new UnityCloudSaveTimingOptions(),
                (uri, token, body, cancellation) =>
                {
                    Assert.That(uri.AbsolutePath,
                        Is.EqualTo("/v1/projects/project/modules/PlayerProgressQa/Lookup"));
                    Assert.That(Encoding.UTF8.GetString(body), Is.EqualTo("{\"params\":{\"playerId\":\"source\"}}"));
                    return Task.FromResult(Response("sandbox", "source", "Observed"));
                }, "Lookup");
            try
            {
                Assert.That((await provider.FetchAsync("source", CancellationToken.None)).Status,
                    Is.EqualTo(PlayerProgressCloudReadStatus.ObservedEmpty));
            }
            finally
            {
                await provider.CloseAsync();
            }
        }

        private static byte[] Response(string environment, string player, string status)
            => Encoding.UTF8.GetBytes("{\"output\":{\"version\":1,\"projectId\":\"project\"," +
                "\"environmentId\":\"" + environment + "\",\"playerId\":\"" + player + "\",\"status\":\"" +
                status + "\",\"entries\":[]}}");

        private sealed class Dispatcher : IMainThreadDispatcher
        {
            public bool IsMainThread => true;
            public bool TryPost(Action action)
            {
                action();
                return true;
            }
            public void Post(Action action) => action();
            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                action();
                return Task.CompletedTask;
            }
            public Task<T> InvokeAsync<T>(Func<T> function, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(function());
            }
        }
    }
}
