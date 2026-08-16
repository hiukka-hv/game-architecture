using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Advertising.Tests
{
    public sealed class AdvertisingProviderExtensionResolverTests
    {
        private interface IFixtureExtension
        {
        }

        [Test]
        public void RouterReturnsOnlyTheMatchingProviderExtension()
        {
            var max = new FixtureGateway("applovin_max");
            var admob = new FixtureGateway("admob");
            using var router = new AdvertisingGatewayRouter(
                new[]
                {
                    Route(max, "test.max"),
                    Route(admob, "test.admob")
                });

            Assert.That(
                router.TryGetProviderExtension<IFixtureExtension>(
                    "admob",
                    out IFixtureExtension extension),
                Is.True);
            Assert.That(extension, Is.SameAs(admob));
            Assert.That(
                router.TryGetProviderExtension<IFixtureExtension>(
                    "unknown",
                    out _),
                Is.False);
        }

        private static AdvertisingGatewayRoute Route(
            IAdvertisingGateway gateway,
            string placementId) =>
            new(
                gateway,
                new[]
                {
                    new AdvertisingPlacementDefinition(
                        placementId,
                        "interstitial",
                        AdvertisingBehavior.Fullscreen,
                        false,
                        TimeSpan.Zero,
                        0)
                });

        private sealed class FixtureGateway :
            IAdvertisingGateway,
            IAdvertisingProviderGateway,
            IFixtureExtension
        {
            public string ProviderKey { get; }
            public AdvertisingGatewaySnapshot Current =>
                AdvertisingGatewaySnapshot.Uninitialized();

#pragma warning disable CS0067
            public event Action<AdvertisingGatewaySnapshot> Changed;
            public event Action<AdvertisingImpression> ImpressionRecorded;
            public event Action<AdvertisingClick> ClickRecorded;
            public event Action<AdvertisingRevenue> RevenuePaid;
            public event Action<AdvertisingFailure> FailureReported;
#pragma warning restore CS0067

            public FixtureGateway(string providerKey)
            {
                ProviderKey = providerKey;
            }

            public Task InitializeAsync(
                IReadOnlyList<AdvertisingPlacementDefinition> placements,
                CancellationToken cancellationToken = default) =>
                Task.CompletedTask;

            public Task<AdvertisingOperationResult> PreloadAsync(
                string placementId,
                CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();

            public Task<AdvertisingShowResult> ShowAsync(
                AdvertisingShowRequest request,
                CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();

            public Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
                string placementId,
                bool visible,
                CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();

            public Task<AdvertisingOperationResult> DestroyDisplayAsync(
                string placementId,
                CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();

            public void Dispose()
            {
            }
        }
    }
}
