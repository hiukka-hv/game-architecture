using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent;
using NUnit.Framework;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.PlayerProgress.Tests
{
    public sealed class GamePlayerProgressQaLookupTests
    {
        [TestCase("input")]
        [TestCase("context")]
        [TestCase("cancel")]
        [TestCase("shutdown")]
        public async Task FetchAsync_WhenInvalidated_DrainsAndDiscardsLateResponse(string scenario)
        {
            Provider provider = new Provider();
            GamePlayerProgressQaLookupService service = new GamePlayerProgressQaLookupService();
            service.Configure(provider);
            service.SetPlayerId("source");
            Task fetch = service.FetchAsync(default);
            Assert.That(service.IsBusy, Is.True);
            if (scenario == "input")
            {
                service.SetPlayerId("other");
            }
            if (scenario == "context")
            {
                provider.Context = "next-account";
                Assert.That(service.Result, Is.Null);
            }
            if (scenario == "cancel")
            {
                service.Cancel();
            }
            Task close = scenario == "shutdown" ? service.ShutdownAsync().AsTask() : Task.CompletedTask;
            if (scenario == "shutdown")
            {
                Assert.That(close.IsCompleted, Is.False);
            }
            Assert.Throws<InvalidOperationException>(() => service.FetchAsync(default));
            provider.Completion.SetResult(Empty("source"));
            await fetch;
            await close;
            Assert.That(service.Result, Is.Null);
            Assert.That(service.IsBusy, Is.False);
            await service.ShutdownAsync();
        }

        [TestCase("wrong")]
        [TestCase("source")]
        public async Task FetchAsync_WhenProviderCompletes_RequiresExactSourceIdentity(string subject)
        {
            Provider provider = new Provider();
            GamePlayerProgressQaLookupService service = new GamePlayerProgressQaLookupService();
            service.Configure(provider);
            service.SetPlayerId("source");
            Task fetch = service.FetchAsync(default);
            provider.Completion.SetResult(Empty(subject));
            await fetch;
            Assert.That(service.Result != null, Is.EqualTo(subject == "source"));
            await service.ShutdownAsync();
        }

        [TestCase("")]
        [TestCase(" source ")]
        public void FetchAsync_WhenInputInvalid_RejectsBeforeProviderCall(string value)
        {
            GamePlayerProgressQaLookupService service = new GamePlayerProgressQaLookupService();
            Provider provider = new Provider();
            service.Configure(provider);
            service.SetPlayerId(value);
            Assert.Throws<ArgumentException>(() => service.FetchAsync(default));
            Assert.That(provider.Calls, Is.Zero);
        }

        [Test]
        public void FetchAsync_WhenCloudHasNoLookup_ReportsOptionalCapability()
        {
            GamePlayerProgressQaLookupService service = new GamePlayerProgressQaLookupService();
            StringAssert.Contains("no QA lookup", service.UnavailableReason);
            Assert.Throws<InvalidOperationException>(() => service.FetchAsync(default));
        }

        [TestCase(null)]
        [TestCase("provider-owned-context")]
        public async Task FetchAsync_WhenProviderNeedsNoLogin_DelegatesOnlyThePlayerId(string context)
        {
            Provider provider = new Provider { Context = context };
            GamePlayerProgressQaLookupService service = new GamePlayerProgressQaLookupService();
            service.Configure(provider);
            service.SetPlayerId("source");
            Task fetch = service.FetchAsync(default);
            Assert.That(provider.LastPlayerId, Is.EqualTo("source"));
            provider.Completion.SetResult(Empty("source"));
            await fetch;
            Assert.That(service.Result.Status, Is.EqualTo(PlayerProgressCloudReadStatus.ObservedEmpty));
            await service.ShutdownAsync();
        }

        [Test]
        public async Task FetchAsync_WhenAlreadyCanceled_DoesNotContactProviderOrReplaceObservation()
        {
            Provider provider = new Provider();
            GamePlayerProgressQaLookupService service = new GamePlayerProgressQaLookupService();
            service.Configure(provider);
            service.SetPlayerId("source");
            provider.Completion.SetResult(Empty("source"));
            await service.FetchAsync(default);
            PlayerProgressCloudReadResult original = service.Result;
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                Assert.Throws<OperationCanceledException>(() => service.FetchAsync(cancellation.Token));
            }
            Assert.That(provider.Calls, Is.EqualTo(1));
            Assert.That(service.Result, Is.SameAs(original));
            await service.ShutdownAsync();
        }

        [Test]
        public async Task ShutdownAsync_WhenRepeated_ClosesProviderOnceAfterPendingLookupDrains()
        {
            Provider provider = new Provider();
            GamePlayerProgressQaLookupService service = new GamePlayerProgressQaLookupService();
            service.Configure(provider);
            service.SetPlayerId("source");
            Task fetch = service.FetchAsync(default);
            Task first = service.ShutdownAsync().AsTask();
            Task second = service.ShutdownAsync().AsTask();
            Assert.That(provider.CloseCalls, Is.Zero);
            provider.Completion.SetResult(Empty("source"));
            await Task.WhenAll(fetch, first, second);
            await service.ShutdownAsync();
            Assert.That(provider.CloseCalls, Is.EqualTo(1));
        }

        [Test]
        public async Task FetchAsync_WhenProviderThrows_ShowsGenericFailureWithoutBackendDetails()
        {
            Provider provider = new Provider();
            GamePlayerProgressQaLookupService service = new GamePlayerProgressQaLookupService();
            service.Configure(provider);
            service.SetPlayerId("source");
            Task fetch = service.FetchAsync(default);
            provider.Completion.SetException(new InvalidOperationException("Private provider response"));
            await fetch;
            StringAssert.Contains("selected provider", service.Message);
            Assert.That(service.Message, Does.Not.Contain("endpoint"));
            Assert.That(service.Message, Does.Not.Contain("Private provider response"));
            Assert.That(service.Result, Is.Null);
            await service.ShutdownAsync();
        }

        private static PlayerProgressCloudReadResult Empty(string subject)
            => new PlayerProgressCloudReadResult(new PlayerProgressProfile("environment", "custom", subject,
                PlayerProgressProfileKind.Player), PlayerProgressCloudReadStatus.ObservedEmpty,
                Array.Empty<PlayerProgressCloudCandidate>());

        private sealed class Provider : IPlayerProgressQaLookupProvider
        {
            internal string Context = "caller";
            internal int Calls;
            internal int CloseCalls;
            internal string LastPlayerId;
            internal readonly TaskCompletionSource<PlayerProgressCloudReadResult> Completion =
                new TaskCompletionSource<PlayerProgressCloudReadResult>();
            public string ContextId => Context;
            public string UnavailableReason => string.Empty;
            public Task<PlayerProgressCloudReadResult> FetchAsync(string playerId, CancellationToken cancellationToken)
            {
                Calls++;
                LastPlayerId = playerId;
                return Completion.Task;
            }
            public Task CloseAsync()
            {
                CloseCalls++;
                return Task.CompletedTask;
            }
        }
    }
}
