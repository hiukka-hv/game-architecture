using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    public sealed partial class AnalyticsServiceLifecycleTests
    {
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
        public async Task Changed_ConcurrentUpdates_DispatchesOnlyOneCallbackAtATime()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            int active = 0;
            int overlap = 0;
            int timedOut = 0;
            var observed = new List<int>();
            service.Changed += snapshot =>
            {
                if (snapshot.State == AnalyticsServiceState.Disposed)
                {
                    return;
                }

                if (Interlocked.Increment(ref active) != 1)
                {
                    Interlocked.Exchange(ref overlap, 1);
                }

                try
                {
                    lock (observed)
                    {
                        observed.Add(snapshot.PendingEventCount);
                    }

                    if (snapshot.PendingEventCount == 1)
                    {
                        entered.Set();
                        if (!release.Wait(TimeSpan.FromSeconds(5)))
                        {
                            Interlocked.Exchange(ref timedOut, 1);
                        }
                    }
                }
                finally
                {
                    Interlocked.Decrement(ref active);
                }
            };

            Task first = Task.Run(() => service.Track("first"));
            try
            {
                Assert.That(entered.Wait(TimeSpan.FromSeconds(5)), Is.True);
                await Task.Run(() => service.Track("second"));
            }
            finally
            {
                release.Set();
                await first;
            }

            Assert.That(overlap, Is.Zero);
            Assert.That(timedOut, Is.Zero);
            CollectionAssert.AreEqual(new[] { 1, 2 }, observed);
        }

        [Test]
        public async Task Changed_OlderDisableSnapshot_DoesNotFollowNewerEnableSnapshot()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            await service.InitializeAsync();
            var observed = new List<AnalyticsServiceSnapshot>();
            bool reentered = false;
            Task enabled = null;
            service.Changed += snapshot =>
            {
                if (!snapshot.CollectionEnabled && !reentered)
                {
                    reentered = true;
                    enabled = service.SetCollectionEnabledAsync(true);
                }
            };
            service.Changed += observed.Add;

            await service.SetCollectionEnabledAsync(false);
            Assert.That(enabled, Is.Not.Null);
            await enabled;

            Assert.That(observed.Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(observed[0].CollectionEnabled, Is.False);
            Assert.That(observed[observed.Count - 1].CollectionEnabled, Is.True);
            Assert.That(observed[observed.Count - 1], Is.SameAs(service.Current));
        }

        [Test]
        public void Changed_ReentrantTrack_DoesNotNestNotifications()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var observed = new List<int>();
            bool nested = false;
            bool inside = false;
            service.Changed += snapshot =>
            {
                if (inside)
                {
                    nested = true;
                }

                if (snapshot.PendingEventCount == 1)
                {
                    inside = true;
                    service.Track("second");
                    inside = false;
                }
            };
            service.Changed += snapshot => observed.Add(snapshot.PendingEventCount);

            service.Track("first");

            Assert.That(nested, Is.False);
            CollectionAssert.AreEqual(new[] { 1, 2 }, observed);
        }

        [Test]
        public void Changed_ReentrantPropertyUpdate_ObserverOrderIsPreserved()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var observed = new List<int>();
            service.Changed += snapshot =>
            {
                if (snapshot.PendingEventCount == 1 && snapshot.PendingUserPropertyCount == 0)
                {
                    service.SetUserProperty("level", AnalyticsValue.FromInteger(1));
                }
            };
            service.Changed += snapshot => observed.Add(snapshot.PendingUserPropertyCount);

            service.Track("first");

            CollectionAssert.AreEqual(new[] { 0, 1 }, observed);
        }

        [Test]
        public void Changed_DisposeFromObserver_IsTerminalForAllObservers()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var observed = new List<AnalyticsServiceState>();
            service.Changed += snapshot =>
            {
                if (snapshot.State != AnalyticsServiceState.Disposed)
                {
                    service.Dispose();
                }
            };
            service.Changed += snapshot => observed.Add(snapshot.State);

            service.Track("first");

            CollectionAssert.AreEqual(new[] { AnalyticsServiceState.Uninitialized, AnalyticsServiceState.Disposed }, observed);
            Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Disposed));
        }

        [Test]
        public async Task Changed_ConcurrentDispose_DoesNotOvertakeActiveDispatch()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            int timedOut = 0;
            var observed = new List<AnalyticsServiceState>();
            service.Changed += snapshot =>
            {
                if (snapshot.State == AnalyticsServiceState.Uninitialized)
                {
                    entered.Set();
                    if (!release.Wait(TimeSpan.FromSeconds(5)))
                    {
                        Interlocked.Exchange(ref timedOut, 1);
                    }
                }
            };
            service.Changed += snapshot =>
            {
                lock (observed)
                {
                    observed.Add(snapshot.State);
                }
            };

            Task track = Task.Run(() => service.Track("first"));
            try
            {
                Assert.That(entered.Wait(TimeSpan.FromSeconds(5)), Is.True);
                await Task.Run(() => service.Dispose());
                Assert.That(service.Current.State, Is.EqualTo(AnalyticsServiceState.Disposed));
            }
            finally
            {
                release.Set();
                await track;
            }

            Assert.That(timedOut, Is.Zero);
            CollectionAssert.AreEqual(new[] { AnalyticsServiceState.Uninitialized, AnalyticsServiceState.Disposed }, observed);
        }

        [Test]
        public void Changed_ThrowingObserver_DoesNotStrandPendingNotification()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var observed = new List<int>();
            service.Changed += snapshot =>
            {
                if (snapshot.PendingEventCount == 1)
                {
                    service.Track("second");
                    throw new InvalidOperationException("Observer failed.");
                }
            };
            service.Changed += snapshot => observed.Add(snapshot.PendingEventCount);

            Assert.DoesNotThrow(() => service.Track("first"));
            service.Track("third");

            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, observed);
        }

        [Test]
        public void Changed_MultipleReentrantUpdates_CoalescesToLatestSnapshot()
        {
            using var provider = new LifecycleAnalyticsProvider();
            using var service = CreateService(provider);
            var observed = new List<AnalyticsServiceSnapshot>();
            service.Changed += snapshot =>
            {
                if (snapshot.PendingEventCount == 1)
                {
                    service.Track("second");
                    service.Track("third");
                }
            };
            service.Changed += observed.Add;

            service.Track("first");

            Assert.That(observed.Count, Is.EqualTo(2));
            Assert.That(observed[0].PendingEventCount, Is.EqualTo(1));
            Assert.That(observed[1].PendingEventCount, Is.EqualTo(3));
            Assert.That(observed[1], Is.SameAs(service.Current));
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
            Assert.That(service.Track("after_dispose").Status, Is.EqualTo(AnalyticsTrackStatus.DroppedDisposed));
            Assert.That(service.Track(new DisposedRequest()).Accepted, Is.False);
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
    }
}
