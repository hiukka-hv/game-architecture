using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    public sealed class AnalyticsServiceConstructionTests
    {
        [Test]
        public void Constructor_DuplicateInitialProperties_RejectsBeforeSubscription()
        {
            var provider = new FixtureProvider();
            var sources = new FixtureSources
            {
                InitialProperties = new[]
                {
                    AnalyticsUserProperty.Set("language", AnalyticsValue.FromString("en")),
                    AnalyticsUserProperty.Set(" language ", AnalyticsValue.FromString("vi"))
                }
            };

            Assert.Throws<ArgumentException>(() => CreateService(provider, sources));
            AssertReleased(provider, sources);
            foreach (IEventProbe probe in sources.Probes)
            {
                Assert.That(probe.AddCount, Is.Zero);
            }
        }

        [Test]
        public void Constructor_WhenInitialPropertiesFail_DoesNotSubscribe(
            [Values(false, true)] bool failProviderValidation)
        {
            FixtureProvider provider = new FixtureProvider();
            FixtureSources sources = new FixtureSources();
            Exception original = new InvalidOperationException("initial properties failed");

            if (failProviderValidation)
            {
                provider.ValidationFailure = original;
            }
            else
            {
                sources.CurrentFailure = original;
            }

            Exception actual = Assert.Throws<InvalidOperationException>(() => CreateService(provider, sources));

            Assert.That(actual, Is.SameAs(original));
            AssertReleased(provider, sources);

            foreach (IEventProbe probe in sources.Probes)
            {
                Assert.That(probe.AddCount, Is.Zero);
            }
        }

        [Test]
        public void Constructor_WhenSubscriptionFails_RollsBackAttemptedSubscriptions(
            [Values(0, 1, 2, 3)] int eventIndex,
            [Values(false, true)] bool failBeforeAttach,
            [Values(false, true)] bool collectionEnabled)
        {
            FixtureProvider provider = new FixtureProvider();
            FixtureSources sources = new FixtureSources();
            Exception original = new InvalidOperationException("subscription failed");
            sources.Probes[eventIndex].AddFailure = original;
            sources.Probes[eventIndex].FailBeforeAttach = failBeforeAttach;

            Exception actual = Assert.Throws<InvalidOperationException>(
                () => CreateService(provider, sources, collectionEnabled));

            Assert.That(actual, Is.SameAs(original));
            AssertReleased(provider, sources);

            foreach (IEventProbe probe in sources.Probes)
            {
                Assert.That(probe.RemoveCount, Is.EqualTo(probe.AddCount));
            }
        }

        [Test]
        public void Constructor_WhenRollbackThrows_PreservesBothFailuresAndContinuesCleanup()
        {
            FixtureProvider provider = new FixtureProvider();
            FixtureSources sources = new FixtureSources();
            Exception original = new InvalidOperationException("subscription failed");
            Exception cleanup = new InvalidOperationException("unsubscribe failed");
            sources.RequestedProbe.AddFailure = original;
            sources.FailedProbe.RemoveFailure = cleanup;

            AggregateException actual = Assert.Throws<AggregateException>(() => CreateService(provider, sources));

            Assert.That(actual.Flatten().InnerExceptions, Is.EquivalentTo(new[] { original, cleanup }));
            AssertReleased(provider, sources);
            Assert.That(sources.FlushRequestedProbe.RemoveCount, Is.EqualTo(1));
        }

        [Test]
        public void Constructor_WhenSourceCallsBackDuringSubscription_SnapshotIsReady()
        {
            FixtureProvider provider = new FixtureProvider();
            FixtureSources sources = new FixtureSources();
            sources.FailedProbe.OnAdd = handler => handler(new InvalidOperationException("source failed"));

            using (AnalyticsService service = CreateService(provider, sources))
            {
                Assert.That(service.Current, Is.Not.Null);
                Assert.That(service.Current.LastError, Does.Contain("source failed"));
            }

            AssertReleased(provider, sources);
        }

        [Test]
        public async Task Constructor_WithValidSources_PreservesInitialPropertiesAndEventDelivery()
        {
            FixtureProvider provider = new FixtureProvider();
            FixtureSources sources = new FixtureSources();

            using (AnalyticsService service = CreateService(provider, sources))
            {
                foreach (IEventProbe probe in sources.Probes)
                {
                    Assert.That(probe.SubscriberCount, Is.EqualTo(1));
                }

                service.Track("startup");
                await service.InitializeAsync();
                await service.FlushAsync();
                Assert.That(provider.Properties, Does.Contain(sources.Current[0]));
                Assert.That(provider.SentCount, Is.EqualTo(1));
            }

            AssertReleased(provider, sources);
        }

        [Test]
        public void Dispose_WhenUnsubscribeThrows_ReleasesOtherSourcesAndIsIdempotent()
        {
            FixtureProvider provider = new FixtureProvider();
            FixtureSources sources = new FixtureSources();
            AnalyticsService service = CreateService(provider, sources);
            Exception cleanup = new InvalidOperationException("unsubscribe failed");
            sources.FailedProbe.RemoveFailure = cleanup;

            AggregateException actual = Assert.Throws<AggregateException>(() => service.Dispose());

            Assert.That(actual.Flatten().InnerExceptions, Is.EquivalentTo(new[] { cleanup }));
            Assert.DoesNotThrow(() => service.Dispose());
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Disposed));
            AssertReleased(provider, sources);

            foreach (IEventProbe probe in sources.Probes)
            {
                Assert.That(probe.RemoveCount, Is.EqualTo(1));
            }
        }

        private static AnalyticsService CreateService(
            FixtureProvider provider, FixtureSources sources, bool collectionEnabled = true)
        {
            return new AnalyticsService(
                provider, new AnalyticsOptions(collectionEnabled), sources, sources, sources);
        }

        private static void AssertReleased(FixtureProvider provider, FixtureSources sources)
        {
            Assert.That(provider.DisposeCount, Is.Zero, "The composition owns the Analytics provider.");

            foreach (IEventProbe probe in sources.Probes)
            {
                Assert.That(probe.SubscriberCount, Is.Zero);
            }
        }

        private sealed class FixtureSources :
            IAnalyticsFlushTrigger,
            IAnalyticsUserPropertySource,
            IAnalyticsEventSource
        {
            public Exception CurrentFailure { get; set; }

            public bool IsBackgrounded => false;

            public IReadOnlyList<AnalyticsUserProperty> InitialProperties { get; set; } =
                new[] { AnalyticsUserProperty.Set("language", AnalyticsValue.FromString("en")) };

            public IReadOnlyList<AnalyticsUserProperty> Current => CurrentFailure == null ? InitialProperties : throw CurrentFailure;

            public readonly EventProbe<Action> FlushRequestedProbe =
                new EventProbe<Action>();

            public event Action FlushRequested
            {
                add
                {
                    FlushRequestedProbe.Add(value);
                }
                remove
                {
                    FlushRequestedProbe.Remove(value);
                }
            }

            public readonly EventProbe<Action<AnalyticsUserProperty>> ChangedProbe =
                new EventProbe<Action<AnalyticsUserProperty>>();

            public event Action<AnalyticsUserProperty> Changed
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

            public readonly EventProbe<Action<Exception>> FailedProbe =
                new EventProbe<Action<Exception>>();

            public event Action<Exception> Failed
            {
                add
                {
                    FailedProbe.Add(value);
                }
                remove
                {
                    FailedProbe.Remove(value);
                }
            }

            public readonly EventProbe<Action<AnalyticsEventRequest>> RequestedProbe =
                new EventProbe<Action<AnalyticsEventRequest>>();

            public event Action<AnalyticsEventRequest> Requested
            {
                add
                {
                    RequestedProbe.Add(value);
                }
                remove
                {
                    RequestedProbe.Remove(value);
                }
            }
            public IEventProbe[] Probes => new IEventProbe[]
                {
                    FlushRequestedProbe,
                    ChangedProbe,
                    FailedProbe,
                    RequestedProbe
                };
        }

        private sealed class FixtureProvider : IAnalyticsProvider
        {
            public Exception ValidationFailure { get; set; }
            public int DisposeCount { get; private set; }
            public int SentCount { get; private set; }
            public List<AnalyticsUserProperty> Properties { get; } = new List<AnalyticsUserProperty>();

            public void ValidateEvent(AnalyticsEvent analyticsEvent)
            {
            }

            public void ValidateUserProperty(AnalyticsUserProperty property)
            {
                if (ValidationFailure != null)
                {
                    throw ValidationFailure;
                }
            }

            public Task InitializeAsync(bool collectionEnabled, CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task SetCollectionEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task SendBatchAsync(
                IReadOnlyList<AnalyticsEvent> events, CancellationToken cancellationToken = default)
            {
                SentCount += events.Count;
                return Task.CompletedTask;
            }

            public Task ApplyUserPropertiesAsync(
                IReadOnlyList<AnalyticsUserProperty> properties, CancellationToken cancellationToken = default)
            {
                Properties.AddRange(properties);
                return Task.CompletedTask;
            }

            public Task FlushAsync(CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public void Dispose()
            {
                DisposeCount++;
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
