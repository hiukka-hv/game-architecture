using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Advertising.Tests
{
    public sealed class AdvertisingGatewayRouterTests
    {
        [Test]
        public void Constructor_WhenLaterRouteIsInvalid_DoesNotSubscribe(
            [Values("missing", "gateway", "placement", "snapshot")] string invalidPart)
        {
            FixtureGateway first = new FixtureGateway();
            FixtureGateway second = new FixtureGateway();
            AdvertisingGatewayRoute later = Route(second, "second");

            switch (invalidPart)
            {
                case "missing":
                    later = null;
                    break;
                case "gateway":
                    later = Route(first, "second");
                    break;
                case "placement":
                    later = Route(second, "first");
                    break;
                case "snapshot":
                    second.CurrentFailure = new InvalidOperationException("snapshot failed");
                    break;
            }

            Assert.That(
                () => new AdvertisingGatewayRouter(new[] { Route(first, "first"), later }),
                Throws.Exception);

            AssertUnsubscribed(first, second);
            Assert.That(first.TotalAddCount, Is.Zero);
            Assert.That(second.TotalAddCount, Is.Zero);
        }

        [Test]
        public void Constructor_WhenSubscriptionFails_RollsBackAttemptedSubscriptions(
            [Values(0, 1)] int routeIndex,
            [Values(0, 1, 2, 3, 4)] int eventIndex,
            [Values(false, true)] bool failBeforeAttach)
        {
            FixtureGateway[] gateways = { new FixtureGateway(), new FixtureGateway() };
            IEventProbe failing = gateways[routeIndex].Probes[eventIndex];
            InvalidOperationException original = new InvalidOperationException("subscription failed");
            failing.AddFailure = original;
            failing.FailBeforeAttach = failBeforeAttach;

            Exception actual = Assert.Throws<InvalidOperationException>(
                () => new AdvertisingGatewayRouter(new[]
                {
                    Route(gateways[0], "first"),
                    Route(gateways[1], "second")
                }));

            Assert.That(actual, Is.SameAs(original));
            AssertUnsubscribed(gateways);

            for (int gatewayIndex = 0; gatewayIndex < gateways.Length; gatewayIndex++)
            {
                for (int index = 0; index < gateways[gatewayIndex].Probes.Length; index++)
                {
                    IEventProbe probe = gateways[gatewayIndex].Probes[index];
                    Assert.That(probe.RemoveCount, Is.EqualTo(probe.AddCount));
                }
            }
        }

        [Test]
        public void Constructor_WhenRollbackThrows_PreservesBothFailuresAndContinuesCleanup()
        {
            FixtureGateway first = new FixtureGateway();
            FixtureGateway second = new FixtureGateway();
            Exception original = new InvalidOperationException("subscription failed");
            Exception cleanup = new InvalidOperationException("unsubscribe failed");
            second.RevenuePaidProbe.AddFailure = original;
            first.FailureReportedProbe.RemoveFailure = cleanup;

            AggregateException actual = Assert.Throws<AggregateException>(
                () => new AdvertisingGatewayRouter(new[]
                {
                    Route(first, "first"),
                    Route(second, "second")
                }));

            Assert.That(actual.Flatten().InnerExceptions, Is.EquivalentTo(new[] { original, cleanup }));
            AssertUnsubscribed(first, second);
            Assert.That(first.ChangedProbe.RemoveCount, Is.EqualTo(1));
        }

        [Test]
        public void Constructor_WhenSourceCallsBackDuringSubscription_AllRoutesAreReady()
        {
            FixtureGateway first = new FixtureGateway();
            FixtureGateway second = new FixtureGateway();
            first.ChangedProbe.OnAdd = handler => handler(first.Current);

            using (AdvertisingGatewayRouter router = new AdvertisingGatewayRouter(new[]
            {
                Route(first, "first"),
                Route(second, "second")
            }))
            {
                Assert.That(router.Current, Is.Not.Null);
                Assert.That(first.TotalSubscriberCount, Is.EqualTo(5));
                Assert.That(second.TotalSubscriberCount, Is.EqualTo(5));
            }

            Assert.That(first.DisposeCount, Is.EqualTo(1));
            Assert.That(second.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void Dispose_WhenCleanupFails_AttemptsEveryReleaseOnlyOnce(
            [Values(false, true)] bool failUnsubscribe,
            [Values(false, true)] bool failDispose)
        {
            FixtureGateway first = new FixtureGateway();
            FixtureGateway second = new FixtureGateway();
            List<Exception> failures = new List<Exception>();

            if (failUnsubscribe)
            {
                first.FailureReportedProbe.RemoveFailure = new InvalidOperationException("unsubscribe failed");
                failures.Add(first.FailureReportedProbe.RemoveFailure);
            }

            if (failDispose)
            {
                first.DisposeFailure = new InvalidOperationException("dispose failed");
                failures.Add(first.DisposeFailure);
            }

            AdvertisingGatewayRouter router = new AdvertisingGatewayRouter(new[]
            {
                Route(first, "first"),
                Route(second, "second")
            });

            if (failures.Count > 0)
            {
                AggregateException actual = Assert.Throws<AggregateException>(() => router.Dispose());
                Assert.That(actual.Flatten().InnerExceptions, Is.EquivalentTo(failures));
            }
            else
            {
                Assert.DoesNotThrow(() => router.Dispose());
            }

            Assert.DoesNotThrow(() => router.Dispose());
            Assert.That(first.TotalSubscriberCount, Is.Zero);
            Assert.That(second.TotalSubscriberCount, Is.Zero);
            Assert.That(first.DisposeCount, Is.EqualTo(1));
            Assert.That(second.DisposeCount, Is.EqualTo(1));

            foreach (FixtureGateway gateway in new[] { first, second })
            {
                foreach (IEventProbe probe in gateway.Probes)
                {
                    Assert.That(probe.RemoveCount, Is.EqualTo(1));
                }
            }
        }

        private static void AssertUnsubscribed(params FixtureGateway[] gateways)
        {
            foreach (FixtureGateway gateway in gateways)
            {
                Assert.That(gateway.TotalSubscriberCount, Is.Zero);
                Assert.That(gateway.DisposeCount, Is.Zero, "Construction must not dispose borrowed gateways.");
            }
        }

        private static AdvertisingGatewayRoute Route(IAdvertisingGateway gateway, string placementId)
        {
            return new AdvertisingGatewayRoute(gateway, new[]
            {
                new AdvertisingPlacementDefinition(
                    placementId, "interstitial", AdvertisingBehavior.Fullscreen, false, TimeSpan.Zero, 0)
            });
        }

        private sealed class FixtureGateway : IAdvertisingGateway
        {
            public Exception CurrentFailure { get; set; }
            public Exception DisposeFailure { get; set; }
            public int DisposeCount { get; private set; }

            public AdvertisingGatewaySnapshot Current => CurrentFailure == null
                ? AdvertisingGatewaySnapshot.Uninitialized()
                : throw CurrentFailure;

            public readonly EventProbe<Action<AdvertisingGatewaySnapshot>> ChangedProbe =
                new EventProbe<Action<AdvertisingGatewaySnapshot>>();

            public event Action<AdvertisingGatewaySnapshot> Changed
            {
                add
                {
                    ChangedProbe.Add(value);
                }
                remove
                {
                    ChangedProbe.Remove(value);
                }
            }

            public readonly EventProbe<Action<AdvertisingImpression>> ImpressionRecordedProbe =
                new EventProbe<Action<AdvertisingImpression>>();

            public event Action<AdvertisingImpression> ImpressionRecorded
            {
                add
                {
                    ImpressionRecordedProbe.Add(value);
                }
                remove
                {
                    ImpressionRecordedProbe.Remove(value);
                }
            }

            public readonly EventProbe<Action<AdvertisingClick>> ClickRecordedProbe =
                new EventProbe<Action<AdvertisingClick>>();

            public event Action<AdvertisingClick> ClickRecorded
            {
                add
                {
                    ClickRecordedProbe.Add(value);
                }
                remove
                {
                    ClickRecordedProbe.Remove(value);
                }
            }

            public readonly EventProbe<Action<AdvertisingRevenue>> RevenuePaidProbe =
                new EventProbe<Action<AdvertisingRevenue>>();

            public event Action<AdvertisingRevenue> RevenuePaid
            {
                add
                {
                    RevenuePaidProbe.Add(value);
                }
                remove
                {
                    RevenuePaidProbe.Remove(value);
                }
            }

            public readonly EventProbe<Action<AdvertisingFailure>> FailureReportedProbe =
                new EventProbe<Action<AdvertisingFailure>>();

            public event Action<AdvertisingFailure> FailureReported
            {
                add
                {
                    FailureReportedProbe.Add(value);
                }
                remove
                {
                    FailureReportedProbe.Remove(value);
                }
            }
            public IEventProbe[] Probes => new IEventProbe[]
                {
                    ChangedProbe,
                    ImpressionRecordedProbe,
                    ClickRecordedProbe,
                    RevenuePaidProbe,
                    FailureReportedProbe
                };

            public int TotalSubscriberCount => Count(probe => probe.SubscriberCount);
            public int TotalAddCount => Count(probe => probe.AddCount);

            private int Count(Func<IEventProbe, int> selector)
            {
                int count = 0;

                foreach (IEventProbe probe in Probes)
                {
                    count += selector(probe);
                }

                return count;
            }

            public Task InitializeAsync(
                IReadOnlyList<AdvertisingPlacementDefinition> placements,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task<AdvertisingOperationResult> PreloadAsync(
                string placementId, CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task<AdvertisingShowResult> ShowAsync(
                AdvertisingShowRequest request, CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
                string placementId, bool visible, CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task<AdvertisingOperationResult> DestroyDisplayAsync(
                string placementId, CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public void Dispose()
            {
                DisposeCount++;

                if (DisposeFailure != null)
                {
                    throw DisposeFailure;
                }
            }
        }

        private interface IEventProbe
        {
            int SubscriberCount { get; }
            int AddCount { get; }
            int RemoveCount { get; }
            bool FailBeforeAttach { get; set; }
            Exception AddFailure { get; set; }
            Exception RemoveFailure { get; set; }
        }

        private sealed class EventProbe<T> : IEventProbe where T : Delegate
        {
            private readonly List<T> _handlers = new List<T>();

            public int SubscriberCount => _handlers.Count;
            public int AddCount { get; private set; }
            public int RemoveCount { get; private set; }
            public bool FailBeforeAttach { get; set; }
            public Exception AddFailure { get; set; }
            public Exception RemoveFailure { get; set; }
            public Action<T> OnAdd { get; set; }

            public void Add(T handler)
            {
                AddCount++;

                if (!FailBeforeAttach)
                {
                    _handlers.Add(handler);
                    OnAdd?.Invoke(handler);
                }

                if (AddFailure != null)
                {
                    throw AddFailure;
                }

                if (FailBeforeAttach)
                {
                    _handlers.Add(handler);
                }
            }

            public void Remove(T handler)
            {
                RemoveCount++;
                _handlers.Remove(handler);

                if (RemoveFailure != null)
                {
                    throw RemoveFailure;
                }
            }
        }
    }
}
