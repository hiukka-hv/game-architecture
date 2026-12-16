using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    public sealed partial class AnalyticsServiceTests
    {
        private static async Task WaitForSnapshotAsync(AnalyticsService service, Func<AnalyticsServiceSnapshot, bool> predicate)
        {
            var reached = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            void HandleChanged(AnalyticsServiceSnapshot snapshot)
            {
                if (predicate(snapshot))
                {
                    reached.TrySetResult(true);
                }
            }

            service.Changed += HandleChanged;
            try
            {
                HandleChanged(service.Current);
                Task completed = await Task.WhenAny(reached.Task, Task.Delay(TimeSpan.FromSeconds(5)));
                Assert.That(completed, Is.SameAs(reached.Task), "Timed out waiting for analytics state.");
            }
            finally
            {
                service.Changed -= HandleChanged;
            }
        }

        private sealed class DeferredOperationContext : SynchronizationContext
        {
            private SendOrPostCallback _callback;
            private object _state;

            public bool HasPending => _callback != null;

            public void Defer(Action action)
            {
                SynchronizationContext previous = Current;
                try
                {
                    SetSynchronizationContext(this);
                    action();
                }
                finally
                {
                    SetSynchronizationContext(previous);
                }
            }

            public override void Post(SendOrPostCallback callback, object state)
            {
                if (_callback != null)
                {
                    throw new InvalidOperationException("Only one deferred continuation is expected.");
                }

                _callback = callback;
                _state = state;
            }

            public void Resume()
            {
                Assert.That(_callback, Is.Not.Null);
                SendOrPostCallback callback = _callback;
                object state = _state;
                _callback = null;
                _state = null;
                callback(state);
            }
        }

        private static AnalyticsService CreateService(
            RecordingAnalyticsProvider provider,
            int queueCapacity = 16,
            int batchSize = 4,
            IAnalyticsFlushTrigger flushTrigger = null,
            IAnalyticsUserPropertySource userPropertySource = null,
            IAnalyticsEventSource eventSource = null,
            IAnalyticsEventObserver eventObserver = null,
            bool collectionEnabled = true,
            IAnalyticsUserPropertyObserver userPropertyObserver = null)
        {
            return new AnalyticsService(
                provider,
                new AnalyticsOptions(
                    collectionEnabled: collectionEnabled,
                    queueCapacity: queueCapacity,
                    batchSize: batchSize),
                flushTrigger,
                userPropertySource,
                eventSource,
                eventObserver,
                userPropertyObserver);
        }

        private static async Task AssertThrowsAsync<TException>(Func<Task> action)
            where TException : Exception
        {
            Exception observed = null;

            try
            {
                await action();
            }
            catch (Exception exception)
            {
                observed = exception;
            }

            Assert.That(observed, Is.TypeOf<TException>());
        }

        private sealed class LevelCompletedEvent : AnalyticsEventRequest
        {
            public LevelCompletedEvent(int level, double durationSeconds, int score)
                : base(
                    "level_complete",
                    new AnalyticsParameter("level", level),
                    new AnalyticsParameter("duration_seconds", durationSeconds),
                    new AnalyticsParameter("score", score))
            {
            }
        }
    }
}
