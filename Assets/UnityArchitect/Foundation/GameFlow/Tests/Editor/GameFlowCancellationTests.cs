using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.GameFlow.Tests
{
    [Timeout(10000)]
    public sealed class GameFlowCancellationTests
    {
        private readonly List<UnityEngine.Object> _createdObjects =
            new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _createdObjects.Count - 1;
                 index >= 0;
                 index--)
            {
                UnityEngine.Object.DestroyImmediate(
                    _createdObjects[index]);
            }

            _createdObjects.Clear();
        }

        [Test]
        public async Task RunAsync_WhenCallerCancels_PreservesCallerToken()
        {
            BlockingStep step = CreateAsset<BlockingStep>();
            step.name = "Blocking";
            IApplication application = BuildApplication(
                GameFlowExecutionMode.Sequential,
                step);

            try
            {
                IGameFlow flow =
                    application.Services.GetRequiredService<IGameFlow>();

                using (CancellationTokenSource cancellation =
                       new CancellationTokenSource())
                {
                    Task run = flow.RunAsync(cancellation.Token).AsTask();
                    await step.Started;
                    cancellation.Cancel();

                    OperationCanceledException actual = null;

                    try
                    {
                        await run;
                    }
                    catch (OperationCanceledException exception)
                    {
                        actual = exception;
                    }

                    Assert.That(actual, Is.Not.Null);
                    Assert.That(
                        actual.CancellationToken,
                        Is.EqualTo(cancellation.Token));
                }

                Assert.That(step.CleanupCompleted, Is.True);
                AssertCancellationEvidence(application);
            }
            finally
            {
                application.Dispose();
            }
        }

        [Test]
        public async Task Dispose_WhenRunIsActive_CancelsAndIsRepeatable()
        {
            BlockingStep step = CreateAsset<BlockingStep>();
            step.name = "Blocking";
            IApplication application = BuildApplication(
                GameFlowExecutionMode.Sequential,
                step);

            try
            {
                IGameFlow flow =
                    application.Services.GetRequiredService<IGameFlow>();
                IDisposable disposable = (IDisposable)flow;
                Task run = flow.RunAsync().AsTask();
                await step.Started;

                Assert.DoesNotThrow(disposable.Dispose);
                Assert.DoesNotThrow(disposable.Dispose);

                Assert.CatchAsync<OperationCanceledException>(
                    async () => await run);
                Assert.That(step.CleanupCompleted, Is.True);
                AssertCancellationEvidence(application);
            }
            finally
            {
                application.Dispose();
            }
        }

        [Test]
        public async Task Dispose_WhenCancellationCallbackFails_FinalizesState()
        {
            InvalidOperationException callbackFailure =
                new InvalidOperationException("dispose callback failed");
            BlockingStep step = CreateAsset<BlockingStep>();
            step.name = "Blocking";
            IApplication application = BuildApplication(
                GameFlowExecutionMode.Sequential,
                step);

            try
            {
                IGameFlow flow =
                    application.Services.GetRequiredService<IGameFlow>();
                IDisposable disposable = (IDisposable)flow;
                Task run = flow.RunAsync().AsTask();
                await step.Started;

                using (CancellationTokenRegistration registration =
                       step.ReceivedToken.Register(
                           state => throw (Exception)state,
                           callbackFailure))
                {
                    InvalidOperationException actual =
                        Assert.Throws<InvalidOperationException>(
                            disposable.Dispose);

                    Assert.That(actual.InnerException, Is.Not.Null);
                    Assert.That(
                        actual.Message,
                        Does.Contain("remains disposed"));
                }

                Assert.DoesNotThrow(disposable.Dispose);
                Assert.CatchAsync<OperationCanceledException>(
                    async () => await run);
                Assert.That(step.CleanupCompleted, Is.True);
                AssertCancellationEvidence(application);
            }
            finally
            {
                application.Dispose();
            }
        }

        [Test]
        public async Task ParallelFailure_CancelsAndAwaitsPeerCleanup()
        {
            TaskCompletionSource<bool> failureRelease =
                CreateCompletionSource();
            InvalidOperationException failure =
                new InvalidOperationException("parallel failed");
            CoordinatedFailureStep failing =
                CreateAsset<CoordinatedFailureStep>();
            failing.name = "Fail";
            failing.FailureRelease = failureRelease.Task;
            failing.Failure = failure;
            ParallelPeerStep peer = CreateAsset<ParallelPeerStep>();
            peer.name = "Peer";
            ExpectFailureWarning();
            IApplication application = BuildApplication(
                GameFlowExecutionMode.Parallel,
                failing,
                peer);

            try
            {
                IGameFlow flow =
                    application.Services.GetRequiredService<IGameFlow>();
                GameFlowStepException actual = null;
                Task run = flow.RunAsync().AsTask();
                await peer.Started;
                failureRelease.TrySetResult(true);

                try
                {
                    await run;
                }
                catch (GameFlowStepException exception)
                {
                    actual = exception;
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.InnerException, Is.SameAs(failure));
                Assert.That(peer.CleanupCompleted, Is.True);

                GameFlowDiagnosticsSnapshot diagnostics = application.Services
                    .GetRequiredService<IGameFlowDiagnostics>()
                    .GetSnapshot();
                Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Failed));
                Assert.That(diagnostics.Steps, Has.Count.EqualTo(2));
                Assert.That(diagnostics.Steps[0].Action, Is.EqualTo("abort"));
                Assert.That(diagnostics.Steps[1].State, Is.EqualTo(GameFlowStepState.Cancelled));
            }
            finally
            {
                application.Dispose();
            }
        }

        [Test]
        public async Task ParallelFailure_WhenPeerCallbackFails_PreservesOriginalFailure()
        {
            TaskCompletionSource<bool> failureRelease =
                CreateCompletionSource();
            InvalidOperationException failure =
                new InvalidOperationException("parallel failed");
            CoordinatedFailureStep failing =
                CreateAsset<CoordinatedFailureStep>();
            failing.name = "Fail";
            failing.FailureRelease = failureRelease.Task;
            failing.Failure = failure;
            ParallelPeerStep peer = CreateAsset<ParallelPeerStep>();
            peer.name = "Peer";
            InvalidOperationException callbackFailure =
                new InvalidOperationException("peer callback failed");
            ExpectFailureWarning();
            LogAssert.Expect(
                LogType.Exception,
                new Regex(
                    "peer callback failed",
                    RegexOptions.Singleline));
            IApplication application = BuildApplication(
                GameFlowExecutionMode.Parallel,
                failing,
                peer);

            try
            {
                IGameFlow flow =
                    application.Services.GetRequiredService<IGameFlow>();
                GameFlowStepException actual = null;
                Task run = flow.RunAsync().AsTask();
                await peer.Started;

                using (CancellationTokenRegistration registration =
                       peer.ReceivedToken.Register(
                           state => throw (Exception)state,
                           callbackFailure))
                {
                    failureRelease.TrySetResult(true);

                    try
                    {
                        await run;
                    }
                    catch (GameFlowStepException exception)
                    {
                        actual = exception;
                    }
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.InnerException, Is.SameAs(failure));
                Assert.That(peer.CleanupCompleted, Is.True);
            }
            finally
            {
                application.Dispose();
            }
        }

        private IApplication BuildApplication(
            GameFlowExecutionMode executionMode,
            params GameFlowStep[] steps)
        {
            GameFlowPhase phase = new GameFlowPhase();
            SetField(phase, "name", "Startup");
            SetField(phase, "executionMode", executionMode);
            SetField(phase, "steps", steps);

            GameFlowPipelineConfig pipeline =
                CreateAsset<GameFlowPipelineConfig>();
            SetField(pipeline, "phases", new[] { phase });

            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton(pipeline);
            builder.Modules.Add(new GameFlowModule());
            return builder.Build();
        }

        private static void AssertCancellationEvidence(
            IApplication application)
        {
            GameFlowDiagnosticsSnapshot diagnostics = application.Services
                .GetRequiredService<IGameFlowDiagnostics>()
                .GetSnapshot();
            GameFlowProgressSnapshot progress = application.Services
                .GetRequiredService<IGameFlowProgress>()
                .GetSnapshot();

            Assert.That(
                diagnostics.State,
                Is.EqualTo(GameFlowRunState.Cancelled));
            Assert.That(diagnostics.Steps, Has.Count.EqualTo(1));
            Assert.That(
                diagnostics.Steps[0].State,
                Is.EqualTo(GameFlowStepState.Cancelled));
            Assert.That(
                progress.Entries[0].State,
                Is.EqualTo(GameFlowProgressState.Cancelled));
        }

        private static TaskCompletionSource<bool> CreateCompletionSource()
        {
            return new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static void ExpectFailureWarning()
        {
            LogAssert.Expect(
                LogType.Warning,
                new Regex(
                    "Game flow phase 'Startup', step 'Fail'.*action: abort",
                    RegexOptions.Singleline));
        }

        private TAsset CreateAsset<TAsset>()
            where TAsset : ScriptableObject
        {
            TAsset asset = ScriptableObject.CreateInstance<TAsset>();
            _createdObjects.Add(asset);
            return asset;
        }

        private static void SetField<TTarget, TValue>(
            TTarget target,
            string fieldName,
            TValue value)
        {
            FieldInfo field = typeof(TTarget).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(
                field,
                Is.Not.Null,
                $"Expected serialized field '{fieldName}'.");
            field.SetValue(target, value);
        }

        private sealed class BlockingStep : GameFlowStep
        {
            private readonly TaskCompletionSource<bool> _started =
                CreateCompletionSource();
            private readonly TaskCompletionSource<bool> _completion =
                CreateCompletionSource();

            public Task Started => _started.Task;

            public CancellationToken ReceivedToken { get; private set; }

            public bool CleanupCompleted { get; private set; }

            public override async UniTask ExecuteAsync(
                GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                ReceivedToken = cancellationToken;
                _started.TrySetResult(true);

                try
                {
                    await _completion.Task
                        .AsUniTask()
                        .AttachExternalCancellation(
                            cancellationToken);
                }
                finally
                {
                    CleanupCompleted = true;
                }
            }
        }

        private sealed class CoordinatedFailureStep : GameFlowStep
        {
            public Task FailureRelease { get; set; }

            public Exception Failure { get; set; }

            public override async UniTask ExecuteAsync(
                GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                await FailureRelease
                    .AsUniTask()
                    .AttachExternalCancellation(
                        cancellationToken);
                throw Failure;
            }
        }

        private sealed class ParallelPeerStep : GameFlowStep
        {
            private readonly TaskCompletionSource<bool> _completion =
                CreateCompletionSource();
            private readonly TaskCompletionSource<bool> _started =
                CreateCompletionSource();

            public Task Started => _started.Task;

            public CancellationToken ReceivedToken { get; private set; }

            public bool CleanupCompleted { get; private set; }

            public override async UniTask ExecuteAsync(
                GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                ReceivedToken = cancellationToken;
                _started.TrySetResult(true);

                try
                {
                    await _completion.Task
                        .AsUniTask()
                        .AttachExternalCancellation(
                            cancellationToken);
                }
                finally
                {
                    CleanupCompleted = true;
                }
            }
        }
    }
}
