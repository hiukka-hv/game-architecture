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
                UnityEngine.Object.DestroyImmediate(
                    _runnerObject);
                _runnerObject = null;
            }
        }

        [Test]
        public void StartApplicationAsync_WhenNotInitialized_RejectsCall()
        {
            GameFlowRunner runner = CreateRunner();

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => runner.StartApplicationAsync());

            Assert.That(exception.Message, Does.Contain("initialized"));
        }

        [Test]
        public async Task StartApplicationAsync_WhenFlowCompletes_AwaitsReadiness()
        {
            TestGameFlow gameFlow =
                new TestGameFlow();
            GameFlowRunner runner =
                CreateRunner(gameFlow);

            Task startup =
                runner
                    .StartApplicationAsync()
                    .AsTask();

            Assert.That(
                startup.IsCompleted,
                Is.False);

            gameFlow.Complete();
            await startup;

            Assert.That(
                gameFlow.RunCount,
                Is.EqualTo(1));
        }

        [Test]
        public async Task StartApplicationAsync_WhenCalledAgain_SharesRun()
        {
            TestGameFlow gameFlow =
                new TestGameFlow();
            GameFlowRunner runner =
                CreateRunner(gameFlow);

            Task first =
                runner
                    .StartApplicationAsync()
                    .AsTask();
            Task second =
                runner
                    .StartApplicationAsync()
                    .AsTask();

            gameFlow.Complete();

            await Task.WhenAll(
                first,
                second);

            Assert.That(
                gameFlow.RunCount,
                Is.EqualTo(1));
        }

        [Test]
        public async Task StartApplicationAsync_WhenFlowFails_PropagatesFailure()
        {
            TestGameFlow gameFlow =
                new TestGameFlow();
            GameFlowRunner runner =
                CreateRunner(gameFlow);
            InvalidOperationException expected =
                new InvalidOperationException(
                    "flow failed");

            Task startup =
                runner
                    .StartApplicationAsync()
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

            Assert.That(
                actual,
                Is.SameAs(expected));
        }

        [Test]
        public async Task StartApplicationAsync_WhenSecondCallerCancels_RunContinues()
        {
            TestGameFlow gameFlow =
                new TestGameFlow();
            GameFlowRunner runner =
                CreateRunner(gameFlow);

            Task shared =
                runner
                    .StartApplicationAsync()
                    .AsTask();

            using (CancellationTokenSource cancellationSource =
                   new CancellationTokenSource())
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

                Assert.That(
                    cancellation,
                    Is.Not.Null);
            }

            gameFlow.Complete();
            await shared;

            Assert.That(
                gameFlow.RunCount,
                Is.EqualTo(1));
        }

        [Test]
        public void Initialize_WhenNullAfterInitialization_Throws()
        {
            GameFlowRunner runner =
                CreateRunner(
                    new TestGameFlow());

            Assert.Throws<ArgumentNullException>(
                () => runner.Initialize(null));
        }

        [Test]
        public async Task Initialize_WhenResolutionFails_CommitsNoPartialState()
        {
            TestGameFlow rejectedFlow =
                new TestGameFlow();
            TestServiceProvider failingProvider =
                new TestServiceProvider(rejectedFlow)
                {
                    ProvideDiagnostics = false
                };
            GameFlowRunner runner =
                CreateRunner();

            Assert.Throws<InvalidOperationException>(
                () => runner.Initialize(failingProvider));
            Assert.That(
                GetField<IGameFlow>(runner, "_gameFlow"),
                Is.Null);
            Assert.That(
                GetField<bool>(runner, "_initialized"),
                Is.False);

            TestGameFlow acceptedFlow =
                new TestGameFlow();
            runner.Initialize(
                new TestServiceProvider(acceptedFlow));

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
            TestGameFlow gameFlow =
                new TestGameFlow();
            GameFlowRunner runner =
                CreateRunner(gameFlow);

            using (CancellationTokenSource cancellationSource =
                   new CancellationTokenSource())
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
                Assert.That(
                    firstCancellation.CancellationToken,
                    Is.EqualTo(cancellationSource.Token));
                Assert.That(repeatedCancellation, Is.Not.Null);
                Assert.That(gameFlow.RunCount, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task PerformanceSampling_WhenDisabledDuringRun_ResumesAndStopsOnce()
        {
            TestGameFlow gameFlow =
                new TestGameFlow();
            GameFlowRunner runner =
                CreateRunner(gameFlow);
            Task startup = runner
                .StartApplicationAsync()
                .AsTask();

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

        private GameFlowRunner CreateRunner(
            TestGameFlow gameFlow)
        {
            GameFlowRunner runner =
                CreateRunner();

            runner.Initialize(
                new TestServiceProvider(
                    gameFlow));

            return runner;
        }

        private GameFlowRunner CreateRunner()
        {
            _runnerObject =
                new GameObject(
                    nameof(GameFlowRunnerTests));

            GameFlowRunner runner =
                _runnerObject.AddComponent<GameFlowRunner>();
            return runner;
        }

        private static TField GetField<TField>(
            GameFlowRunner runner,
            string fieldName)
        {
            System.Reflection.FieldInfo field =
                typeof(GameFlowRunner).GetField(
                    fieldName,
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic);

            Assert.That(field, Is.Not.Null);
            return (TField)field.GetValue(runner);
        }

        private static void InvokePrivate(
            GameFlowRunner runner,
            string methodName)
        {
            System.Reflection.MethodInfo method =
                typeof(GameFlowRunner).GetMethod(
                    methodName,
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic);

            Assert.That(method, Is.Not.Null);
            method.Invoke(runner, null);
        }

        private sealed class TestGameFlow :
            IGameFlow
        {
            private readonly TaskCompletionSource<bool> _completion =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            public bool IsCompleted =>
                _completion.Task.Status ==
                TaskStatus.RanToCompletion;

            public int RunCount { get; private set; }

            public UniTask RunAsync(
                CancellationToken cancellationToken = default)
            {
                RunCount++;

                return _completion.Task
                    .AsUniTask()
                    .AttachExternalCancellation(
                        cancellationToken);
            }

            public void Complete()
            {
                _completion.TrySetResult(true);
            }

            public void Fail(
                Exception exception)
            {
                _completion.TrySetException(
                    exception);
            }
        }

        private sealed class TestServiceProvider :
            IServiceProvider
        {
            private readonly IGameFlow _gameFlow;
            private object _diagnostics;

            public bool ProvideDiagnostics { get; set; } = true;

            public TestServiceProvider(
                IGameFlow gameFlow)
            {
                _gameFlow = gameFlow;
            }

            public object GetService(
                Type serviceType)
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
                        _diagnostics = Activator.CreateInstance(
                            serviceType,
                            true);
                    }

                    return _diagnostics;
                }

                return null;
            }
        }
    }
}
