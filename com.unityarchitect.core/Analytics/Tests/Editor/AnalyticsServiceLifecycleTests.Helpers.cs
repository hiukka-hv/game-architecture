using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    public sealed partial class AnalyticsServiceLifecycleTests
    {
        private sealed class DisposedRequest : AnalyticsEventRequest
        {
            public DisposedRequest()
                : base("after_dispose")
            {
            }
        }

        private static AnalyticsService CreateService(
            LifecycleAnalyticsProvider provider,
            IAnalyticsUserPropertySource userPropertySource = null,
            bool collectionEnabled = true)
        {
            return new AnalyticsService(
                provider,
                new AnalyticsOptions(collectionEnabled: collectionEnabled, queueCapacity: 8, batchSize: 4),
                userPropertySource: userPropertySource);
        }

        private sealed class LifecycleAnalyticsProvider : IAnalyticsProvider
        {
            private readonly SemaphoreSlim _initializationRelease =
                new SemaphoreSlim(0, 1);
            private readonly TaskCompletionSource<bool> _initializationStarted =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            private readonly TaskCompletionSource<bool> _collectionChangeStarted = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource<bool> _collectionChangeRelease = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource<bool> _flushStarted = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource<bool> _flushRelease = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            private bool _disposed;

            public bool BlockInitialization { get; set; }
            public Exception InitializationFailure { get; set; }
            public int CollectionChangeFailuresRemaining { get; set; }
            public int UserPropertyFailuresRemaining { get; set; }
            public bool BlockCollectionChange { get; set; }
            public bool BlockFlush { get; set; }
            public bool FailAfterCollectionChange { get; set; }
            public bool ActualCollectionEnabled { get; private set; }
            public int InitializeCount { get; private set; }
            public int UserPropertyValidationCount { get; private set; }
            public Action<AnalyticsUserProperty> OnUserPropertyValidation { get; set; }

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
                UserPropertyValidationCount++;
                OnUserPropertyValidation?.Invoke(property);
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

                if (InitializationFailure != null)
                {
                    throw InitializationFailure;
                }

                ActualCollectionEnabled = collectionEnabled;
            }

            public async Task SetCollectionEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                CollectionStates.Add(enabled);
                _collectionChangeStarted.TrySetResult(true);

                if (BlockCollectionChange)
                {
                    await _collectionChangeRelease.Task.ConfigureAwait(false);
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (CollectionChangeFailuresRemaining > 0)
                {
                    CollectionChangeFailuresRemaining--;
                    if (FailAfterCollectionChange)
                    {
                        ActualCollectionEnabled = enabled;
                    }

                    throw new InvalidOperationException("Collection state change failed.");
                }

                ActualCollectionEnabled = enabled;
            }

            public Task WaitForCollectionChangeStartedAsync()
            {
                return WaitForSignalAsync(_collectionChangeStarted.Task);
            }

            public void ReleaseCollectionChange()
            {
                _collectionChangeRelease.TrySetResult(true);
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

                if (UserPropertyFailuresRemaining > 0)
                {
                    UserPropertyFailuresRemaining--;
                    throw new InvalidOperationException("User Property synchronization failed.");
                }

                for (int index = 0; index < properties.Count; index++)
                {
                    AppliedUserProperties.Add(properties[index]);
                }

                return Task.CompletedTask;
            }

            public async Task FlushAsync(CancellationToken cancellationToken = default)
            {
                ThrowIfDisposed();
                cancellationToken.ThrowIfCancellationRequested();
                _flushStarted.TrySetResult(true);

                if (BlockFlush)
                {
                    await _flushRelease.Task.ConfigureAwait(false);
                }

                cancellationToken.ThrowIfCancellationRequested();
            }

            public Task WaitForFlushStartedAsync()
            {
                return WaitForSignalAsync(_flushStarted.Task);
            }

            public void ReleaseFlush()
            {
                _flushRelease.TrySetResult(true);
            }

            private static async Task WaitForSignalAsync(Task signal)
            {
                Task completed = await Task.WhenAny(signal, Task.Delay(TimeSpan.FromSeconds(5)));
                Assert.That(completed, Is.SameAs(signal), "Timed out waiting for provider operation.");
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
