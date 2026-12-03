using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent.Analytics.Consent;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityArchitect.Systems.Privacy;

namespace Game.Tests.Persistent.Analytics
{
    public sealed class AnalyticsConsentRequirementTests
    {
        [Test]
        public async Task EnsureDecision_WhenPrivacyIsOptional_Completes()
        {
            var requirement = new AnalyticsConsentRequirement();
            await requirement.InitializeAsync();

            await requirement.EnsureDecisionAsync();

            Assert.That(requirement.IsEnabled, Is.False);
            Assert.That(requirement.IsVisible, Is.False);
            await requirement.ShutdownAsync();
        }

        [UnityTest]
        [Timeout(5000)]
        public IEnumerator Grant_WhenDecisionIsUnknown_CompletesAndHides()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var privacy = new FakePrivacyConsentService();
                var requirement = new AnalyticsConsentRequirement(
                    "analytics",
                    privacy,
                    privacy);
                await requirement.InitializeAsync();

                UniTask waitTask = requirement.EnsureDecisionAsync();
                Assert.That(requirement.IsVisible, Is.True);

                await requirement.GrantAsync();
                await waitTask;

                Assert.That(
                    privacy.Status,
                    Is.EqualTo(PrivacyConsentStatus.Granted));
                Assert.That(requirement.IsVisible, Is.False);
                await requirement.ShutdownAsync();
            });
        }

        [UnityTest]
        [Timeout(5000)]
        public IEnumerator Grant_WhenObserverThrows_StillCompletes()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var privacy = new FakePrivacyConsentService();
                var requirement = new AnalyticsConsentRequirement("analytics", privacy, privacy);
                await requirement.InitializeAsync();

                UniTask waitTask = requirement.EnsureDecisionAsync();
                requirement.Changed += () => throw new InvalidOperationException("controlled observer");
                LogAssert.ignoreFailingMessages = true;
                try
                {
                    await requirement.GrantAsync();
                    await waitTask;
                }
                finally
                {
                    LogAssert.ignoreFailingMessages = false;
                }

                Assert.That(requirement.IsVisible, Is.False);
                await requirement.ShutdownAsync();
            });
        }

        [UnityTest]
        [Timeout(5000)]
        public IEnumerator Deny_WhenDecisionIsUnknown_CompletesAndHides()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var privacy = new FakePrivacyConsentService();
                var requirement = new AnalyticsConsentRequirement(
                    "analytics",
                    privacy,
                    privacy);
                await requirement.InitializeAsync();

                UniTask waitTask = requirement.EnsureDecisionAsync();
                await requirement.DenyAsync();
                await waitTask;

                Assert.That(
                    privacy.Status,
                    Is.EqualTo(PrivacyConsentStatus.Denied));
                Assert.That(requirement.IsVisible, Is.False);
                await requirement.ShutdownAsync();
            });
        }

        [UnityTest]
        [Timeout(5000)]
        public IEnumerator EnsureDecision_WhenCancelled_HidesAndCancels()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var privacy = new FakePrivacyConsentService();
                var requirement = new AnalyticsConsentRequirement(
                    "analytics",
                    privacy,
                    privacy);
                await requirement.InitializeAsync();
                using CancellationTokenSource cancellation =
                    new CancellationTokenSource();

                UniTask waitTask = requirement.EnsureDecisionAsync(
                    cancellation.Token);
                cancellation.Cancel();

                bool cancelled = false;
                try
                {
                    await waitTask;
                }
                catch (OperationCanceledException)
                {
                    cancelled = true;
                }

                Assert.That(cancelled, Is.True);
                Assert.That(requirement.IsVisible, Is.False);
                await requirement.ShutdownAsync();
            });
        }

        [UnityTest]
        [Timeout(5000)]
        public IEnumerator Shutdown_WhenWaiting_HidesAndCancels()
        {
            return UniTask.ToCoroutine(async () =>
            {
                var privacy = new FakePrivacyConsentService();
                var requirement = new AnalyticsConsentRequirement(
                    "analytics",
                    privacy,
                    privacy);
                await requirement.InitializeAsync();

                UniTask waitTask = requirement.EnsureDecisionAsync();
                await requirement.ShutdownAsync();

                bool cancelled = false;
                try
                {
                    await waitTask;
                }
                catch (OperationCanceledException)
                {
                    cancelled = true;
                }

                Assert.That(cancelled, Is.True);
                Assert.That(requirement.IsVisible, Is.False);
            });
        }

        private sealed class FakePrivacyConsentService :
            IPrivacyConsentService,
            IPrivacyConsentDecisionService
        {
            public PrivacyConsentStatus Status { get; private set; } =
                PrivacyConsentStatus.Unknown;

            public PrivacyConsentServiceSnapshot Current => Snapshot();

            public event Action<PrivacyConsentServiceSnapshot> Changed;

            public Task InitializeAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }

            public Task RefreshAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }

            public Task RequestConsentAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }

            public Task ShowPrivacyOptionsAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }

            public bool CanCollect(string purposeId)
            {
                return string.Equals(
                           purposeId,
                           "analytics",
                           StringComparison.Ordinal) &&
                       Status == PrivacyConsentStatus.Granted;
            }

            public Task SetConsentAsync(
                string purposeId,
                PrivacyConsentStatus status,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!string.Equals(
                        purposeId,
                        "analytics",
                        StringComparison.Ordinal))
                {
                    throw new ArgumentException(
                        "Unexpected purpose.",
                        nameof(purposeId));
                }

                Status = status;
                Changed?.Invoke(Snapshot());
                return Task.CompletedTask;
            }

            private PrivacyConsentServiceSnapshot Snapshot()
            {
                return new PrivacyConsentServiceSnapshot(
                    Status == PrivacyConsentStatus.Unknown
                        ? PrivacyConsentServiceState.Degraded
                        : PrivacyConsentServiceState.Ready,
                    new[]
                    {
                        new PrivacyConsentRecord(
                            "analytics",
                            Status,
                            DateTimeOffset.UtcNow)
                    });
            }
        }
    }
}
