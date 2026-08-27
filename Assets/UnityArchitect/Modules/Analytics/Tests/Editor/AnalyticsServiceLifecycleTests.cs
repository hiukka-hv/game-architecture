using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    [TestFixture]
    public sealed class AnalyticsServiceLifecycleTests
    {
        [Test]
        public async Task InitializeAsync_WhenCalledConcurrently_InitializesOnce()
        {
            var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);

            Task first = service.InitializeAsync();
            Task second = service.InitializeAsync();

            await Task.WhenAll(first, second);

            Assert.That(provider.InitializeCount, Is.EqualTo(1));
            Assert.That(service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Ready));
        }

        [Test]
        public async Task InitializeAsync_WhenCallerCancels_OwnedWorkContinues()
        {
            var provider = new LifecycleAnalyticsProvider
            {
                BlockInitialization = true
            };
            using var service = CreateService(provider);
            using var callerCancellation = new CancellationTokenSource();

            Task first = service.InitializeAsync(callerCancellation.Token);
            await provider.WaitForInitializationStartedAsync();
            callerCancellation.Cancel();

            OperationCanceledException cancellation = null;
            try
            {
                await first;
            }
            catch (OperationCanceledException exception)
            {
                cancellation = exception;
            }

            Assert.That(cancellation, Is.Not.Null);

            provider.ReleaseInitialization();
            await service.InitializeAsync();

            Assert.That(provider.InitializeCount, Is.EqualTo(1));
            Assert.That(service.Current.IsInitialized, Is.True);
        }

        [Test]
        public async Task SetCollectionEnabledAsync_WhenProviderFails_RetryConverges()
        {
            var provider = new LifecycleAnalyticsProvider
            {
                CollectionChangeFailuresRemaining = 1
            };
            using var service = CreateService(provider);
            await service.InitializeAsync();

            InvalidOperationException failure = null;
            try
            {
                await service.SetCollectionEnabledAsync(false);
            }
            catch (InvalidOperationException exception)
            {
                failure = exception;
            }

            Assert.That(failure, Is.Not.Null);

            Assert.That(service.Current.CollectionEnabled, Is.False);
            Assert.That(service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Degraded));
            Assert.That(service.Current.LastError, Is.Not.Empty);

            await service.SetCollectionEnabledAsync(false);

            Assert.That(provider.CollectionStates,
                Is.EqualTo(new[] { true, false, false }));
            Assert.That(service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Ready));
            Assert.That(service.Current.CollectionEnabled, Is.False);
        }

        [Test]
        public async Task SetUserProperties_WhenDuplicate_RejectsWholeBatch()
        {
            var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);

            Assert.Throws<ArgumentException>(
                () => service.SetUserProperties(
                    new[]
                    {
                        AnalyticsUserProperty.Set(
                            "player_level",
                            AnalyticsValue.FromInteger(1)),
                        AnalyticsUserProperty.Set(
                            "player_level",
                            AnalyticsValue.FromInteger(2))
                    }));

            Assert.That(service.Current.PendingUserPropertyCount, Is.Zero);
            await service.InitializeAsync();
            Assert.That(provider.AppliedUserProperties, Is.Empty);
        }

        [Test]
        public async Task ClearUserProperty_WhenLatestBeforeInitialization_AppliesClear()
        {
            var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);

            service.SetUserProperty(
                "player_level",
                AnalyticsValue.FromInteger(8));
            service.ClearUserProperty("player_level");

            await service.InitializeAsync();

            Assert.That(provider.AppliedUserProperties.Count, Is.EqualTo(1));
            Assert.That(provider.AppliedUserProperties[0].Name,
                Is.EqualTo("player_level"));
            Assert.That(provider.AppliedUserProperties[0].HasValue, Is.False);
        }

        [Test]
        public async Task UserPropertySource_WhenFailureRaised_RecordsDegradedState()
        {
            var provider = new LifecycleAnalyticsProvider();
            var source = new ManualAnalyticsUserPropertySource();
            using var service = CreateService(
                provider,
                userPropertySource: source);
            await service.InitializeAsync();

            source.RaiseFailure(
                new InvalidOperationException("Variable conversion failed."));

            Assert.That(service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Degraded));
            Assert.That(service.Current.LastError,
                Does.Contain("Variable conversion failed"));
        }

        [Test]
        public void Changed_WhenOneObserverFails_OtherObserversStillRun()
        {
            var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            int notificationCount = 0;
            service.Changed += _ => throw new InvalidOperationException();
            service.Changed += _ => notificationCount++;

            Assert.DoesNotThrow(() => service.Track("safe_notification"));

            Assert.That(notificationCount, Is.EqualTo(1));
            Assert.That(service.Current.PendingEventCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Dispose_WhenInitializationIsRunning_CancelsLifetime()
        {
            var provider = new LifecycleAnalyticsProvider
            {
                BlockInitialization = true
            };
            var service = CreateService(provider);
            Task initialization = service.InitializeAsync();
            await provider.WaitForInitializationStartedAsync();

            service.Dispose();

            OperationCanceledException cancellation = null;
            try
            {
                await initialization;
            }
            catch (OperationCanceledException exception)
            {
                cancellation = exception;
            }

            Assert.That(cancellation, Is.Not.Null);
            Assert.That(service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Disposed));
        }

        [Test]
        public void Dispose_WhenRepeated_IsIdempotentAndRejectsMutation()
        {
            var provider = new LifecycleAnalyticsProvider();
            var service = CreateService(provider);

            Assert.DoesNotThrow(service.Dispose);
            Assert.DoesNotThrow(service.Dispose);

            Assert.That(service.Current.State,
                Is.EqualTo(AnalyticsServiceState.Disposed));
            Assert.Throws<ObjectDisposedException>(
                () => service.Track("after_dispose"));
            Assert.Throws<ObjectDisposedException>(
                () => service.SetDefaultProperties(null));
            Assert.Throws<ObjectDisposedException>(
                () => service.SetUserProperty(
                    "player_level",
                    AnalyticsValue.FromInteger(1)));
            Assert.Throws<ObjectDisposedException>(
                () => service.FlushAsync());
            Assert.Throws<ObjectDisposedException>(
                () => service.InitializeAsync());
            Assert.Throws<ObjectDisposedException>(
                () => service.SetCollectionEnabledAsync(false));
        }

        private static AnalyticsService CreateService(
            LifecycleAnalyticsProvider provider,
            IAnalyticsUserPropertySource userPropertySource = null)
        {
            return new AnalyticsService(
                provider,
                new AnalyticsOptions(queueCapacity: 8, batchSize: 4),
                userPropertySource: userPropertySource);
        }

        private sealed class LifecycleAnalyticsProvider : IAnalyticsProvider
        {
            private readonly SemaphoreSlim _initializationRelease =
                new SemaphoreSlim(0, 1);
            private readonly TaskCompletionSource<bool> _initializationStarted =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            private bool _disposed;

            public bool BlockInitialization { get; set; }
            public int CollectionChangeFailuresRemaining { get; set; }
            public int InitializeCount { get; private set; }

            public List<bool> CollectionStates { get; } = new List<bool>();
            public List<AnalyticsUserProperty> AppliedUserProperties { get; } =
                new List<AnalyticsUserProperty>();

            public void ValidateEvent(AnalyticsEvent analyticsEvent)
            {
                if (analyticsEvent == null)
                {
                    throw new ArgumentNullException(nameof(analyticsEvent));
                }
            }

            public void ValidateUserProperty(AnalyticsUserProperty property)
            {
                if (string.IsNullOrWhiteSpace(property.Name))
                {
                    throw new ArgumentException(
                        "User Property name is required.",
                        nameof(property));
                }
            }

            public async Task InitializeAsync(
                bool collectionEnabled,
                CancellationToken cancellationToken = default)
            {
                ThrowIfDisposed();
                InitializeCount++;
                CollectionStates.Add(collectionEnabled);
                _initializationStarted.TrySetResult(true);

                if (BlockInitialization)
                {
                    await _initializationRelease
                        .WaitAsync(cancellationToken)
                        .ConfigureAwait(false);
                }
            }

            public Task SetCollectionEnabledAsync(
                bool enabled,
                CancellationToken cancellationToken = default)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                CollectionStates.Add(enabled);

                if (CollectionChangeFailuresRemaining > 0)
                {
                    CollectionChangeFailuresRemaining--;
                    throw new InvalidOperationException(
                        "Collection state change failed.");
                }

                return Task.CompletedTask;
            }

            public Task SendBatchAsync(
                IReadOnlyList<AnalyticsEvent> events,
                CancellationToken cancellationToken = default)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }

            public Task ApplyUserPropertiesAsync(
                IReadOnlyList<AnalyticsUserProperty> properties,
                CancellationToken cancellationToken = default)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();

                for (int index = 0; index < properties.Count; index++)
                {
                    AppliedUserProperties.Add(properties[index]);
                }

                return Task.CompletedTask;
            }

            public Task FlushAsync(
                CancellationToken cancellationToken = default)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }

            public async Task WaitForInitializationStartedAsync()
            {
                Task completed = await Task.WhenAny(
                    _initializationStarted.Task,
                    Task.Delay(TimeSpan.FromSeconds(5)));

                if (!ReferenceEquals(
                        completed,
                        _initializationStarted.Task))
                {
                    Assert.Fail(
                        "Timed out waiting for Analytics initialization.");
                }
            }

            public void ReleaseInitialization()
            {
                _initializationRelease.Release();
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _initializationRelease.Dispose();
            }

            private void ThrowIfDisposed()
            {
                if (_disposed)
                {
                    throw new ObjectDisposedException(
                        nameof(LifecycleAnalyticsProvider));
                }
            }
        }
    }
}
