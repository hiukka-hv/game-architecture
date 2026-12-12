using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Splash;
using NUnit.Framework;

namespace Game.Tests
{
    [Timeout(10000)]
    public sealed class SplashFlowTests
    {
        private SplashFlow _flow;
        private RecordingPresentation _presentation;

        [SetUp]
        public void SetUp()
        {
            _flow = new SplashFlow();
            _presentation = new RecordingPresentation();
        }

        [TearDown]
        public void TearDown()
        {
            _flow.Dispose();
        }

        [Test]
        public async Task PlayEnterAndExit_WhenAttached_InvokesEachAnimationOnce()
        {
            _flow.Attach(_presentation);
            await _flow.PlayEnterAsync().AsTask();
            await _flow.PlayExitAsync().AsTask();

            Assert.That(_presentation.EnterCount, Is.EqualTo(1));
            Assert.That(_presentation.ExitCount, Is.EqualTo(1));
        }

        [Test]
        public async Task PlayExit_WhenEnterPending_WaitsForExclusiveGate()
        {
            _flow.Attach(_presentation);
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            _presentation.Enter = token => completion.Task;
            Task enter = _flow.PlayEnterAsync().AsTask();
            Task exit = _flow.PlayExitAsync().AsTask();

            try
            {
                Assert.That(exit.IsCompleted, Is.False);
                Assert.That(_presentation.ExitCount, Is.Zero);
                Assert.That(ReadField<int>("_pendingOperationCount"), Is.EqualTo(2));
                completion.TrySetResult();
                await enter;
                await exit;
                Assert.That(_presentation.ExitCount, Is.EqualTo(1));
            }
            finally
            {
                completion.TrySetResult();
                await ObserveCompletionAsync(enter);
                await ObserveCompletionAsync(exit);
            }
        }

        [Test]
        public async Task PlayEnter_WhenCancelledBeforeAdmission_DoesNotInvokePresentation()
        {
            _flow.Attach(_presentation);
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.Cancel();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => _flow.PlayEnterAsync(source.Token).AsTask());
            }

