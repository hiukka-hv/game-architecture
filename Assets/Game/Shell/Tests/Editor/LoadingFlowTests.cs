using System;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Loading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Game.Tests
{
    [Timeout(10000)]
    public sealed class LoadingFlowTests
    {
        private LoadingConfig _config;
        private LoadingFlow _flow;
        private RecordingPresentation _presentation;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<LoadingConfig>();
            _flow = new LoadingFlow(_config);
            _presentation = new RecordingPresentation();
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                _flow.Dispose();
            }
            finally
            {
                Object.DestroyImmediate(_config);
            }
        }

        [Test]
        public void Attach_WhenProgressWasReported_ReplaysProgressAndMessageKey()
        {
            _flow.ReportProgress(0.4f, "ui.loading.enter_gameplay");
            _flow.Attach(_presentation);
            Assert.That(_presentation.Progress, Is.EqualTo(0.4f));
            Assert.That(_presentation.MessageLocalizationKey, Is.EqualTo("ui.loading.enter_gameplay"));
        }

        [Test]
        public void ReportProgress_WhenPresentationAttached_ForwardsMessageKey()
        {
            _flow.Attach(_presentation);
            _flow.ReportProgress(0.7f, "ui.loading.return_menu");
            Assert.That(_presentation.Progress, Is.EqualTo(0.7f));
            Assert.That(_presentation.MessageLocalizationKey, Is.EqualTo("ui.loading.return_menu"));
        }

        [Test]
        public async Task HideAsync_WhenNotShown_DoesNothing()
        {
            _flow.Attach(_presentation);
            await _flow.HideAsync().AsTask();
            Assert.That(_presentation.HideCount, Is.Zero);
        }

        [Test]
        public async Task HideAsync_AfterShow_HidesOnceAndAllowsShowingAgain()
        {
            await ShowAsync();
            await _flow.HideAsync().AsTask();
            await _flow.HideAsync().AsTask();
            Assert.That(_presentation.HideCount, Is.EqualTo(1));

            await _flow.ShowAsync().AsTask();
            Assert.That(_presentation.ShowCount, Is.EqualTo(2));
        }

        [Test]
        public async Task RunAsync_WhenSuccessful_InvokesOperationOnce()
        {
            await ShowAsync();
            int calls = 0;
            await _flow.RunAsync(token =>
            {
                calls++;
                return UniTask.CompletedTask;
            }).AsTask();

            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public async Task RunAsync_WhenCancelledBeforeAdmission_DoesNotInvokeOperation()
        {
            await ShowAsync();
            int calls = 0;
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.Cancel();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => _flow.RunAsync(token =>
                {
                    calls++;
                    return UniTask.CompletedTask;
                }, source.Token).AsTask());
            }

            Assert.That(calls, Is.Zero);
        }

        [Test]
        public async Task RunAsync_WhenOperationThrowsSynchronously_PreservesFailure()
        {
            await ShowAsync(60f);
            InvalidOperationException failure = new InvalidOperationException("synchronous operation failure");
            InvalidOperationException actual = await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                () => _flow.RunAsync(token => throw failure).AsTask());

            Assert.That(actual, Is.SameAs(failure));
        }

        [Test]
        public async Task RunAsync_WhenOperationFaultsAsynchronously_CancelsAndSettlesDuration()
        {
            await ShowAsync(60f);
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            InvalidOperationException failure = new InvalidOperationException("asynchronous operation failure");
            Task run = _flow.RunAsync(token => completion.Task).AsTask();

            try
            {
                Assert.That(run.IsCompleted, Is.False);
                completion.TrySetException(failure);
                InvalidOperationException actual = await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => run);
                Assert.That(actual, Is.SameAs(failure));
            }
            finally
            {
                completion.TrySetResult();
                await ObserveCompletionAsync(run);
            }
        }

        [Test]
        public async Task RunAsync_WhenDurationSetupThrows_AwaitsAdmittedOperation()
        {
            await ShowAsync(1f);
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            CancellationToken operationToken = default;
            Task run = _flow.RunAsync(token =>
            {
                operationToken = token;
                _flow.Detach(_presentation);
                return completion.Task;
            }).AsTask();

            try
            {
                Assert.That(operationToken.IsCancellationRequested, Is.True);
                Assert.That(run.IsCompleted, Is.False);
                completion.TrySetResult();
                InvalidOperationException actual = await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => run);
                Assert.That(actual.Message, Does.Contain("minimum display duration"));
            }
            finally
            {
                completion.TrySetResult();
                await ObserveCompletionAsync(run);
            }
        }

        [Test]
        public async Task RunAsync_WhenCallerCancelsWhileDurationPending_RetainsOperation()
        {
            await ShowAsync(60f);
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            CancellationToken operationToken = default;
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task run = _flow.RunAsync(token =>
                {
                    operationToken = token;
                    return completion.Task;
                }, source.Token).AsTask();

                try
                {
                    source.Cancel();
                    await UniTask.Yield(PlayerLoopTiming.Update);
                    await UniTask.Yield(PlayerLoopTiming.Update);
                    Assert.That(operationToken.IsCancellationRequested, Is.True);
                    Assert.That(run.IsCompleted, Is.False);
                    completion.TrySetResult();
                    OperationCanceledException actual = await AsyncAssert.CatchAsync<OperationCanceledException>(() => run);
                    Assert.That(actual.CancellationToken, Is.EqualTo(source.Token));
                }
                finally
                {
                    completion.TrySetResult();
                    await ObserveCompletionAsync(run);
                }
            }
        }

        [Test]
        public async Task RunAsync_WhenSetupFails_KeepsGateUntilOperationSettles()
        {
            await ShowAsync(1f);
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            Task run = _flow.RunAsync(token =>
            {
                _flow.Detach(_presentation);
                return completion.Task;
            }).AsTask();
            Task show = null;

            try
            {
                _flow.Attach(_presentation);
                show = _flow.ShowAsync().AsTask();
                Assert.That(run.IsCompleted, Is.False);
                Assert.That(show.IsCompleted, Is.False);
                Assert.That(_presentation.ShowCount, Is.EqualTo(1));

                completion.TrySetResult();
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => run);
                await show;
                Assert.That(_presentation.ShowCount, Is.EqualTo(2));
            }
            finally
            {
                completion.TrySetResult();
                await ObserveCompletionAsync(run);
                await ObserveCompletionAsync(show);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task RunAsync_WhenOperationFaultsAfterDurationSetupFailure_SelectsExpectedOutcome(bool cancelOwner)
        {
            await ShowAsync(1f);
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            InvalidOperationException failure = new InvalidOperationException("late operation failure");
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task run = _flow.RunAsync(token =>
                {
                    _flow.Detach(_presentation);
                    return completion.Task;
                }, source.Token).AsTask();

                try
                {
                    Assert.That(run.IsCompleted, Is.False);
                    if (cancelOwner)
                    {
                        source.Cancel();
                        LogAssert.Expect(LogType.Exception, new Regex("late operation failure"));
                    }

                    LogAssert.Expect(LogType.Exception, new Regex("minimum display duration"));
                    completion.TrySetException(failure);

                    if (cancelOwner)
                    {
                        OperationCanceledException actual = await AsyncAssert.CatchAsync<OperationCanceledException>(() => run);
                        Assert.That(actual.CancellationToken, Is.EqualTo(source.Token));
                    }
                    else
                    {
                        InvalidOperationException actual = await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => run);
                        Assert.That(actual, Is.SameAs(failure));
                    }
                }
                finally
                {
                    completion.TrySetResult();
                    await ObserveCompletionAsync(run);
                }
            }
        }

        [Test]
        public async Task RunAsync_WhenOwnerCancelsBeforeSuccessfulOperationReturns_DoesNotCommitSuccess()
        {
            await ShowAsync();
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            Task run = _flow.RunAsync(token => completion.Task).AsTask();

            try
            {
                _flow.Dispose();
                Assert.That(run.IsCompleted, Is.False);
                completion.TrySetResult();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => run);
            }
            finally
            {
                completion.TrySetResult();
                await ObserveCompletionAsync(run);
            }
        }

        [Test]
        public void Dispose_WhenIdle_ReleasesOwnedResources()
        {
            SemaphoreSlim gate = ReadFlowField<SemaphoreSlim>("_operationGate");
            CancellationTokenSource shutdown = ReadFlowField<CancellationTokenSource>("_shutdownSource");

            _flow.Dispose();

            AssertResourcesDisposed(gate, shutdown);
        }

        [Test]
        public void Dispose_WhenCalledRepeatedly_IsIdempotent()
        {
            _flow.Dispose();
            Assert.DoesNotThrow(() => _flow.Dispose());
            Assert.That(ReadFlowField<bool>("_resourcesDisposed"), Is.True);
        }

        [Test]
        public async Task Dispose_WhenRunIsPending_DefersResourceDisposal()
        {
            await ShowAsync();
            SemaphoreSlim gate = ReadFlowField<SemaphoreSlim>("_operationGate");
            CancellationTokenSource shutdown = ReadFlowField<CancellationTokenSource>("_shutdownSource");
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            Task run = _flow.RunAsync(token => completion.Task).AsTask();

            try
            {
                _flow.Dispose();
                Assert.That(run.IsCompleted, Is.False);
                Assert.That(ReadFlowField<int>("_pendingOperationCount"), Is.EqualTo(1));
                AssertResourcesAlive(gate, shutdown);

                completion.TrySetResult();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => run);
                AssertResourcesDisposed(gate, shutdown);
            }
            finally
            {
                completion.TrySetResult();
                await ObserveCompletionAsync(run);
            }
        }

        [Test]
        public async Task Dispose_WhenShowIsQueued_CancelsWaitWithoutReleasingRunGate()
        {
            await ShowAsync();
            SemaphoreSlim gate = ReadFlowField<SemaphoreSlim>("_operationGate");
            CancellationTokenSource shutdown = ReadFlowField<CancellationTokenSource>("_shutdownSource");
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            Task run = _flow.RunAsync(token => completion.Task).AsTask();
            Task show = null;

            try
            {
                show = _flow.ShowAsync().AsTask();
                Assert.That(ReadFlowField<int>("_pendingOperationCount"), Is.EqualTo(2));
                Assert.That(show.IsCompleted, Is.False);
                _flow.Dispose();

                await AsyncAssert.CatchAsync<OperationCanceledException>(() => show);
                Assert.That(run.IsCompleted, Is.False);
                Assert.That(gate.CurrentCount, Is.Zero);
                AssertResourcesAlive(gate, shutdown);

                completion.TrySetResult();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => run);
                AssertResourcesDisposed(gate, shutdown);
            }
            finally
            {
                completion.TrySetResult();
                await ObserveCompletionAsync(run);
                await ObserveCompletionAsync(show);
            }
        }

        [Test]
        public async Task Dispose_WhenReadinessIsPending_CancelsWaitAndReleasesResources()
        {
            SemaphoreSlim gate = ReadFlowField<SemaphoreSlim>("_operationGate");
            CancellationTokenSource shutdown = ReadFlowField<CancellationTokenSource>("_shutdownSource");
            Task ready = _flow.WaitUntilReadyAsync().AsTask();

            try
            {
                Assert.That(ready.IsCompleted, Is.False);
                Assert.That(ReadFlowField<int>("_pendingOperationCount"), Is.EqualTo(1));
                _flow.Dispose();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => ready);
                AssertResourcesDisposed(gate, shutdown);
            }
            finally
            {
                _flow.Dispose();
                await ObserveCompletionAsync(ready);
            }
        }

        [Test]
        public async Task RunAsync_WhenQueuedCallerCancels_DoesNotReleaseAnotherOperationGate()
        {
            await ShowAsync();
            SemaphoreSlim gate = ReadFlowField<SemaphoreSlim>("_operationGate");
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            Task run = _flow.RunAsync(token => completion.Task).AsTask();
            Task queued = null;
            int calls = 0;

            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                try
                {
                    queued = _flow.RunAsync(token =>
                    {
                        calls++;
                        return UniTask.CompletedTask;
                    }, source.Token).AsTask();
                    Assert.That(queued.IsCompleted, Is.False);
                    source.Cancel();
                    await AsyncAssert.CatchAsync<OperationCanceledException>(() => queued);

                    Assert.That(calls, Is.Zero);
                    Assert.That(gate.CurrentCount, Is.Zero);
                    Assert.That(ReadFlowField<int>("_pendingOperationCount"), Is.EqualTo(1));
                    Assert.That(run.IsCompleted, Is.False);

                    completion.TrySetResult();
                    await run;
                    Assert.That(gate.CurrentCount, Is.EqualTo(1));
                }
                finally
                {
                    completion.TrySetResult();
                    await ObserveCompletionAsync(run);
                    await ObserveCompletionAsync(queued);
                }
            }
        }

        [Test]
        public async Task Dispose_WhenCancellationCallbackThrows_PreservesFailureAndDefersCleanup()
        {
            await ShowAsync();
            SemaphoreSlim gate = ReadFlowField<SemaphoreSlim>("_operationGate");
            CancellationTokenSource shutdown = ReadFlowField<CancellationTokenSource>("_shutdownSource");
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            InvalidOperationException failure = new InvalidOperationException("shutdown callback failure");
            CancellationTokenRegistration registration = default;
            Task run = _flow.RunAsync(token =>
            {
                registration = token.Register(() => throw failure);
                return completion.Task;
            }).AsTask();

            try
            {
                AggregateException actual = Assert.Throws<AggregateException>(() => _flow.Dispose());
                Assert.That(actual.Flatten().InnerExceptions, Does.Contain(failure));
                Assert.That(run.IsCompleted, Is.False);
                AssertResourcesAlive(gate, shutdown);

                completion.TrySetResult();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => run);
                AssertResourcesDisposed(gate, shutdown);
            }
            finally
            {
                completion.TrySetResult();
                await ObserveCompletionAsync(run);
                registration.Dispose();
            }
        }

        [Test]
        public async Task Operations_WhenDisposed_RejectNewAdmission()
        {
            _flow.Dispose();
            int calls = 0;

            await AsyncAssert.ThrowsAsync<ObjectDisposedException>(() => _flow.WaitUntilReadyAsync().AsTask());
            await AsyncAssert.ThrowsAsync<ObjectDisposedException>(() => _flow.ShowAsync().AsTask());
            await AsyncAssert.ThrowsAsync<ObjectDisposedException>(() => _flow.RunAsync(token =>
            {
                calls++;
                return UniTask.CompletedTask;
            }).AsTask());

            Assert.That(calls, Is.Zero);
            Assert.That(ReadFlowField<int>("_pendingOperationCount"), Is.Zero);
        }

        [Test]
        public async Task WaitUntilReadyAsync_WhenAttachedButCancelled_DoesNotReturnSuccess()
        {
            _flow.Attach(_presentation);
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.Cancel();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => _flow.WaitUntilReadyAsync(source.Token).AsTask());
            }

            Assert.That(ReadFlowField<int>("_pendingOperationCount"), Is.Zero);
        }

        [Test]
        public async Task Dispose_WhenLastOperationSettlesInsideCancellation_DefersReleaseUntilCancellationReturns()
        {
            await ShowAsync();
            SemaphoreSlim gate = ReadFlowField<SemaphoreSlim>("_operationGate");
            CancellationTokenSource shutdown = ReadFlowField<CancellationTokenSource>("_shutdownSource");
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            CancellationTokenRegistration registration = default;
            bool callbackInvoked = false;
            bool disposedDuringCallback = true;
            Task run = _flow.RunAsync(token =>
            {
                registration = token.Register(() =>
                {
                    completion.TrySetResult();
                    disposedDuringCallback = ReadFlowField<bool>("_resourcesDisposed");
                    callbackInvoked = true;
                });
                return completion.Task;
            }).AsTask();

            try
            {
                _flow.Dispose();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => run);
                Assert.That(callbackInvoked, Is.True);
                Assert.That(disposedDuringCallback, Is.False);
                AssertResourcesDisposed(gate, shutdown);
                Assert.DoesNotThrow(() => _flow.Dispose());
            }
            finally
            {
                completion.TrySetResult();
                await ObserveCompletionAsync(run);
                registration.Dispose();
            }
        }

        [Test]
        public async Task Attach_WhenProgressCached_ReplaysBeforeReadiness()
        {
            _flow.ReportProgress(0.4f, "cached");
            Task ready = _flow.WaitUntilReadyAsync().AsTask();
            bool readyDuringReplay = true;
            bool lockHeld = true;
            _presentation.OnProgress = () =>
            {
                readyDuringReplay = ready.IsCompleted;
                lockHeld = Monitor.IsEntered(ReadFlowField<object>("_stateLock"));
            };

            _flow.Attach(_presentation);
            await ready;
            Assert.That(readyDuringReplay, Is.False);
            Assert.That(lockHeld, Is.False);
            Assert.That(_presentation.Progress, Is.EqualTo(0.4f));
        }

        [Test]
        public async Task Attach_WhenMultipleWaiters_PublishesReadinessToAll()
        {
            Task first = _flow.WaitUntilReadyAsync().AsTask();
            Task second = _flow.WaitUntilReadyAsync().AsTask();
            Assert.That(first.IsCompleted, Is.False);
            Assert.That(second.IsCompleted, Is.False);

            _flow.Attach(_presentation);
            await Task.WhenAll(first, second);
            Assert.That(ReadFlowField<int>("_pendingOperationCount"), Is.Zero);
        }

        [Test]
        public async Task WaitUntilReadyAsync_WhenOneWaiterCancels_DoesNotCancelOtherWaiters()
        {
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                Task cancelled = _flow.WaitUntilReadyAsync(source.Token).AsTask();
                Task remaining = _flow.WaitUntilReadyAsync().AsTask();
                source.Cancel();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => cancelled);
                Assert.That(remaining.IsCompleted, Is.False);

                _flow.Attach(_presentation);
                await remaining;
            }
        }

        [Test]
        public async Task Attach_WhenProgressReplayThrows_RollsBackAndKeepsWaitersPending()
        {
            _flow.ReportProgress(0.3f, "cached");
            Task ready = _flow.WaitUntilReadyAsync().AsTask();
            InvalidOperationException failure = new InvalidOperationException("replay failed");
            _presentation.OnProgress = () => throw failure;

            Assert.That(Assert.Throws<InvalidOperationException>(() => _flow.Attach(_presentation)), Is.SameAs(failure));
            Assert.That(ready.IsCompleted, Is.False);
            RecordingPresentation replacement = new RecordingPresentation();
            _flow.Attach(replacement);
            await ready;
            Assert.That(replacement.Progress, Is.EqualTo(0.3f));
        }

        [Test]
        public async Task Attach_WhenReplayDetaches_DoesNotPublishInvalidAttachment()
        {
            _flow.ReportProgress(0.2f);
            Task ready = _flow.WaitUntilReadyAsync().AsTask();
            _presentation.OnProgress = () => _flow.Detach(_presentation);

            Assert.Throws<InvalidOperationException>(() => _flow.Attach(_presentation));
            Assert.That(ready.IsCompleted, Is.False);
            _presentation.OnProgress = null;
            _flow.Attach(_presentation);
            await ready;
        }

        [Test]
        public async Task Attach_WhenProgressChangesDuringReplay_AppliesLatestRevision()
        {
            _flow.ReportProgress(0.2f, "old");
            Task ready = _flow.WaitUntilReadyAsync().AsTask();
            _presentation.OnProgress = () =>
            {
                if (_presentation.Progress == 0.2f)
                {
                    _flow.ReportProgress(0.8f, "new");
                }
            };

            _flow.Attach(_presentation);
            await ready;
            Assert.That(_presentation.Progress, Is.EqualTo(0.8f));
            Assert.That(_presentation.MessageLocalizationKey, Is.EqualTo("new"));
            Assert.That(_presentation.ProgressCount, Is.EqualTo(2));
        }

        [Test]
        public void Attach_WhenSamePresentationAlreadyReady_IsIdempotent()
        {
            _flow.ReportProgress(0.5f);
            _flow.Attach(_presentation);
            _flow.Attach(_presentation);
            Assert.That(_presentation.ProgressCount, Is.EqualTo(1));
        }

        [Test]
        public void Attach_WhenDifferentPresentationAlreadyAttached_RejectsNewOwner()
        {
            _flow.Attach(_presentation);
            RecordingPresentation other = new RecordingPresentation();
            Assert.Throws<InvalidOperationException>(() => _flow.Attach(other));
            _flow.ReportProgress(0.6f);
            Assert.That(_presentation.Progress, Is.EqualTo(0.6f));
            Assert.That(other.ProgressCount, Is.Zero);
        }

        [Test]
        public async Task Detach_WhenOldOwnerNotCurrent_PreservesCurrentOwner()
        {
            _flow.Attach(_presentation);
            _flow.Detach(_presentation);
            RecordingPresentation replacement = new RecordingPresentation();
            _flow.Attach(replacement);
            _flow.Detach(_presentation);

            await _flow.WaitUntilReadyAsync().AsTask();
            await _flow.ShowAsync().AsTask();
            Assert.That(replacement.ShowCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Attach_WhenReadinessContinuationDetaches_OtherWaitersRecheckState()
        {
            bool notificationUnderLock = true;
            async UniTask DetachOnReady()
            {
                await _flow.WaitUntilReadyAsync();
                notificationUnderLock = Monitor.IsEntered(ReadFlowField<object>("_stateLock"));
                _flow.Detach(_presentation);
            }

            Task first = DetachOnReady().AsTask();
            Task second = _flow.WaitUntilReadyAsync().AsTask();
            _flow.Attach(_presentation);
            await first;
            Assert.That(notificationUnderLock, Is.False);
            Assert.That(second.IsCompleted, Is.False);

            _flow.Attach(new RecordingPresentation());
            await second;
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task ShowAsync_WhenAttachmentChangesDuringAnimation_DoesNotCommitStaleShow(bool reuseInstance)
        {
            _flow.Attach(_presentation);
            UniTaskCompletionSource animation = new UniTaskCompletionSource();
            _presentation.OnShow = token => animation.Task;
            Task show = _flow.ShowAsync().AsTask();
            RecordingPresentation replacement = reuseInstance ? _presentation : new RecordingPresentation();

            try
            {
                Assert.That(show.IsCompleted, Is.False);
                _flow.Detach(_presentation);
                _flow.Attach(replacement);
                animation.TrySetResult();
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => show);
                Assert.That(ReadFlowField<bool>("_shown"), Is.False);

                replacement.OnShow = null;
                await _flow.ShowAsync().AsTask();
                Assert.That(ReadFlowField<bool>("_shown"), Is.True);
                Assert.That(replacement.ShowCount, Is.EqualTo(reuseInstance ? 2 : 1));
            }
            finally
            {
                animation.TrySetResult();
                await ObserveCompletionAsync(show);
            }
        }

        [Test]
        public async Task RunAsync_WhenAttachmentChangesDuringExecution_AwaitsSettlementAndRejectsSuccess()
        {
            await ShowAsync();
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            Task run = _flow.RunAsync(token => completion.Task).AsTask();

            try
            {
                _flow.Detach(_presentation);
                _flow.Attach(_presentation);
                Assert.That(run.IsCompleted, Is.False);
                completion.TrySetResult();
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => run);
            }
            finally
            {
                completion.TrySetResult();
                await ObserveCompletionAsync(run);
            }
        }

        [Test]
        public async Task Attach_WhenShutdownOccursDuringReplay_DoesNotPublishReadiness()
        {
            _flow.ReportProgress(0.2f);
            Task ready = _flow.WaitUntilReadyAsync().AsTask();
            _presentation.OnProgress = () => _flow.Dispose();

            Assert.Throws<ObjectDisposedException>(() => _flow.Attach(_presentation));
            await AsyncAssert.CatchAsync<OperationCanceledException>(() => ready);
            Assert.That(ReadFlowField<bool>("_presentationReady"), Is.False);
            Assert.That(ReadFlowField<bool>("_resourcesDisposed"), Is.True);
        }

        [TestCase(0f)]
        [TestCase(0.75f)]
        [TestCase(1f)]
        public void LoadingConfig_WhenDurationIsRepresentable_ValidatesAndConverts(float seconds)
        {
            SetMinimumDisplayDuration(seconds);

            Assert.DoesNotThrow(() => _config.Validate());
            Assert.That(_config.GetValidatedMinimumDisplayDuration(), Is.EqualTo(TimeSpan.FromSeconds(seconds)));
            Assert.That(_config.MinimumDisplayDuration, Is.EqualTo(seconds));
        }

        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void LoadingConfig_WhenDurationIsNotFiniteOrNegative_RejectsValue(float seconds)
        {
            SetMinimumDisplayDuration(seconds);

            InvalidOperationException actual = Assert.Throws<InvalidOperationException>(() => _config.Validate());
            Assert.That(actual.Message, Does.Contain("finite, non-negative"));
        }

        [TestCase(float.Epsilon)]
        [TestCase(float.MaxValue)]
        public void LoadingConfig_WhenDurationIsNotRepresentable_RejectsValue(float seconds)
        {
            SetMinimumDisplayDuration(seconds);

            InvalidOperationException actual = Assert.Throws<InvalidOperationException>(() => _config.Validate());
            Assert.That(actual.Message, Does.Contain("TimeSpan"));
            if (seconds == float.MaxValue)
            {
                Assert.That(actual.InnerException, Is.TypeOf<OverflowException>());
            }
        }

        [Test]
        public async Task RunAsync_WhenConfigurationBecomesInvalidBeforeAdmission_DoesNotInvokeOperation()
        {
            await ShowAsync();
            SetMinimumDisplayDuration(float.MaxValue);
            int calls = 0;

            InvalidOperationException actual = await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => _flow.RunAsync(token =>
            {
                calls++;
                return UniTask.CompletedTask;
            }).AsTask());

            Assert.That(actual.InnerException, Is.TypeOf<OverflowException>());
            Assert.That(calls, Is.Zero);
            Assert.That(ReadFlowField<int>("_pendingOperationCount"), Is.Zero);
            Assert.That(ReadFlowField<SemaphoreSlim>("_operationGate").CurrentCount, Is.EqualTo(1));
        }

        [Test]
        public async Task RunAsync_WhenConfigurationChangesInsideOperation_UsesCapturedDuration()
        {
            await ShowAsync();
            UniTaskCompletionSource completion = new UniTaskCompletionSource();
            int calls = 0;
            Task run = _flow.RunAsync(token =>
            {
                calls++;
                SetMinimumDisplayDuration(float.MaxValue);
                return completion.Task;
            }).AsTask();

            try
            {
                Assert.That(run.IsCompleted, Is.False);
                completion.TrySetResult();
                await run;
                Assert.That(calls, Is.EqualTo(1));

                await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => _flow.RunAsync(token =>
                {
                    calls++;
                    return UniTask.CompletedTask;
                }).AsTask());
                Assert.That(calls, Is.EqualTo(1));
            }
            finally
            {
                completion.TrySetResult();
                await ObserveCompletionAsync(run);
            }
        }

        private T ReadFlowField<T>(string fieldName)
        {
            FieldInfo field = typeof(LoadingFlow).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null)
            {
                throw new InvalidOperationException($"LoadingFlow field '{fieldName}' was not found.");
            }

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

        private async Task ShowAsync(float duration = 0f)
        {
            SetMinimumDisplayDuration(duration);
            _flow.Attach(_presentation);
            await _flow.ShowAsync().AsTask();
        }

        private void SetMinimumDisplayDuration(float duration)
        {
            FieldInfo field = typeof(LoadingConfig).GetField("minimumDisplayDuration", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(_config, duration);
        }

        private static async Task ObserveCompletionAsync(Task task)
        {
            if (task == null)
            {
                return;
            }

            try
            {
                await task;
            }
            catch (Exception)
            {
                // The test asserts the outcome; cleanup only ensures settlement.
            }
        }

        private sealed class RecordingPresentation : ILoadingPresentation
        {
            public float Progress { get; private set; }
            public string MessageLocalizationKey { get; private set; }
            public int ShowCount { get; private set; }
            public int ProgressCount { get; private set; }
            public Action OnProgress { get; set; }
            public Func<CancellationToken, UniTask> OnShow { get; set; }

            public void SetProgress(float progress, string messageLocalizationKey = null)
            {
                Progress = progress;
                MessageLocalizationKey = messageLocalizationKey;
                ProgressCount++;
                OnProgress?.Invoke();
            }

            public int HideCount { get; private set; }

            public UniTask ShowAsync(CancellationToken cancellationToken = default)
            {
                ShowCount++;
                return OnShow == null ? UniTask.CompletedTask : OnShow(cancellationToken);
            }

            public UniTask HideAsync(CancellationToken cancellationToken = default)
            {
                HideCount++;
                return UniTask.CompletedTask;
            }
        }
    }
}
