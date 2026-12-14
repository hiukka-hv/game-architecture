using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    internal sealed class RecordingAnalyticsProvider : IAnalyticsProvider
    {
        private readonly object _sync = new object();
        private readonly SemaphoreSlim _sentSignal = new SemaphoreSlim(0);
        private readonly SemaphoreSlim _userPropertySignal =
            new SemaphoreSlim(0);
        private readonly TaskCompletionSource<bool> _sendStarted =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _releaseSends =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _providerFlushStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _releaseProviderFlush = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _userPropertyApplyStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _releaseUserProperties = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly SemaphoreSlim _userPropertyAttemptSignal = new SemaphoreSlim(0);
        private readonly TaskCompletionSource<bool> _userPropertyApplyFinished = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        private int _userPropertyAttemptCount;
        private int _activeUserPropertyApplies;
        private int _flushCount;
        private int _activeSends;
        private int _sendAttemptCount;
        private bool _disposed;

        public Action<AnalyticsEvent> OnEventValidation { get; set; }
        public int InitializeFailuresRemaining { get; set; }
        public int SendFailuresRemaining { get; set; }
        public int FailOnSendAttempt { get; set; }
        public int UserPropertyFailuresRemaining { get; set; }
        public bool BlockUserProperties { get; set; }
        public bool IgnoreUserPropertyCancellation { get; set; }
        public bool CancelUserPropertyUnexpectedly { get; set; }
        public CancellationToken LastUserPropertyToken { get; private set; }
        public int UserPropertyAttemptCount => Volatile.Read(ref _userPropertyAttemptCount);
        public int MaximumConcurrentUserPropertyApplies { get; private set; }
        public bool BlockSends { get; set; }
        public bool IgnoreSendCancellation { get; set; }
        public bool CancelSendUnexpectedly { get; set; }
        public CancellationToken LastSendToken { get; private set; }
        public CancellationToken LastFlushToken { get; private set; }
        public bool BlockProviderFlush { get; set; }
        public int FlushCount => Volatile.Read(ref _flushCount);
        public int MaximumConcurrentSends { get; private set; }
        public int SendAttemptCount => Volatile.Read(ref _sendAttemptCount);

        public List<bool> CollectionStates { get; } = new List<bool>();
        public List<int> SuccessfulBatchSizes { get; } = new List<int>();
        public List<AnalyticsEvent> SentEvents { get; } =
            new List<AnalyticsEvent>();
        public List<AnalyticsUserProperty> AppliedUserProperties { get; } =
            new List<AnalyticsUserProperty>();

        public void ValidateEvent(AnalyticsEvent analyticsEvent)
        {
            OnEventValidation?.Invoke(analyticsEvent);
            if (analyticsEvent == null)
            {
                throw new ArgumentNullException(nameof(analyticsEvent));
            }
        }

        public void ValidateUserProperty(AnalyticsUserProperty property)
        {
            if (string.IsNullOrWhiteSpace(property.Name))
            {
                throw new ArgumentException("User Property name is required.", nameof(property));
            }
        }

        public Task InitializeAsync(bool collectionEnabled, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            if (InitializeFailuresRemaining > 0)
            {
                InitializeFailuresRemaining--;
                throw new InvalidOperationException("Initialization failed.");
            }

            CollectionStates.Add(collectionEnabled);
            return Task.CompletedTask;
        }

        public Task SetCollectionEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            CollectionStates.Add(enabled);
            return Task.CompletedTask;
        }

        public async Task SendBatchAsync(
            IReadOnlyList<AnalyticsEvent> events,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            int attempt = Interlocked.Increment(ref _sendAttemptCount);
            int active = Interlocked.Increment(ref _activeSends);
            MaximumConcurrentSends = Math.Max(MaximumConcurrentSends, active);
            LastSendToken = cancellationToken;
            _sendStarted.TrySetResult(true);

            try
            {
                if (BlockSends)
                {
                    await _releaseSends.Task;
                }

                if (!IgnoreSendCancellation)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                if (CancelSendUnexpectedly)
                {
                    throw new OperationCanceledException("Provider cancelled independently.");
                }

                if (attempt == FailOnSendAttempt)
                {
                    throw new InvalidOperationException("Send failed.");
                }

                if (SendFailuresRemaining > 0)
                {
                    SendFailuresRemaining--;
                    throw new InvalidOperationException("Send failed.");
                }

                lock (_sync)
                {
                    SuccessfulBatchSizes.Add(events.Count);
                    for (int index = 0; index < events.Count; index++)
                    {
                        SentEvents.Add(events[index]);
                    }
                }

                for (int index = 0; index < events.Count; index++)
                {
                    _sentSignal.Release();
                }
            }
            finally
            {
                Interlocked.Decrement(ref _activeSends);
            }
        }

        public async Task ApplyUserPropertiesAsync(
            IReadOnlyList<AnalyticsUserProperty> properties,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            LastUserPropertyToken = cancellationToken;
            int active = Interlocked.Increment(ref _activeUserPropertyApplies);
            MaximumConcurrentUserPropertyApplies = Math.Max(MaximumConcurrentUserPropertyApplies, active);
            Interlocked.Increment(ref _userPropertyAttemptCount);
            _userPropertyAttemptSignal.Release();
            _userPropertyApplyStarted.TrySetResult(true);

            try
            {
                if (BlockUserProperties)
                {
                    await _releaseUserProperties.Task;
                }

                if (!IgnoreUserPropertyCancellation)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                if (CancelUserPropertyUnexpectedly)
                {
                    throw new OperationCanceledException("Provider cancelled property synchronization independently.");
                }

                if (UserPropertyFailuresRemaining > 0)
                {
                    UserPropertyFailuresRemaining--;
                    throw new InvalidOperationException("User Property synchronization failed.");
                }

                lock (_sync)
                {
                    for (int index = 0; index < properties.Count; index++)
                    {
                        AppliedUserProperties.Add(properties[index]);
                        _userPropertySignal.Release();
                    }
                }
            }
            finally
            {
                Interlocked.Decrement(ref _activeUserPropertyApplies);
                _userPropertyApplyFinished.TrySetResult(true);
            }
        }

        public async Task WaitForUserPropertyAttemptCountAsync(int count)
        {
            while (UserPropertyAttemptCount < count)
            {
                bool signaled = await _userPropertyAttemptSignal.WaitAsync(TimeSpan.FromSeconds(5));
                Assert.That(signaled, Is.True, "Timed out waiting for property apply attempt.");
            }
        }

        public async Task WaitForUserPropertyApplyFinishedAsync()
        {
            Task completed = await Task.WhenAny(_userPropertyApplyFinished.Task, Task.Delay(TimeSpan.FromSeconds(5)));
            Assert.That(completed, Is.SameAs(_userPropertyApplyFinished.Task), "Timed out waiting for property apply completion.");
        }

        public async Task WaitForUserPropertyApplyStartedAsync()
        {
            Task completed = await Task.WhenAny(_userPropertyApplyStarted.Task, Task.Delay(TimeSpan.FromSeconds(5)));
            Assert.That(completed, Is.SameAs(_userPropertyApplyStarted.Task), "Timed out waiting for user property synchronization.");
        }

        public void ReleaseUserProperties()
        {
            _releaseUserProperties.TrySetResult(true);
        }

        public async Task FlushAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            Interlocked.Increment(ref _flushCount);
            LastFlushToken = cancellationToken;
            _providerFlushStarted.TrySetResult(true);

            if (BlockProviderFlush)
            {
                await _releaseProviderFlush.Task;
            }

            cancellationToken.ThrowIfCancellationRequested();
        }

        public async Task WaitForProviderFlushStartedAsync()
        {
            Task completed = await Task.WhenAny(_providerFlushStarted.Task, Task.Delay(TimeSpan.FromSeconds(5)));
            Assert.That(completed, Is.SameAs(_providerFlushStarted.Task), "Timed out waiting for provider flush.");
        }

        public void ReleaseProviderFlush()
        {
            _releaseProviderFlush.TrySetResult(true);
        }

        public async Task WaitForSentCountAsync(int count)
        {
            while (true)
            {
                lock (_sync)
                {
                    if (SentEvents.Count >= count)
                    {
                        return;
                    }
                }

                bool signaled = await _sentSignal.WaitAsync(TimeSpan.FromSeconds(5));

                if (!signaled)
                {
                    Assert.Fail($"Timed out waiting for {count} sent events.");
                }
            }
        }

        public async Task WaitForUserPropertyCountAsync(int count)
        {
            while (true)
            {
                lock (_sync)
                {
                    if (AppliedUserProperties.Count >= count)
                    {
                        return;
                    }
                }

                bool signaled = await _userPropertySignal.WaitAsync(TimeSpan.FromSeconds(5));
                if (!signaled)
                {
                    Assert.Fail(
                        $"Timed out waiting for {count} User Properties.");
                }
            }
        }

        public async Task WaitForSendStartedAsync()
        {
            Task completed = await Task.WhenAny(_sendStarted.Task, Task.Delay(TimeSpan.FromSeconds(5)));

            if (!ReferenceEquals(completed, _sendStarted.Task))
            {
                Assert.Fail("Timed out waiting for analytics send to start.");
            }
        }

        public void ReleaseSends()
        {
            _releaseSends.TrySetResult(true);
        }

        public void Dispose()
        {
            _disposed = true;
            _sentSignal.Dispose();
            _userPropertySignal.Dispose();
            _userPropertyAttemptSignal.Dispose();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(RecordingAnalyticsProvider));
            }
        }
    }
}
