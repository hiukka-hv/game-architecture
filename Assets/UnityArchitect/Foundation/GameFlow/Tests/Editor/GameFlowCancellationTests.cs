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
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _createdObjects.Count - 1;
                 index >= 0;
                 index--)
            {
                UnityEngine.Object.DestroyImmediate(_createdObjects[index]);
            }

            _createdObjects.Clear();
        }

        [Test]
        public async Task RunAsync_WhenCallerCancels_PreservesCallerToken()
        {
            BlockingStep step = CreateAsset<BlockingStep>();
            step.name = "Blocking";
            IApplication application = BuildApplication(GameFlowExecutionMode.Sequential, step);

            try
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();

                using (CancellationTokenSource cancellation = new CancellationTokenSource())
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
                    Assert.That(actual.CancellationToken, Is.EqualTo(cancellation.Token));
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
            IApplication application = BuildApplication(GameFlowExecutionMode.Sequential, step);

            try
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                IDisposable disposable = (IDisposable)flow;
                Task run = flow.RunAsync().AsTask();
                await step.Started;

                Assert.DoesNotThrow(disposable.Dispose);
                Assert.DoesNotThrow(disposable.Dispose);

                await ExpectAsync<OperationCanceledException>(run);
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
            IApplication application = BuildApplication(GameFlowExecutionMode.Sequential, step);

            try
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                IDisposable disposable = (IDisposable)flow;
                Task run = flow.RunAsync().AsTask();
                await step.Started;

                using (CancellationTokenRegistration registration =
                       step.ReceivedToken.Register(state => throw (Exception)state, callbackFailure))
                {
                    InvalidOperationException actual = Assert.Throws<InvalidOperationException>(disposable.Dispose);

                    Assert.That(actual.InnerException, Is.Not.Null);
                    Assert.That(actual.Message, Does.Contain("remains disposed"));
                }

                Assert.DoesNotThrow(disposable.Dispose);
                await ExpectAsync<OperationCanceledException>(run);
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
            TaskCompletionSource<bool> failureRelease = CreateCompletionSource();
            InvalidOperationException failure =
                new InvalidOperationException("parallel failed");
            CoordinatedFailureStep failing = CreateAsset<CoordinatedFailureStep>();
            failing.name = "Fail";
            failing.FailureRelease = failureRelease.Task;
            failing.Failure = failure;
            ParallelPeerStep peer = CreateAsset<ParallelPeerStep>();
            peer.name = "Peer";
            ExpectFailureWarning();
            IApplication application = BuildApplication(GameFlowExecutionMode.Parallel, failing, peer);

            try
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                GameFlowStepException actual = null;
                Task run = flow.RunAsync().AsTask();

                try
                {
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
                    failureRelease.TrySetResult(true);
                    try
                    {
                        await run;
                    }
                    catch (GameFlowStepException exception) when (ReferenceEquals(exception.InnerException, failure))
                    {
                        // The test body verifies the expected terminal outcome.
                    }
                }
            }
            finally
            {
                application.Dispose();
            }
        }

        [Test]
        public async Task ParallelFailure_WhenPeerCallbackFails_PreservesOriginalFailure()
        {
            TaskCompletionSource<bool> failureRelease = CreateCompletionSource();
            InvalidOperationException failure =
                new InvalidOperationException("parallel failed");
            CoordinatedFailureStep failing = CreateAsset<CoordinatedFailureStep>();
            failing.name = "Fail";
            failing.FailureRelease = failureRelease.Task;
            failing.Failure = failure;
            ParallelPeerStep peer = CreateAsset<ParallelPeerStep>();
            peer.name = "Peer";
            InvalidOperationException callbackFailure =
                new InvalidOperationException("peer callback failed");
            ExpectFailureWarning();
            LogAssert.Expect(LogType.Exception, new Regex( "peer callback failed", RegexOptions.Singleline));
            IApplication application = BuildApplication(GameFlowExecutionMode.Parallel, failing, peer);

            try
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                GameFlowStepException actual = null;
                Task run = flow.RunAsync().AsTask();

                try
                {
                    await peer.Started;

                    using (CancellationTokenRegistration registration =
                           peer.ReceivedToken.Register(state => throw (Exception)state, callbackFailure))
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
                    failureRelease.TrySetResult(true);
                    try
                    {
                        await run;
                    }
                    catch (GameFlowStepException exception) when (ReferenceEquals(exception.InnerException, failure))
                    {
                        // The test body verifies the expected terminal outcome.
                    }
                }
            }
            finally
            {
                application.Dispose();
            }
        }

        [TestCase(true, GameFlowFailureMode.Abort, false)]
        [TestCase(false, GameFlowFailureMode.Abort, false)]
        [TestCase(true, GameFlowFailureMode.RetryThenAbort, false)]
        [TestCase(true, GameFlowFailureMode.Abort, true)]
        public async Task ParallelFailures_WhenNotificationIsCancelled_SelectsFailureByPriority(
            bool heldStepFirst, GameFlowFailureMode heldFailureMode, bool cancelParent)
        {
            TaskCompletionSource<bool> heldRelease = CreateCompletionSource();
            TaskCompletionSource<bool> peerRelease = CreateCompletionSource();
            InvalidOperationException heldFailure = new InvalidOperationException("held step failed");
            InvalidOperationException peerFailure = new InvalidOperationException("peer step failed");
            CoordinatedFailureStep held = CreateAsset<CoordinatedFailureStep>();
            held.name = "Held";
            held.FailureRelease = heldRelease.Task;
            held.Failure = heldFailure;
            SetField<GameFlowStep, GameFlowFailureMode>(held, "failureMode", heldFailureMode);
            bool retryable = heldFailureMode == GameFlowFailureMode.RetryThenAbort;
            if (retryable)
            {
                SetField<GameFlowStep, int>(held, "maxRetryCount", 1);
            }

            CoordinatedFailureStep peer = CreateAsset<CoordinatedFailureStep>();
            peer.name = "PeerFailure";
            peer.FailureRelease = peerRelease.Task;
            peer.Failure = peerFailure;
            SetField<GameFlowStep, GameFlowFailureMode>(peer, "failureMode", GameFlowFailureMode.Abort);
            CountingStep next = CreateAsset<CountingStep>();
            GameFlowPhase parallel = heldStepFirst
                ? CreatePhase(GameFlowExecutionMode.Parallel, held, peer)
                : CreatePhase(GameFlowExecutionMode.Parallel, peer, held);
            GameFlowPhase following = CreatePhase(GameFlowExecutionMode.Sequential, next);
            SetField(following, "name", "Following");

            GatedFailureHandler handler = new GatedFailureHandler(held);
            ExpectFailureWarning(peer.name);

            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            using (IApplication application = BuildApplication(new[] { parallel, following }, handler))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                Task run = flow.RunAsync(cancellation.Token).AsTask();
                bool completedBeforeRelease;
                try
                {
                    heldRelease.TrySetResult(true);
                    await handler.Entered;
                    peerRelease.TrySetResult(true);
                    await handler.CancellationRequested;
                    if (cancelParent)
                    {
                        cancellation.Cancel();
                    }

                    completedBeforeRelease = run.IsCompleted;
                }
                finally
                {
                    heldRelease.TrySetResult(true);
                    peerRelease.TrySetResult(true);
                    handler.Release();
                }

                Exception actual = null;
                try
                {
                    await run;
                }
                catch (Exception exception)
                {
                    actual = exception;
                }

                Assert.That(completedBeforeRelease, Is.False);
                Assert.That(handler.Completed, Is.True);
                Assert.That(flow.IsCompleted, Is.False);
                Assert.That(next.ExecutionCount, Is.Zero);
                if (cancelParent)
                {
                    Assert.That(actual, Is.InstanceOf<OperationCanceledException>());
                    Assert.That(((OperationCanceledException)actual).CancellationToken, Is.EqualTo(cancellation.Token));
                }
                else
                {
                    Assert.That(actual, Is.TypeOf<GameFlowStepException>());
                    Exception expected = heldStepFirst && !retryable ? heldFailure : peerFailure;
                    Assert.That(actual.InnerException, Is.SameAs(expected));
                }

                int heldIndex = heldStepFirst ? 0 : 1;
                int peerIndex = heldStepFirst ? 1 : 0;
                GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                GameFlowProgressSnapshot progress = application.Services.GetRequiredService<IGameFlowProgress>().GetSnapshot();
                Assert.That(diagnostics.State, Is.EqualTo(cancelParent ? GameFlowRunState.Cancelled : GameFlowRunState.Failed));
                Assert.That(diagnostics.Steps, Has.Count.EqualTo(2));
                Assert.That(diagnostics.Steps[heldIndex].State, Is.EqualTo(GameFlowStepState.Failed));
                Assert.That(diagnostics.Steps[heldIndex].Action, Is.EqualTo(retryable ? "retry" : "abort"));
                Assert.That(diagnostics.Steps[heldIndex].Error, Does.Contain(heldFailure.Message));
                Assert.That(diagnostics.Steps[peerIndex].State, Is.EqualTo(GameFlowStepState.Failed));
                Assert.That(diagnostics.Steps[peerIndex].Error, Does.Contain(peerFailure.Message));
                Assert.That(progress.Entries[heldIndex].State,
                    Is.EqualTo(retryable ? GameFlowProgressState.Cancelled : GameFlowProgressState.Failed));
                Assert.That(progress.Entries[peerIndex].State, Is.EqualTo(GameFlowProgressState.Failed));
                Assert.That(progress.Entries[2].State, Is.EqualTo(GameFlowProgressState.Pending));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task RunAsync_WhenConditionCancelsBeforeReturning_DoesNotAdmitPhase(bool shouldExecute)
        {
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                CountingStep step = CreateAsset<CountingStep>();
                CancellingCondition condition = CreateAsset<CancellingCondition>();
                condition.Cancel = cancellation.Cancel;
                condition.ShouldExecute = shouldExecute;
                GameFlowPhase phase = CreatePhase(GameFlowExecutionMode.Sequential, step);
                SetField(phase, "condition", condition);

                using (IApplication application = BuildApplication(phase))
                {
                    await AssertBoundaryCancellationAsync(application, cancellation.Token, GameFlowProgressState.Pending, 0);
                    Assert.That(condition.EvaluationCount, Is.EqualTo(1));
                    Assert.That(step.ExecutionCount, Is.Zero);
                }
            }
        }

        [Test]
        public async Task RunAsync_WhenScopeCancelsAfterOperation_PreservesCompletedAttempt()
        {
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                CountingStep step = CreateAsset<CountingStep>();
                CancellingScope scope = CreateAsset<CancellingScope>();
                scope.Cancel = cancellation.Cancel;
                GameFlowPhase phase = CreatePhase(GameFlowExecutionMode.Sequential, step);
                SetField(phase, "scope", scope);

                using (IApplication application = BuildApplication(phase))
                {
                    await AssertBoundaryCancellationAsync(application, cancellation.Token, GameFlowProgressState.Completed, 1);
                    Assert.That(scope.OperationCompleted, Is.True);
                    Assert.That(step.ExecutionCount, Is.EqualTo(1));
                }
            }
        }

        [TestCase(GameFlowExecutionMode.Sequential, false)]
        [TestCase(GameFlowExecutionMode.Sequential, true)]
        [TestCase(GameFlowExecutionMode.Parallel, false)]
        [TestCase(GameFlowExecutionMode.Parallel, true)]
        public async Task RunAsync_WhenProgressBeginRequestsCancellation_DoesNotStartAttempt(GameFlowExecutionMode mode, bool disposeFlow)
        {
            CountingStep step = CreateAsset<CountingStep>();
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            using (IApplication application = BuildApplication(mode, step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                IGameFlowProgress progress = application.Services.GetRequiredService<IGameFlowProgress>();
                int requests = 0;

                void OnProgressChanged()
                {
                    if (progress.GetSnapshot().Entries[0].State != GameFlowProgressState.Running || requests != 0)
                    {
                        return;
                    }

                    requests++;
                    if (disposeFlow)
                    {
                        ((IDisposable)flow).Dispose();
                    }
                    else
                    {
                        cancellation.Cancel();
                    }
                }

                progress.Changed += OnProgressChanged;
                try
                {
                    await AssertBoundaryCancellationAsync(application, cancellation.Token, GameFlowProgressState.Cancelled, 0);
                    Assert.That(requests, Is.EqualTo(1));
                    Assert.That(step.ExecutionCount, Is.Zero);
                }
                finally
                {
                    progress.Changed -= OnProgressChanged;
                }
            }
        }

        [Test]
        public async Task RunAsync_WhenFinalProgressCompletionCancels_DoesNotCommitSuccess()
        {
            CountingStep step = CreateAsset<CountingStep>();
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            using (IApplication application = BuildApplication(GameFlowExecutionMode.Sequential, step))
            {
                IGameFlowProgress progress = application.Services.GetRequiredService<IGameFlowProgress>();

                void OnProgressChanged()
                {
                    if (progress.GetSnapshot().Entries[0].State == GameFlowProgressState.Completed)
                    {
                        cancellation.Cancel();
                    }
                }

                progress.Changed += OnProgressChanged;
                try
                {
                    await AssertBoundaryCancellationAsync(application, cancellation.Token, GameFlowProgressState.Completed, 1);
                    Assert.That(step.ExecutionCount, Is.EqualTo(1));
                }
                finally
                {
                    progress.Changed -= OnProgressChanged;
                }
            }
        }

        private static async Task AssertBoundaryCancellationAsync(
            IApplication application,
            CancellationToken callerToken,
            GameFlowProgressState expectedProgress,
            int expectedAttempts)
        {
            IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
            OperationCanceledException actual = null;
            try
            {
                await flow.RunAsync(callerToken);
            }
            catch (OperationCanceledException exception)
            {
                actual = exception;
            }

            Assert.That(actual, Is.Not.Null);
            if (callerToken.IsCancellationRequested)
            {
                Assert.That(actual.CancellationToken, Is.EqualTo(callerToken));
            }

            Assert.That(flow.IsCompleted, Is.False);
            GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
            GameFlowProgressSnapshot progress = application.Services.GetRequiredService<IGameFlowProgress>().GetSnapshot();
            Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Cancelled));
            Assert.That(diagnostics.Steps, Has.Count.EqualTo(expectedAttempts));
            if (expectedAttempts == 1)
            {
                Assert.That(diagnostics.Steps[0].State, Is.EqualTo(GameFlowStepState.Succeeded));
            }

            Assert.That(progress.Entries[0].State, Is.EqualTo(expectedProgress));
        }

        private IApplication BuildApplication(GameFlowExecutionMode executionMode, params GameFlowStep[] steps)
        {
            return BuildApplication(CreatePhase(executionMode, steps));
        }

        private static GameFlowPhase CreatePhase(GameFlowExecutionMode executionMode, params GameFlowStep[] steps)
        {
            GameFlowPhase phase = new GameFlowPhase();
            SetField(phase, "name", "Startup");
            SetField(phase, "executionMode", executionMode);
            SetField(phase, "steps", steps);
            return phase;
        }

        private IApplication BuildApplication(GameFlowPhase phase)
        {
            return BuildApplication(new[] { phase });
        }

        private IApplication BuildApplication(GameFlowPhase[] phases, params IGameFlowFailureHandler[] failureHandlers)
        {
            GameFlowPipelineConfig pipeline = CreateAsset<GameFlowPipelineConfig>();
            SetField(pipeline, "phases", phases);

            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton(pipeline);
            foreach (IGameFlowFailureHandler handler in failureHandlers)
            {
                builder.Services.AddSingletonToCollection<IGameFlowFailureHandler>(handler);
            }

            builder.Modules.Add(new GameFlowModule());
            return builder.Build();
        }

        // Awaits the task instead of blocking the main thread, which its continuation may need.
        private static async Task<TException> ExpectAsync<TException>(Task task)
            where TException : Exception
        {
            try
            {
                await task;
            }
            catch (TException exception)
            {
                return exception;
            }

            Assert.Fail("Expected " + typeof(TException).Name);
            return null;
        }

        private static void AssertCancellationEvidence(IApplication application)
        {
            GameFlowDiagnosticsSnapshot diagnostics = application.Services
                .GetRequiredService<IGameFlowDiagnostics>()
                .GetSnapshot();
            GameFlowProgressSnapshot progress = application.Services
                .GetRequiredService<IGameFlowProgress>()
                .GetSnapshot();

            Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Cancelled));
            Assert.That(diagnostics.Steps, Has.Count.EqualTo(1));
            Assert.That(diagnostics.Steps[0].State, Is.EqualTo(GameFlowStepState.Cancelled));
            Assert.That(progress.Entries[0].State, Is.EqualTo(GameFlowProgressState.Cancelled));
        }

        private static TaskCompletionSource<bool> CreateCompletionSource()
        {
            return new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static void ExpectFailureWarning(string stepName = "Fail")
        {
            LogAssert.Expect(
                LogType.Warning,
                new Regex($"Game flow phase 'Startup', step '{stepName}'.*action: abort", RegexOptions.Singleline));
        }

        private TAsset CreateAsset<TAsset>()
            where TAsset : ScriptableObject
        {
            TAsset asset = ScriptableObject.CreateInstance<TAsset>();
            _createdObjects.Add(asset);
            return asset;
        }

        private static void SetField<TTarget, TValue>(TTarget target, string fieldName, TValue value)
        {
            FieldInfo field = typeof(TTarget).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(
                field,
                Is.Not.Null,
                $"Expected serialized field '{fieldName}'.");
            field.SetValue(target, value);
        }

        private sealed class CountingStep : GameFlowStep
        {
            public int ExecutionCount { get; private set; }

            public override UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                ExecutionCount++;
                return UniTask.CompletedTask;
            }
        }

        private sealed class CancellingCondition : GameFlowCondition
        {
            public Action Cancel { get; set; }
            public bool ShouldExecute { get; set; }
            public int EvaluationCount { get; private set; }

            public override UniTask<bool> EvaluateAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                EvaluationCount++;
                Cancel();
                return UniTask.FromResult(ShouldExecute);
            }
        }

        private sealed class CancellingScope : GameFlowPhaseScope
        {
            public Action Cancel { get; set; }
            public bool OperationCompleted { get; private set; }

            public override async UniTask ExecuteAsync(
                Func<CancellationToken,
                UniTask> operation,
                GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                await operation(cancellationToken);
                OperationCompleted = true;
                Cancel();
            }
        }

        private sealed class BlockingStep : GameFlowStep
        {
            private readonly TaskCompletionSource<bool> _started = CreateCompletionSource();
            private readonly TaskCompletionSource<bool> _completion = CreateCompletionSource();

            public Task Started => _started.Task;

            public CancellationToken ReceivedToken { get; private set; }

            public bool CleanupCompleted { get; private set; }

            public override async UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                ReceivedToken = cancellationToken;
                _started.TrySetResult(true);

                try
                {
                    await _completion.Task
                        .AsUniTask()
                        .AttachExternalCancellation(cancellationToken);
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

            public override async UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                await FailureRelease
                    .AsUniTask()
                    .AttachExternalCancellation(cancellationToken);
                throw Failure;
            }
        }

        private sealed class GatedFailureHandler : IGameFlowFailureHandler
        {
            private readonly GameFlowStep _heldStep;
            private readonly TaskCompletionSource<bool> _entered = CreateCompletionSource();
            private readonly TaskCompletionSource<bool> _cancelled = CreateCompletionSource();
            private readonly TaskCompletionSource<bool> _release = CreateCompletionSource();

            public Task Entered => _entered.Task;
            public Task CancellationRequested => _cancelled.Task;
            public bool Completed { get; private set; }

            public GatedFailureHandler(GameFlowStep heldStep)
            {
                _heldStep = heldStep;
            }

            public async UniTask HandleAsync(GameFlowFailure failure, CancellationToken cancellationToken = default)
            {
                if (!ReferenceEquals(failure.Step, _heldStep))
                {
                    return;
                }

                using (CancellationTokenRegistration registration = cancellationToken.Register(() => _cancelled.TrySetResult(true)))
                {
                    _entered.TrySetResult(true);
                    await _release.Task;
                    Completed = true;
                }
            }

            public void Release()
            {
                _release.TrySetResult(true);
            }
        }

        private sealed class ParallelPeerStep : GameFlowStep
        {
            private readonly TaskCompletionSource<bool> _completion = CreateCompletionSource();
            private readonly TaskCompletionSource<bool> _started = CreateCompletionSource();

            public Task Started => _started.Task;

            public CancellationToken ReceivedToken { get; private set; }

            public bool CleanupCompleted { get; private set; }

            public override async UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                ReceivedToken = cancellationToken;
                _started.TrySetResult(true);

                try
                {
                    await _completion.Task
                        .AsUniTask()
                        .AttachExternalCancellation(cancellationToken);
                }
                finally
                {
                    CleanupCompleted = true;
                }
            }
        }
    }
}
