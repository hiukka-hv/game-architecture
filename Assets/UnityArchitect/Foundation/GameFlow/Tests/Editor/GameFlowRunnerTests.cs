using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace UnityArchitect.GameFlow.Tests
{
    [Timeout(10000)]
    public sealed class GameFlowRunnerTests
    {
        private GameObject _runnerObject;

        [TearDown]
        public void TearDown()
        {
            if (_runnerObject != null)
            {
                UnityEngine.Object.DestroyImmediate(_runnerObject);
                _runnerObject = null;
            }
        }

        [Test]
        public void StartApplicationAsync_WhenNotInitialized_RejectsCall()
        {
            GameFlowRunner runner = CreateRunner();

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => runner.StartApplicationAsync());

            Assert.That(exception.Message, Does.Contain("initialized"));
        }

        [Test]
        public async Task StartApplicationAsync_WhenFlowCompletes_AwaitsReadiness()
        {
            TestGameFlow gameFlow = new TestGameFlow();
            GameFlowRunner runner = CreateRunner(gameFlow);

            Task startup = runner.StartApplicationAsync()
                    .AsTask();

            try
            {
                Assert.That(startup.IsCompleted, Is.False);

                gameFlow.Complete();
                await startup;

                Assert.That(gameFlow.RunCount, Is.EqualTo(1));
            }
            finally
            {
                gameFlow.Complete();
                await startup;
            }
        }

        [Test]
        public async Task StartApplicationAsync_WhenCalledAgain_SharesRun()
        {
            TestGameFlow gameFlow = new TestGameFlow();
            GameFlowRunner runner = CreateRunner(gameFlow);

            Task first = runner.StartApplicationAsync()
                    .AsTask();
            Task second = runner.StartApplicationAsync()
                    .AsTask();

            gameFlow.Complete();

            await Task.WhenAll(first, second);

            Assert.That(gameFlow.RunCount, Is.EqualTo(1));
        }

        [Test]
        public async Task StartApplicationAsync_WhenFlowFails_PropagatesFailure()
        {
            TestGameFlow gameFlow = new TestGameFlow();
            GameFlowRunner runner = CreateRunner(gameFlow);
            InvalidOperationException expected =
                new InvalidOperationException(
                    "flow failed");

            Task startup = runner.StartApplicationAsync()
                    .AsTask();

            gameFlow.Fail(expected);

            InvalidOperationException actual = null;

            try
            {
                await startup;
            }
            catch (InvalidOperationException caught)
            {
                actual = caught;
            }

            Assert.That(actual, Is.SameAs(expected));
        }

        [Test]
        public async Task StartApplicationAsync_WhenSecondCallerCancels_RunContinues()
        {
            TestGameFlow gameFlow = new TestGameFlow();
            GameFlowRunner runner = CreateRunner(gameFlow);

            Task shared = runner.StartApplicationAsync()
                    .AsTask();

            try
            {
                using (CancellationTokenSource cancellationSource = new CancellationTokenSource())
                {
                    cancellationSource.Cancel();

                    OperationCanceledException cancellation = null;

                    try
                    {
                        await runner
                            .StartApplicationAsync(cancellationSource.Token)
                            .AsTask();
                    }
                    catch (OperationCanceledException caught)
                    {
                        cancellation = caught;
                    }

                    Assert.That(cancellation, Is.Not.Null);
                }

                gameFlow.Complete();
                await shared;

                Assert.That(gameFlow.RunCount, Is.EqualTo(1));
            }
            finally
            {
                gameFlow.Complete();
                await shared;
            }
        }

        [Test]
        public void Initialize_WhenNullAfterInitialization_Throws()
        {
            GameFlowRunner runner = CreateRunner(new TestGameFlow());

            Assert.Throws<ArgumentNullException>(() => runner.Initialize(null));
        }

        [Test]
        public async Task Initialize_WhenResolutionFails_CommitsNoPartialState()
        {
            TestGameFlow rejectedFlow = new TestGameFlow();
            TestServiceProvider failingProvider = new TestServiceProvider(rejectedFlow)
                {
                    ProvideDiagnostics = false
                };
            GameFlowRunner runner = CreateRunner();

            Assert.Throws<InvalidOperationException>(() => runner.Initialize(failingProvider));
            Assert.That(
                GetField<IGameFlow>(runner, "_gameFlow"),
                Is.Null);
            Assert.That(
                GetField<bool>(runner, "_initialized"),
                Is.False);

            TestGameFlow acceptedFlow = new TestGameFlow();
            runner.Initialize(new TestServiceProvider(acceptedFlow));

            Task startup = runner
                .StartApplicationAsync()
                .AsTask();
            acceptedFlow.Complete();
            await startup;

            Assert.That(rejectedFlow.RunCount, Is.Zero);
            Assert.That(acceptedFlow.RunCount, Is.EqualTo(1));
        }

        [Test]
        public async Task StartApplicationAsync_WhenFirstCallerCancels_PreservesSharedCancellation()
        {
            TestGameFlow gameFlow = new TestGameFlow();
            GameFlowRunner runner = CreateRunner(gameFlow);

            using (CancellationTokenSource cancellationSource = new CancellationTokenSource())
            {
                Task first = runner
                    .StartApplicationAsync(cancellationSource.Token)
                    .AsTask();
                cancellationSource.Cancel();

                OperationCanceledException firstCancellation = null;

                try
                {
                    await first;
                }
                catch (OperationCanceledException exception)
                {
                    firstCancellation = exception;
                }

                OperationCanceledException repeatedCancellation = null;

                try
                {
                    await runner
                        .StartApplicationAsync()
                        .AsTask();
                }
                catch (OperationCanceledException exception)
                {
                    repeatedCancellation = exception;
                }

                Assert.That(firstCancellation, Is.Not.Null);
                Assert.That(firstCancellation.CancellationToken, Is.EqualTo(cancellationSource.Token));
                Assert.That(repeatedCancellation, Is.Not.Null);
                Assert.That(gameFlow.RunCount, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task PerformanceSampling_WhenDisabledDuringRun_ResumesAndStopsOnce()
        {
            TestGameFlow gameFlow = new TestGameFlow();
            GameFlowRunner runner = CreateRunner(gameFlow);
            Task startup = runner
                .StartApplicationAsync()
                .AsTask();

            try
            {
                Assert.That(
                    GetField<bool>(runner, "_isSamplingPerformance"),
                    Is.True);

                InvokePrivate(runner, "OnDisable");

                Assert.That(
                    GetField<bool>(runner, "_isSamplingPerformance"),
                    Is.False);
                Assert.That(
                    GetField<bool>(runner, "_performanceStopRequested"),
                    Is.False);

                InvokePrivate(runner, "OnEnable");

                Assert.That(
                    GetField<bool>(runner, "_isSamplingPerformance"),
                    Is.True);

                gameFlow.Complete();
                await startup;

                Assert.That(
                    GetField<bool>(runner, "_performanceStopRequested"),
                    Is.True);

                InvokePrivate(runner, "LateUpdate");

                Assert.That(
                    GetField<bool>(runner, "_isSamplingPerformance"),
                    Is.False);
                Assert.That(
                    GetField<bool>(runner, "_performanceStopRequested"),
                    Is.False);

                InvokePrivate(runner, "LateUpdate");

                Assert.That(
                    GetField<bool>(runner, "_performanceStopRequested"),
                    Is.False);
            }
            finally
            {
                gameFlow.Complete();
                await startup;
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task StartApplicationAsync_WhenOwnerCancels_WaitsForCleanupAndPreservesOutcome(bool cleanupFails)
        {
            TaskCompletionSource<bool> release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            InvalidOperationException failure = cleanupFails ? new InvalidOperationException("cleanup failed") : null;
            TestGameFlow gameFlow = new TestGameFlow
            {
                RunOverride = token => FinishAfterCleanupAsync(release.Task, token, failure)
            };
            GameFlowRunner runner = CreateRunner(gameFlow);

            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                Task owner = runner.StartApplicationAsync(cancellation.Token).AsTask();
                Task observer = runner.StartApplicationAsync().AsTask();
                try
                {
                    cancellation.Cancel();

                    Assert.That(owner.IsCompleted, Is.False);
                    Assert.That(observer.IsCompleted, Is.False);
                    Assert.That(gameFlow.RunCount, Is.EqualTo(1));

                    release.TrySetResult(true);
                    if (cleanupFails)
                    {
                        InvalidOperationException ownerFailure = Assert.ThrowsAsync<InvalidOperationException>(async () => await owner);
                        InvalidOperationException observerFailure = Assert.ThrowsAsync<InvalidOperationException>(async () => await observer);
                        Assert.That(ownerFailure, Is.SameAs(failure));
                        Assert.That(observerFailure, Is.SameAs(failure));
                    }
                    else
                    {
                        Assert.CatchAsync<OperationCanceledException>(async () => await owner);
                        Assert.CatchAsync<OperationCanceledException>(async () => await observer);
                    }

                    Assert.That(gameFlow.RunCount, Is.EqualTo(1));
                }
                finally
                {
                    release.TrySetResult(true);
                    try
                    {
                        await Task.WhenAll(owner, observer);
                    }
                    catch (Exception) when (owner.IsCanceled || owner.IsFaulted || observer.IsCanceled || observer.IsFaulted)
                    {
                    }
                }
            }
        }

        [Test]
        public async Task StartApplicationAsync_WhenOwnerCancellationIsHandledSuccessfully_PreservesSuccess()
        {
            TaskCompletionSource<bool> release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            TestGameFlow gameFlow = new TestGameFlow
            {
                RunOverride = _ => release.Task.AsUniTask()
            };
            GameFlowRunner runner = CreateRunner(gameFlow);
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                Task owner = runner.StartApplicationAsync(cancellation.Token).AsTask();
                try
                {
                    cancellation.Cancel();
                    Assert.That(owner.IsCompleted, Is.False);

                    release.TrySetResult(true);
                    await owner;
                    await runner.StartApplicationAsync().AsTask();

                    Assert.That(gameFlow.RunCount, Is.EqualTo(1));
                }
                finally
                {
                    release.TrySetResult(true);
                }
            }
        }

        [Test]
        public async Task StartApplicationAsync_WhenObserverCancelsDuringOwnerCleanup_DoesNotCompleteOwnerEarly()
        {
            TaskCompletionSource<bool> release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            TestGameFlow gameFlow = new TestGameFlow
            {
                RunOverride = token => FinishAfterCleanupAsync(release.Task, token)
            };
            GameFlowRunner runner = CreateRunner(gameFlow);
            using (CancellationTokenSource ownerCancellation = new CancellationTokenSource())
            using (CancellationTokenSource observerCancellation = new CancellationTokenSource())
            {
                Task owner = runner.StartApplicationAsync(ownerCancellation.Token).AsTask();
                Task observer = runner.StartApplicationAsync(observerCancellation.Token).AsTask();
                try
                {
                    ownerCancellation.Cancel();
                    observerCancellation.Cancel();

                    Assert.CatchAsync<OperationCanceledException>(async () => await observer);
                    Assert.That(owner.IsCompleted, Is.False);

                    release.TrySetResult(true);
                    Assert.CatchAsync<OperationCanceledException>(async () => await owner);
                    Assert.That(gameFlow.RunCount, Is.EqualTo(1));
                }
                finally
                {
                    release.TrySetResult(true);
                    try
                    {
                        await owner;
                    }
                    catch (OperationCanceledException)
                    {
                    }
                }
            }
        }

        [Test]
        public async Task StartApplicationAsync_WhenFlowCallsRunnerReentrantly_SharesPublishedTask()
        {
            TaskCompletionSource<bool> release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            TestGameFlow gameFlow = new TestGameFlow();
            GameFlowRunner runner = CreateRunner(gameFlow);
            Task observer = null;
            gameFlow.RunOverride = _ =>
            {
                if (gameFlow.RunCount != 1)
                {
                    throw new InvalidOperationException("Startup executed more than once.");
                }

                observer = runner.StartApplicationAsync().AsTask();
                return release.Task.AsUniTask();
            };

            Task owner = runner.StartApplicationAsync().AsTask();
            try
            {
                Assert.That(observer, Is.Not.Null);
                Assert.That(observer.IsCompleted, Is.False);
                Assert.That(owner.IsCompleted, Is.False);

                release.TrySetResult(true);
                await Task.WhenAll(owner, observer);

                Assert.That(gameFlow.RunCount, Is.EqualTo(1));
            }
            finally
            {
                release.TrySetResult(true);
            }
        }

        [Test]
        public async Task StartApplicationAsync_WhenTimeoutCleanupIsRetained_PreservesFailureForRemainingObservers()
        {
            TaskCompletionSource<bool> release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            GameFlowStepTimeoutException timeout = new GameFlowStepTimeoutException(
                "TimedStep", 1f, new OperationCanceledException("attempt exceeded grace"), true);
            GameFlowStepException failure = new GameFlowStepException("Startup", "TimedStep", timeout);
            TestGameFlow gameFlow = new TestGameFlow
            {
                RunOverride = token => FinishAfterCleanupAsync(release.Task, token, failure)
            };
            GameFlowRunner runner = CreateRunner(gameFlow);

            using (CancellationTokenSource observerCancellation = new CancellationTokenSource())
            {
                Task owner = runner.StartApplicationAsync().AsTask();
                Task observer = runner.StartApplicationAsync(observerCancellation.Token).AsTask();
                Task remaining = runner.StartApplicationAsync().AsTask();
                try
                {
                    observerCancellation.Cancel();
                    OperationCanceledException cancellation = Assert.CatchAsync<OperationCanceledException>(async () => await observer);
                    Assert.That(cancellation.CancellationToken, Is.EqualTo(observerCancellation.Token));
                    Assert.That(owner.IsCompleted, Is.False);
                    Assert.That(remaining.IsCompleted, Is.False);
                    Assert.That(gameFlow.RunCount, Is.EqualTo(1));

                    release.TrySetResult(true);
                    GameFlowStepException ownerFailure = Assert.ThrowsAsync<GameFlowStepException>(async () => await owner);
                    GameFlowStepException observerFailure = Assert.ThrowsAsync<GameFlowStepException>(async () => await remaining);
                    Assert.That(ownerFailure, Is.SameAs(failure));
                    Assert.That(observerFailure, Is.SameAs(failure));
                    Assert.That(((GameFlowStepTimeoutException)ownerFailure.InnerException).AttemptAbandoned, Is.True);
                    Assert.That(gameFlow.RunCount, Is.EqualTo(1));
                }
                finally
                {
                    release.TrySetResult(true);
                    try
                    {
                        await Task.WhenAll(owner, remaining);
                    }
                    catch (Exception) when (owner.IsFaulted && remaining.IsFaulted)
                    {
                        // Test-controlled terminal failure is observed above.
                    }
                }
            }
        }

        [Test]
        public async Task PerformanceSampling_WhenCleanupRepeated_DoesNotAffectStartupOutcome()
        {
            TestGameFlow gameFlow = new TestGameFlow();
            GameFlowRunner runner = CreateRunner(gameFlow);
            Task startup = runner.StartApplicationAsync().AsTask();
            try
            {
                InvokePrivate(runner, "OnDisable");
                InvokePrivate(runner, "OnDisable");
                Assert.That(GetField<bool>(runner, "_ownsMainThreadRecorder"), Is.False);
                Assert.That(GetField<bool>(runner, "_ownsGcAllocatedRecorder"), Is.False);
                Assert.That(startup.IsCompleted, Is.False);
            }
            finally
            {
                gameFlow.Complete();
                await startup;
                InvokePrivate(runner, "LateUpdate");
            }
            Assert.That(gameFlow.RunCount, Is.EqualTo(1));
            Assert.That(GetField<bool>(runner, "_isSamplingPerformance"), Is.False);
        }

        private static async UniTask FinishAfterCleanupAsync(Task cleanup, CancellationToken cancellationToken, Exception failure = null)
        {
            await cleanup;
            if (failure != null)
            {
                throw failure;
            }

            cancellationToken.ThrowIfCancellationRequested();
        }

        private GameFlowRunner CreateRunner(TestGameFlow gameFlow)
        {
            GameFlowRunner runner = CreateRunner();

            runner.Initialize(new TestServiceProvider(gameFlow));

            return runner;
        }

        private GameFlowRunner CreateRunner()
        {
            _runnerObject = new GameObject(nameof(GameFlowRunnerTests));

            GameFlowRunner runner = _runnerObject.AddComponent<GameFlowRunner>();
            return runner;
        }

        private static TField GetField<TField>(GameFlowRunner runner, string fieldName)
        {
            System.Reflection.FieldInfo field =
                typeof(GameFlowRunner).GetField(
                    fieldName,
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic);

            Assert.That(field, Is.Not.Null);
            return (TField)field.GetValue(runner);
        }

        private static void InvokePrivate(GameFlowRunner runner, string methodName)
        {
            System.Reflection.MethodInfo method =
                typeof(GameFlowRunner).GetMethod(
                    methodName,
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic);

            Assert.That(method, Is.Not.Null);
            method.Invoke(runner, null);
        }

        private sealed class TestGameFlow : IGameFlow
        {
            private readonly TaskCompletionSource<bool> _completion =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public bool IsCompleted => _completion.Task.Status == TaskStatus.RanToCompletion;

            public int RunCount { get; private set; }
            public Func<CancellationToken, UniTask> RunOverride { get; set; }

            public UniTask RunAsync(CancellationToken cancellationToken = default)
            {
                RunCount++;
                if (RunOverride != null)
                {
                    return RunOverride(cancellationToken);
                }

                return _completion.Task
                    .AsUniTask()
                    .AttachExternalCancellation(cancellationToken);
            }

            public void Complete()
            {
                _completion.TrySetResult(true);
            }

            public void Fail(Exception exception)
            {
                _completion.TrySetException(exception);
            }
        }

        private sealed class TestServiceProvider : IServiceProvider
        {
            private readonly IGameFlow _gameFlow;
            private object _diagnostics;

            public bool ProvideDiagnostics { get; set; } = true;

            public TestServiceProvider(IGameFlow gameFlow)
            {
                _gameFlow = gameFlow;
            }

            public object GetService(Type serviceType)
            {
                if (serviceType == typeof(IGameFlow))
                {
                    return _gameFlow;
                }

                if (string.Equals(
                        serviceType.FullName,
                        "UnityArchitect.GameFlow.GameFlowDiagnostics",
                        StringComparison.Ordinal))
                {
                    if (!ProvideDiagnostics)
                    {
                        return null;
                    }

                    if (_diagnostics == null)
                    {
                        _diagnostics = Activator.CreateInstance(serviceType, true);
                    }

                    return _diagnostics;
                }

                return null;
            }
        }
    }
}
