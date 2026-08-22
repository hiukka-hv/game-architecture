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

        private GameFlowRunner CreateRunner(
            TestGameFlow gameFlow)
        {
            _runnerObject =
                new GameObject(
                    nameof(GameFlowRunnerTests));

            GameFlowRunner runner =
                _runnerObject.AddComponent<GameFlowRunner>();

            runner.Initialize(
                new TestServiceProvider(
                    gameFlow));

            return runner;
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