            Assert.That(_presentation.EnterCount, Is.Zero);
            Assert.That(ReadField<int>("_pendingOperationCount"), Is.Zero);
        }

        [Test]
        public async Task PlayEnter_WhenCancelledWhileWaitingForPresentation_ReleasesGate()
        {
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task enter = _flow.PlayEnterAsync(source.Token).AsTask();
                try
                {
                    Assert.That(enter.IsCompleted, Is.False);
                    source.Cancel();
                    await AsyncAssert.CatchAsync<OperationCanceledException>(() => enter);
                    Assert.That(ReadField<SemaphoreSlim>("_gate").CurrentCount, Is.EqualTo(1));

                    _flow.Attach(_presentation);
                    await _flow.PlayExitAsync().AsTask();
                    Assert.That(_presentation.EnterCount, Is.Zero);
                    Assert.That(_presentation.ExitCount, Is.EqualTo(1));
                }
                finally
                {
                    source.Cancel();
                    await ObserveCompletionAsync(enter);
                }
            }
        }

        [Test]
        public async Task PlayEnter_WhenCancelledDuringAnimation_AwaitsSettlementAndRetainsGate()
        {
            _flow.Attach(_presentation);
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            _presentation.Enter = token => completion.Task;
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task enter = _flow.PlayEnterAsync(source.Token).AsTask();
                Task exit = _flow.PlayExitAsync().AsTask();
                try
                {
                    source.Cancel();
                    Assert.That(enter.IsCompleted, Is.False);
                    Assert.That(exit.IsCompleted, Is.False);
                    Assert.That(_presentation.ExitCount, Is.Zero);
                    completion.TrySetResult();
                    await AsyncAssert.CatchAsync<OperationCanceledException>(() => enter);
                    await exit;
                    Assert.That(_presentation.ExitCount, Is.EqualTo(1));
                }
                finally
                {
                    completion.TrySetResult();
                    await ObserveCompletionAsync(enter);
                    await ObserveCompletionAsync(exit);
                }
            }
        }

        [Test]
        public void Attach_WhenSameInstanceRepeated_PreservesAttachmentIdentity()
        {
            _flow.Attach(_presentation);
            UniTaskCompletionSource identity = ReadField<UniTaskCompletionSource>("_presentationSource");
            _flow.Attach(_presentation);

            Assert.That(ReadField<UniTaskCompletionSource>("_presentationSource"), Is.SameAs(identity));
        }

        [Test]
        public async Task Attach_WhenDifferentOwnerExists_RejectsReplacement()
        {
            _flow.Attach(_presentation);
            RecordingPresentation other = new RecordingPresentation();
            Assert.Throws<InvalidOperationException>(() => _flow.Attach(other));
            await _flow.PlayEnterAsync().AsTask();
            Assert.That(_presentation.EnterCount, Is.EqualTo(1));
            Assert.That(other.EnterCount, Is.Zero);
        }

        [Test]
        public async Task Detach_WhenOwnerIsStale_PreservesCurrentPresentation()
        {
            RecordingPresentation other = new RecordingPresentation();
            _flow.Attach(other);
            _flow.Detach(other);
            _flow.Attach(_presentation);
            _flow.Detach(other);

            await _flow.PlayEnterAsync().AsTask();
            Assert.That(_presentation.EnterCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Attach_WhenAnimationReentersFlow_NotifiesOutsideLock()
        {
            bool lockHeld = true;
            RecordingPresentation replacement = new RecordingPresentation();
            _presentation.Enter = token =>
            {
                lockHeld = Monitor.IsEntered(ReadField<object>("_stateLock"));
                _flow.Detach(_presentation);
                _flow.Attach(replacement);
                return UniTask.CompletedTask;
            };

            Task enter = _flow.PlayEnterAsync().AsTask();
            _flow.Attach(_presentation);
            await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => enter);
            Assert.That(lockHeld, Is.False);
            await _flow.PlayExitAsync().AsTask();
            Assert.That(replacement.ExitCount, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task PlayEnter_WhenAttachmentChangesDuringAnimation_RejectsStaleSuccess(bool reuseInstance)
        {
            _flow.Attach(_presentation);
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            _presentation.Enter = token => completion.Task;
            Task enter = _flow.PlayEnterAsync().AsTask();
            await WaitForEnterStartedAsync(_presentation);
            RecordingPresentation replacement = reuseInstance ? _presentation : new RecordingPresentation();
            try
            {
                _flow.Detach(_presentation);
                _flow.Attach(replacement);
                Assert.That(enter.IsCompleted, Is.False);
                completion.TrySetResult();
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => enter);
                await _flow.PlayExitAsync().AsTask();
                Assert.That(replacement.ExitCount, Is.EqualTo(1));
            }
            finally
            {
                completion.TrySetResult();
                await ObserveCompletionAsync(enter);
            }
        }

        [Test]
        public void Dispose_WhenIdle_ReleasesResources()
        {
            SemaphoreSlim gate = ReadField<SemaphoreSlim>("_gate");
            CancellationTokenSource shutdown = ReadField<CancellationTokenSource>("_shutdownSource");

            _flow.Dispose();

            AssertResourcesDisposed(gate, shutdown);
        }

        [Test]
        public void Dispose_WhenRepeated_IsIdempotent()
        {
            _flow.Dispose();
            Assert.DoesNotThrow(() => _flow.Dispose());
            Assert.That(ReadField<bool>("_resourcesDisposed"), Is.True);
        }

        [Test]
        public async Task Dispose_WhenAnimationAndQueuedExitPending_DefersResourcesUntilSettlement()
        {
            _flow.Attach(_presentation);
            SemaphoreSlim gate = ReadField<SemaphoreSlim>("_gate");
            CancellationTokenSource shutdown = ReadField<CancellationTokenSource>("_shutdownSource");
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            _presentation.Enter = token => completion.Task;
            Task enter = _flow.PlayEnterAsync().AsTask();
            await WaitForEnterStartedAsync(_presentation);
            Task exit = _flow.PlayExitAsync().AsTask();
            try
            {
                _flow.Dispose();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => exit);
                Assert.That(enter.IsCompleted, Is.False);
                Assert.That(_presentation.ExitCount, Is.Zero);
                Assert.That(gate.CurrentCount, Is.Zero);
                AssertResourcesAlive(gate, shutdown);

                completion.TrySetResult();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => enter);
                AssertResourcesDisposed(gate, shutdown);
            }
            finally
            {
                completion.TrySetResult();
                await ObserveCompletionAsync(enter);
                await ObserveCompletionAsync(exit);
            }
        }

        [Test]
        public async Task Dispose_WhenCancellationCallbackThrows_PreservesFailureAndCleansUp()
        {
            _flow.Attach(_presentation);
            SemaphoreSlim gate = ReadField<SemaphoreSlim>("_gate");
            CancellationTokenSource shutdown = ReadField<CancellationTokenSource>("_shutdownSource");
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            InvalidOperationException failure = new InvalidOperationException("shutdown callback failed");
            CancellationTokenRegistration registration = default;
            _presentation.Enter = token =>
            {
                registration = token.Register(() => throw failure);
                return completion.Task;
            };
            Task enter = _flow.PlayEnterAsync().AsTask();
            await WaitForEnterStartedAsync(_presentation);
            try
            {
                AggregateException actual = Assert.Throws<AggregateException>(() => _flow.Dispose());
                Assert.That(actual.Flatten().InnerExceptions, Does.Contain(failure));
                Assert.That(enter.IsCompleted, Is.False);
                AssertResourcesAlive(gate, shutdown);

                completion.TrySetResult();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => enter);
                AssertResourcesDisposed(gate, shutdown);
            }
            finally
            {
                completion.TrySetResult();
                await ObserveCompletionAsync(enter);
                registration.Dispose();
            }
        }

        [Test]
        public async Task Dispose_WhenOperationSettlesInsideCancellation_DefersResourceRelease()
        {
            _flow.Attach(_presentation);
            SemaphoreSlim gate = ReadField<SemaphoreSlim>("_gate");
            CancellationTokenSource shutdown = ReadField<CancellationTokenSource>("_shutdownSource");
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            CancellationTokenRegistration registration = default;
            bool disposedInCallback = true;
            _presentation.Enter = token =>
            {
                registration = token.Register(() =>
                {
                    completion.TrySetResult();
                    disposedInCallback = ReadField<bool>("_resourcesDisposed");
                });
                return completion.Task;
            };
            Task enter = _flow.PlayEnterAsync().AsTask();
            await WaitForEnterStartedAsync(_presentation);
            try
            {
                _flow.Dispose();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => enter);
                Assert.That(disposedInCallback, Is.False);
                AssertResourcesDisposed(gate, shutdown);
            }
            finally
            {
                completion.TrySetResult();
                await ObserveCompletionAsync(enter);
                registration.Dispose();
            }
        }

        [Test]
        public async Task Operations_WhenDisposed_RejectNewAdmission()
        {
            _flow.Dispose();
            await AsyncAssert.ThrowsAsync<ObjectDisposedException>(() => _flow.PlayEnterAsync().AsTask());
            await AsyncAssert.ThrowsAsync<ObjectDisposedException>(() => _flow.PlayExitAsync().AsTask());
            Assert.Throws<ObjectDisposedException>(() => _flow.Attach(_presentation));
        }

        private T ReadField<T>(string fieldName)
        {
            FieldInfo field = typeof(SplashFlow).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(_flow);
        }

        private static void AssertResourcesAlive(SemaphoreSlim gate, CancellationTokenSource shutdown)
        {
            Assert.DoesNotThrow(() => { _ = gate.AvailableWaitHandle; });
            Assert.DoesNotThrow(() => { _ = shutdown.Token; });
        }

        private static void AssertResourcesDisposed(SemaphoreSlim gate, CancellationTokenSource shutdown)
        {
            Assert.Throws<ObjectDisposedException>(() => { _ = gate.AvailableWaitHandle; });
            Assert.Throws<ObjectDisposedException>(() => { _ = shutdown.Token; });
        }

        // The flow starts the animation after its gate admits the call, which may take a few editor ticks.
        private static async Task WaitForEnterStartedAsync(RecordingPresentation presentation)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(5);
            while (presentation.EnterCount == 0 && DateTime.UtcNow < deadline)
            {
                await Task.Delay(10);
            }

            Assert.That(presentation.EnterCount, Is.EqualTo(1), "The enter animation did not start.");
        }

        private static async Task ObserveCompletionAsync(Task task)
        {
            try
            {
                await task;
            }
            catch (Exception)
            {
                // Assertions own the expected outcome; cleanup only awaits settlement.
            }
        }

        private sealed class RecordingPresentation : ISplashPresentation
        {
            public int EnterCount { get; private set; }
            public int ExitCount { get; private set; }
            public Func<CancellationToken, UniTask> Enter { get; set; } = token => UniTask.CompletedTask;

            public UniTask PlayEnterAsync(CancellationToken cancellationToken = default)
            {
                EnterCount++;
                return Enter(cancellationToken);
            }

            public UniTask PlayExitAsync(CancellationToken cancellationToken = default)
            {
                ExitCount++;
                return UniTask.CompletedTask;
            }
        }
    }
}
