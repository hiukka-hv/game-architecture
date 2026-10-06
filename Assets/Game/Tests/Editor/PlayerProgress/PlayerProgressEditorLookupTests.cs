using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Editor;
using Game.Persistent;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;

namespace Game.PlayerProgress.Tests
{
    public sealed class PlayerProgressEditorLookupTests
    {
        private ControlledCloud _cloud;
        private ControlledProvider _provider;
        private PlayerProgressEditorLookupController _controller;

        [SetUp]
        public void SetUp()
        {
            _cloud = ScriptableObject.CreateInstance<ControlledCloud>();
            _provider = new ControlledProvider();
            _controller = new PlayerProgressEditorLookupController(new Dispatcher());
        }

        [TearDown]
        public void TearDown()
        {
            _controller.Dispose();
            _provider.Dispose();
            UnityEngine.Object.DestroyImmediate(_cloud);
        }

        [Test]
        public async Task FetchAsync_WhenAlternateProviderRegistered_UsesItsCompleteSnapshot()
        {
            using (PlayerProgressEditorLookupRegistry registry = new PlayerProgressEditorLookupRegistry(
                new[] { _provider }))
            {
                Task fetching = _controller.FetchAsync(registry.Resolve(_cloud), _cloud, "other-player");
                _provider.Complete("other-player");
                await fetching;
                Assert.That(_controller.Result.Profile.Authority, Is.EqualTo("controlled-provider"));
                Assert.That(_controller.Result.Candidates[0].Snapshot.Sections.Count, Is.EqualTo(2));
                Assert.That(_controller.Result.Candidates[0].Snapshot.Sections[1].CopyPayload(),
                    Is.EqualTo(new byte[] { 3, 4 }));
                Assert.That(_controller.Error, Is.Null);
            }
        }

        [Test]
        public async Task FetchAsync_WhenContextChanges_DropsLateResultAndWaitsForCleanup()
        {
            Task fetching = _controller.FetchAsync(_provider, _cloud, "source");
            _controller.SelectContext("different-environment");
            Assert.That(_provider.Token.IsCancellationRequested, Is.True);
            Assert.That(_controller.IsBusy, Is.True);
            Assert.Throws<InvalidOperationException>(() => _controller.FetchAsync(_provider, _cloud, "next"));
            _provider.Complete("source");
            await fetching;
            Assert.That(_controller.Result, Is.Null);
            Assert.That(_controller.IsBusy, Is.False);
        }

        [Test]
        public async Task FetchAsync_WhenProviderReturnsWrongIdentity_RejectsWithoutPreview()
        {
            Task fetching = _controller.FetchAsync(_provider, _cloud, "source");
            _provider.Complete("different-player");
            await fetching;
            Assert.That(_controller.Result, Is.Null);
            Assert.That(_controller.Error, Does.Contain("Lookup failed"));
        }

        [Test]
        public async Task FetchAsync_WhenProviderFails_DoesNotDisplayCredentialBearingError()
        {
            Task fetching = _controller.FetchAsync(_provider, _cloud, "source");
            _provider.Gate.SetException(new InvalidOperationException("secret-token-response-body"));
            await fetching;
            Assert.That(_controller.Error, Does.Not.Contain("secret"));
            Assert.That(_controller.Result, Is.Null);
        }

        [Test]
        public async Task Dispose_WhenRequestPending_CancelsAndSuppressesLateResult()
        {
            Task fetching = _controller.FetchAsync(_provider, _cloud, "source");
            _controller.Dispose();
            _controller.Dispose();
            Assert.That(_provider.Token.IsCancellationRequested, Is.True);
            _provider.Complete("source");
            await fetching;
            Assert.That(_controller.Result, Is.Null);
            Assert.Throws<InvalidOperationException>(() => _controller.FetchAsync(_provider, _cloud, "source"));
        }

        [TestCase("")]
        [TestCase(" source")]
        [TestCase("source ")]
        public void FetchAsync_WhenPlayerIdInvalid_RejectsBeforeProviderAccess(string playerId)
        {
            Assert.Throws<ArgumentException>(() => _controller.FetchAsync(_provider, _cloud, playerId));
            Assert.That(_provider.Calls, Is.Zero);
        }

        [Test]
        public void Resolve_WhenTwoProvidersSupportCloud_ReportsAmbiguity()
        {
            using (PlayerProgressEditorLookupRegistry registry = new PlayerProgressEditorLookupRegistry(
                new[] { _provider, new ControlledProvider() }))
            {
                Assert.Throws<InvalidOperationException>(() => registry.Resolve(_cloud));
                Assert.That(registry.Resolve(null), Is.Null);
            }
        }

        [Test]
        public void FetchAsync_WhenProviderUnavailable_RejectsBeforeRequest()
        {
            _provider.UnavailableReason = "Configure access.";
            Assert.Throws<InvalidOperationException>(() => _controller.FetchAsync(_provider, _cloud, "source"));
            Assert.That(_provider.Calls, Is.Zero);
        }

        private sealed class ControlledCloud : PlayerProgressCloudConfig
        {
            public override string CloudId => "controlled-cloud";
            public override bool SupportsLogin(string providerId) => false;
            public override PlayerCloudRuntime CreateRuntime(string hostId, IMainThreadDispatcher dispatcher)
                => throw new NotSupportedException("Editor lookup proof does not construct an authentication runtime.");
        }

        private sealed class ControlledProvider : IPlayerProgressEditorLookupProvider
        {
            internal readonly TaskCompletionSource<PlayerProgressCloudReadResult> Gate =
                new TaskCompletionSource<PlayerProgressCloudReadResult>();
            internal CancellationToken Token;
            internal int Calls;
            public string ContextId => "controlled-environment";
            public string UnavailableReason { get; set; }
            public bool Supports(PlayerProgressCloudConfig cloud) => cloud is ControlledCloud;
            public void DrawSettings(PlayerProgressCloudConfig cloud)
            {
            }
            public void Dispose()
            {
            }
            public Task<PlayerProgressCloudReadResult> FetchAsync(PlayerProgressCloudConfig cloud, string playerId,
                IMainThreadDispatcher dispatcher, CancellationToken cancellationToken)
            {
                Calls++;
                Token = cancellationToken;
                return Gate.Task;
            }
            internal void Complete(string playerId)
            {
                PlayerProgressProfile profile = new PlayerProgressProfile("controlled-environment",
                    "controlled-provider", playerId, PlayerProgressProfileKind.Player);
                PlayerProgressSnapshot snapshot = new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"),
                    new[] { new PlayerProgressSection("mission", 1, new byte[] { 1, 2 }),
                        new PlayerProgressSection("settings", 1, new byte[] { 3, 4 }) });
                PlayerProgressCloudReference reference = new PlayerProgressCloudReference(profile.StorageKey,
                    Guid.NewGuid().ToString("N"), snapshot.Id, new string('a', 64), "test-lock");
                Gate.SetResult(new PlayerProgressCloudReadResult(profile,
                    PlayerProgressCloudReadStatus.ObservedCandidates,
                    new[] { new PlayerProgressCloudCandidate(reference, Guid.NewGuid().ToString("N"), snapshot,
                        Array.Empty<PlayerProgressCloudReference>(), Array.Empty<PlayerProgressCloudReference>()) }));
            }
        }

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
            public Task<TResult> InvokeAsync<TResult>(Func<TResult> action,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(action());
            }
        }
    }
}
