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
    public sealed class GameFlowTimeoutTests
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
        public async Task RunAsync_WhenAttemptTimesOut_AwaitsCleanupBeforeFailure()
        {
            TaskCompletionSource<bool> cleanupRelease = CreateCompletionSource();
            TimeoutStep step = CreateAsset<TimeoutStep>();
            step.name = "Timeout";
            step.CleanupRelease = cleanupRelease.Task;
            ConfigureFailurePolicy(step, GameFlowFailureMode.Abort, timeoutSeconds: 0.05f);
            ExpectFailureWarning("abort", 1, 1);

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                Task run = flow.RunAsync().AsTask();

                try
                {
                    await step.CleanupStarted;

                    bool runCompletedBeforeCleanup = run.IsCompleted;
                    bool cleanupCompletedBeforeRelease = step.CleanupCompleted;
                    cleanupRelease.TrySetResult(true);

                    GameFlowStepException actual = null;

                    try
                    {
                        await run;
                    }
                    catch (GameFlowStepException exception)
                    {
                        actual = exception;
                    }

                    AssertTimeoutFailure(actual);
                    Assert.That(runCompletedBeforeCleanup, Is.False);
                    Assert.That(cleanupCompletedBeforeRelease, Is.False);
                    Assert.That(step.CleanupCompleted, Is.True);
                    AssertFailureEvidence(application, "abort");
                }
                finally
                {
                    cleanupRelease.TrySetResult(true);
                    try
                    {
                        await run;
                    }
                    catch (GameFlowStepException exception) when (exception.InnerException is GameFlowStepTimeoutException)
                    {
                        // The test body verifies the expected terminal outcome.
                    }
                }
            }
        }

        [Test]
        public async Task RunAsync_WhenTimeoutRetries_WaitsForCleanupBeforeRetry()
        {
            TaskCompletionSource<bool> cleanupRelease = CreateCompletionSource();
            RetryAfterTimeoutStep step = CreateAsset<RetryAfterTimeoutStep>();
            step.name = "RetryTimeout";
            step.CleanupRelease = cleanupRelease.Task;
            ConfigureFailurePolicy(step, GameFlowFailureMode.RetryThenAbort, maxRetryCount: 1, timeoutSeconds: 0.05f);
            ExpectFailureWarning("retry", 1, 2, "RetryTimeout");

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                Task run = flow.RunAsync().AsTask();

                try
                {
                    await step.CleanupStarted;

                    bool runCompletedBeforeCleanup = run.IsCompleted;
                    int executionCountBeforeCleanup = step.ExecutionCount;
                    cleanupRelease.TrySetResult(true);
                    await run;

                    Assert.That(runCompletedBeforeCleanup, Is.False);
                    Assert.That(executionCountBeforeCleanup, Is.EqualTo(1));
                    Assert.That(step.FirstAttemptCleanupCompleted, Is.True);
                    Assert.That(step.ExecutionCount, Is.EqualTo(2));
                    Assert.That(flow.IsCompleted, Is.True);

                    GameFlowDiagnosticsSnapshot diagnostics = application.Services
                        .GetRequiredService<IGameFlowDiagnostics>()
                        .GetSnapshot();
                    Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Succeeded));
                    Assert.That(diagnostics.Steps, Has.Count.EqualTo(2));
                    Assert.That(diagnostics.Steps[0].Action, Is.EqualTo("retry"));
                    Assert.That(diagnostics.Steps[1].State, Is.EqualTo(GameFlowStepState.Succeeded));
                }
                finally
                {
                    cleanupRelease.TrySetResult(true);
                    await run;
                }
            }
        }

        [Test]
        public async Task RunAsync_WhenCallerCancelsBeforeTimeout_PreservesCallerCancellation()
        {
            TaskCompletionSource<bool> cleanupRelease = CreateCompletionSource();
            TimeoutStep step = CreateAsset<TimeoutStep>();
            step.name = "CallerCancellation";
            step.CleanupRelease = cleanupRelease.Task;
            ConfigureFailurePolicy(step, GameFlowFailureMode.Abort, timeoutSeconds: 5f);

            using (IApplication application = BuildApplication(step))
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                Task run = flow.RunAsync(cancellation.Token).AsTask();

                try
                {
                    await step.Started;
                    cancellation.Cancel();
                    await step.CleanupStarted;
                    cleanupRelease.TrySetResult(true);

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
                    Assert.That(step.CleanupCompleted, Is.True);

                    GameFlowDiagnosticsSnapshot diagnostics = application.Services
                        .GetRequiredService<IGameFlowDiagnostics>()
                        .GetSnapshot();
                    Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Cancelled));
                    Assert.That(diagnostics.Steps[0].State, Is.EqualTo(GameFlowStepState.Cancelled));
                }
                finally
                {
                    cleanupRelease.TrySetResult(true);
                    try
                    {
                        await run;
                    }
                    catch (OperationCanceledException exception) when (exception.CancellationToken == cancellation.Token)
                    {
                        // The test body verifies the expected terminal outcome.
                    }
                }
            }
        }

        [Test]
        public async Task RunAsync_WhenTimeoutCallbackFails_PreservesTimeoutFailure()
        {
            TaskCompletionSource<bool> cleanupRelease = CreateCompletionSource();
            TimeoutStep step = CreateAsset<TimeoutStep>();
            step.name = "CallbackFailure";
            step.CleanupRelease = cleanupRelease.Task;
            ConfigureFailurePolicy(step, GameFlowFailureMode.Abort, timeoutSeconds: 0.1f);
            InvalidOperationException callbackFailure =
                new InvalidOperationException("timeout callback failed");
            LogAssert.Expect(
                LogType.Exception,
                new Regex(
                    "timeout callback failed",
                    RegexOptions.Singleline));
            ExpectFailureWarning("abort", 1, 1, "CallbackFailure");

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                Task run = flow.RunAsync().AsTask();

                try
                {
                    await step.Started;

                    using (CancellationTokenRegistration registration =
                           step.ReceivedToken.Register(state => throw (Exception)state, callbackFailure))
                    {
                        await step.CleanupStarted;
                        cleanupRelease.TrySetResult(true);

                        GameFlowStepException actual = null;

                        try
                        {
                            await run;
                        }
                        catch (GameFlowStepException exception)
                        {
                            actual = exception;
                        }

                        AssertTimeoutFailure(actual);
                    }

                    Assert.That(step.CleanupCompleted, Is.True);
                    AssertFailureEvidence(application, "abort");
                }
                finally
                {
                    cleanupRelease.TrySetResult(true);
                    try
                    {
                        await run;
                    }
                    catch (GameFlowStepException exception) when (exception.InnerException is GameFlowStepTimeoutException)
                    {
                        // The test body verifies the expected terminal outcome.
                    }
                }
            }
        }

        [TestCase(GameFlowFailureMode.Abort, false, false)]
        [TestCase(GameFlowFailureMode.Continue, false, false)]
        [TestCase(GameFlowFailureMode.RetryThenAbort, false, false)]
        [TestCase(GameFlowFailureMode.RetryThenContinue, false, false)]
        [TestCase(GameFlowFailureMode.Continue, true, false)]
        [TestCase(GameFlowFailureMode.Continue, false, true)]
        public async Task RunAsync_WhenAttemptExceedsGrace_AbortsAndRetainsCleanup(
            GameFlowFailureMode failureMode, bool cancelDuringCleanup, bool lateFault)
        {
            NonCooperativeStep step = CreateAsset<NonCooperativeStep>();
            step.name = "Stuck";
            if (lateFault)
            {
                step.LateFailure = new InvalidOperationException("late attempt fault");
            }

            bool retries = failureMode == GameFlowFailureMode.RetryThenAbort || failureMode == GameFlowFailureMode.RetryThenContinue;
            ConfigureFailurePolicy(step, failureMode, maxRetryCount: retries ? 1 : 0, timeoutSeconds: 0.05f);
            CountingStep next = CreateAsset<CountingStep>();
            TrackingScope scope = CreateAsset<TrackingScope>();
            scope.IsAttemptCompleted = () => step.Completed;
            ExpectAbandonedWarning(step.name);
            ExpectFailureWarning("abort", 1, retries ? 2 : 1, step.name);
            if (lateFault)
            {
                LogAssert.Expect(LogType.Exception, new Regex("late attempt fault", RegexOptions.Singleline));
            }
            else
            {
                ExpectAbandonedCompletion(step.name);
            }

            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            using (IApplication application = BuildApplication(GameFlowExecutionMode.Sequential, scope, step, next))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                IGameFlowProgress progress = application.Services.GetRequiredService<IGameFlowProgress>();
                TaskCompletionSource<bool> failureDetected = CreateCompletionSource();

                void OnProgressChanged()
                {
                    if (progress.GetSnapshot().Entries[0].State == GameFlowProgressState.Failed)
                    {
                        failureDetected.TrySetResult(true);
                    }
                }

                progress.Changed += OnProgressChanged;
                Task run = flow.RunAsync(cancellation.Token).AsTask();
                bool completedBeforeRelease;
                bool scopeExitedBeforeRelease;
                bool tokenResourcesAvailable;
                GameFlowDiagnosticsSnapshot pending;
                try
                {
                    await failureDetected.Task;
                    if (cancelDuringCleanup)
                    {
                        cancellation.Cancel();
                    }

                    completedBeforeRelease = run.IsCompleted;
                    scopeExitedBeforeRelease = scope.Exited;
                    tokenResourcesAvailable = step.CanAccessCancellationResources();
                    pending = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                }
                finally
                {
                    progress.Changed -= OnProgressChanged;
                    step.Release();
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
                Assert.That(scopeExitedBeforeRelease, Is.False);
                Assert.That(tokenResourcesAvailable, Is.True);
                Assert.That(pending.State, Is.EqualTo(GameFlowRunState.Running));
                Assert.That(pending.Steps, Has.Count.EqualTo(1));
                Assert.That(pending.Steps[0].State, Is.EqualTo(GameFlowStepState.Failed));
                Assert.That(pending.Steps[0].Action, Is.EqualTo("abort"));
                Assert.That(step.Completed, Is.True);
                Assert.That(scope.Exited, Is.True);
                Assert.That(scope.AttemptCompletedAtExit, Is.True);
                Assert.That(step.ExecutionCount, Is.EqualTo(1));
                Assert.That(next.ExecutionCount, Is.Zero);
                Assert.That(flow.IsCompleted, Is.False);

                if (cancelDuringCleanup)
                {
                    Assert.That(actual, Is.InstanceOf<OperationCanceledException>());
                    Assert.That(((OperationCanceledException)actual).CancellationToken, Is.EqualTo(cancellation.Token));
                }
                else
                {
                    Assert.That(actual, Is.TypeOf<GameFlowStepException>());
                    AssertTimeoutFailure((GameFlowStepException)actual);
                    GameFlowStepTimeoutException timeout = (GameFlowStepTimeoutException)actual.InnerException;
                    Assert.That(timeout.AttemptAbandoned, Is.True);
                    Assert.That(timeout.InnerException, Is.TypeOf<OperationCanceledException>());
                }

                GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                Assert.That(diagnostics.State, Is.EqualTo(cancelDuringCleanup ? GameFlowRunState.Cancelled : GameFlowRunState.Failed));
                Assert.That(diagnostics.Steps, Has.Count.EqualTo(1));
                Assert.That(diagnostics.Steps[0].Error, Is.EqualTo(pending.Steps[0].Error));
                Assert.That(progress.GetSnapshot().Entries[0].State, Is.EqualTo(GameFlowProgressState.Failed));
                Assert.That(progress.GetSnapshot().Entries[1].State, Is.EqualTo(GameFlowProgressState.Pending));
            }
        }

        [Test]
        public async Task ParallelTimeout_WhenAttemptExceedsGrace_CancelsPeerBeforeDraining()
        {
            NonCooperativeStep step = CreateAsset<NonCooperativeStep>();
            step.name = "Stuck";
            ConfigureFailurePolicy(step, GameFlowFailureMode.Continue, timeoutSeconds: 0.05f);
            TimeoutStep peer = CreateAsset<TimeoutStep>();
            peer.name = "Peer";
            TaskCompletionSource<bool> peerRelease = CreateCompletionSource();
            peer.CleanupRelease = peerRelease.Task;
            TrackingScope scope = CreateAsset<TrackingScope>();
            scope.IsAttemptCompleted = () => step.Completed && peer.CleanupCompleted;
            ExpectAbandonedWarning(step.name);
            ExpectFailureWarning("abort", 1, 1, step.name);
            ExpectAbandonedCompletion(step.name);

            using (IApplication application = BuildApplication(GameFlowExecutionMode.Parallel, scope, step, peer))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                Task run = flow.RunAsync().AsTask();
                bool completedBeforeRelease;
                bool scopeExitedBeforeRelease;
                bool stepCompletedBeforeRelease;
                try
                {
                    await peer.CleanupStarted;
                    completedBeforeRelease = run.IsCompleted;
                    scopeExitedBeforeRelease = scope.Exited;
                    stepCompletedBeforeRelease = step.Completed;
                }
                finally
                {
                    peerRelease.TrySetResult(true);
                    step.Release();
                }

                GameFlowStepException actual = null;
                try
                {
                    await run;
                }
                catch (GameFlowStepException exception)
                {
                    actual = exception;
                }

                AssertTimeoutFailure(actual);
                Assert.That(((GameFlowStepTimeoutException)actual.InnerException).AttemptAbandoned, Is.True);
                Assert.That(completedBeforeRelease, Is.False);
                Assert.That(scopeExitedBeforeRelease, Is.False);
                Assert.That(stepCompletedBeforeRelease, Is.False);
                Assert.That(peer.CleanupCompleted, Is.True);
                Assert.That(scope.AttemptCompletedAtExit, Is.True);
                Assert.That(step.ExecutionCount, Is.EqualTo(1));
                GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Failed));
                Assert.That(diagnostics.Steps, Has.Count.EqualTo(2));
                Assert.That(diagnostics.Steps[0].State, Is.EqualTo(GameFlowStepState.Failed));
                Assert.That(diagnostics.Steps[1].State, Is.EqualTo(GameFlowStepState.Cancelled));
            }
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task RunAsync_WhenAttemptFinishesBeforeTimeout_PreservesOutcome(bool fail, bool synchronous)
        {
            ControlledOutcomeStep step = CreateAsset<ControlledOutcomeStep>();
            step.name = "EarlyOutcome";
            step.Failure = fail ? new InvalidOperationException("original attempt failure") : null;
            step.ThrowSynchronously = synchronous;
            ConfigureFailurePolicy(step, GameFlowFailureMode.Abort, timeoutSeconds: 5f);

            if (fail)
            {
                ExpectFailureWarning("abort", 1, 1, step.name);
            }

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                Task run = flow.RunAsync().AsTask();
                step.Release();
                GameFlowStepException actual = null;

                try
                {
                    await run;
                }
                catch (GameFlowStepException exception)
                {
                    actual = exception;
                }

                Assert.That(step.ExecutionCount, Is.EqualTo(1));
                Assert.That(step.ReceivedToken.IsCancellationRequested, Is.False);
                if (fail)
                {
                    Assert.That(actual, Is.Not.Null);
                    Assert.That(actual.InnerException, Is.SameAs(step.Failure));
                    Assert.That(flow.IsCompleted, Is.False);
                    AssertFailureEvidence(application, "abort");
                }
                else
                {
                    Assert.That(actual, Is.Null);
                    Assert.That(flow.IsCompleted, Is.True);
                    GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                    GameFlowProgressSnapshot progress = application.Services.GetRequiredService<IGameFlowProgress>().GetSnapshot();
                    Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Succeeded));
                    Assert.That(diagnostics.Steps, Has.Count.EqualTo(1));
                    Assert.That(diagnostics.Steps[0].State, Is.EqualTo(GameFlowStepState.Succeeded));
                    Assert.That(progress.Entries[0].State, Is.EqualTo(GameFlowProgressState.Completed));
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task RunAsync_WhenAttemptCompletesAfterTimeout_PreservesTimeoutOutcome(bool failDuringCleanup)
        {
            ControlledOutcomeStep step = CreateAsset<ControlledOutcomeStep>();
            step.name = "LateOutcome";
            step.Failure = failDuringCleanup ? new InvalidOperationException("cleanup failure") : null;
            ConfigureFailurePolicy(step, GameFlowFailureMode.Abort, timeoutSeconds: 0.05f);
            ExpectFailureWarning("abort", 1, 1, step.name);

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                Task run = flow.RunAsync().AsTask();
                bool completedBeforeRelease;
                try
                {
                    await step.CancellationObserved;
                    completedBeforeRelease = run.IsCompleted;
                }
                finally
                {
                    step.Release();
                }

                GameFlowStepException actual = null;
                try
                {
                    await run;
                }
                catch (GameFlowStepException exception)
                {
                    actual = exception;
                }

                AssertTimeoutFailure(actual);
                GameFlowStepTimeoutException timeout = (GameFlowStepTimeoutException)actual.InnerException;
                Assert.That(timeout.AttemptAbandoned, Is.False);
                Assert.That(completedBeforeRelease, Is.False);
                Assert.That(step.Completed, Is.True);
                Assert.That(step.ExecutionCount, Is.EqualTo(1));
                Assert.That(flow.IsCompleted, Is.False);
                if (failDuringCleanup)
                {
                    Assert.That(timeout.InnerException, Is.SameAs(step.Failure));
                }
                else
                {
                    Assert.That(timeout.InnerException, Is.TypeOf<OperationCanceledException>());
                }

                AssertFailureEvidence(application, "abort");
            }
        }

        [Test]
        public async Task RunAsync_WhenCallerCancelsDuringTimeoutGrace_PreservesCallerCancellation()
        {
            ControlledOutcomeStep step = CreateAsset<ControlledOutcomeStep>();
            step.name = "GraceCancellation";
            ConfigureFailurePolicy(step, GameFlowFailureMode.RetryThenAbort, maxRetryCount: 1, timeoutSeconds: 0.05f);

            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                Task run = flow.RunAsync(cancellation.Token).AsTask();
                bool completedBeforeRelease;
                try
                {
                    await step.CancellationObserved;
                    cancellation.Cancel();
                    completedBeforeRelease = run.IsCompleted;
                }
                finally
                {
                    step.Release();
                }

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
                Assert.That(completedBeforeRelease, Is.False);
                Assert.That(step.Completed, Is.True);
                Assert.That(step.ExecutionCount, Is.EqualTo(1));
                Assert.That(flow.IsCompleted, Is.False);
                GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                GameFlowProgressSnapshot progress = application.Services.GetRequiredService<IGameFlowProgress>().GetSnapshot();
                Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Cancelled));
                Assert.That(diagnostics.Steps, Has.Count.EqualTo(1));
                Assert.That(diagnostics.Steps[0].State, Is.EqualTo(GameFlowStepState.Cancelled));
                Assert.That(progress.Entries[0].State, Is.EqualTo(GameFlowProgressState.Cancelled));
            }
        }

        private IApplication BuildApplication(params GameFlowStep[] steps)
        {
            return BuildApplication(GameFlowExecutionMode.Sequential, null, steps);
        }

        private IApplication BuildApplication(GameFlowExecutionMode mode, GameFlowPhaseScope scope, params GameFlowStep[] steps)
        {
            GameFlowPhase phase = new GameFlowPhase();
            SetField(phase, "name", "Startup");
            SetField(phase, "executionMode", mode);
            SetField(phase, "scope", scope);
            SetField(phase, "steps", steps);

            GameFlowPipelineConfig pipeline = CreateAsset<GameFlowPipelineConfig>();
            SetField(pipeline, "phases", new[] { phase });

            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton(pipeline);
            builder.Modules.Add(new GameFlowModule());
            return builder.Build();
        }

        private static void ConfigureFailurePolicy(
            GameFlowStep step,
            GameFlowFailureMode failureMode,
            int maxRetryCount = 0,
            float timeoutSeconds = 0f)
        {
            SetField(
                step,
                "failureMode",
                failureMode);
            SetField(
                step,
                "maxRetryCount",
                maxRetryCount);
            SetField(
                step,
                "timeoutSeconds",
                timeoutSeconds);
        }

        private static void AssertTimeoutFailure(GameFlowStepException failure)
        {
            Assert.That(failure, Is.Not.Null);
            Assert.That(failure.InnerException, Is.TypeOf<GameFlowStepTimeoutException>());
            GameFlowStepTimeoutException timeout = (GameFlowStepTimeoutException)failure.InnerException;
            Assert.That(timeout.StepName, Is.Not.Empty);
            Assert.That(timeout.TimeoutSeconds, Is.GreaterThan(0f));
            Assert.That(timeout.InnerException, Is.Not.Null);
        }

        private static void AssertFailureEvidence(IApplication application, string action)
        {
            GameFlowDiagnosticsSnapshot diagnostics = application.Services
                .GetRequiredService<IGameFlowDiagnostics>()
                .GetSnapshot();
            GameFlowProgressSnapshot progress = application.Services
                .GetRequiredService<IGameFlowProgress>()
                .GetSnapshot();

            Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Failed));
            Assert.That(diagnostics.Steps, Has.Count.EqualTo(1));
            Assert.That(diagnostics.Steps[0].State, Is.EqualTo(GameFlowStepState.Failed));
            Assert.That(diagnostics.Steps[0].Action, Is.EqualTo(action));
            Assert.That(progress.Entries[0].State, Is.EqualTo(GameFlowProgressState.Failed));
        }

        private static TaskCompletionSource<bool> CreateCompletionSource()
        {
            return new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static void ExpectFailureWarning(
            string action,
            int attempt,
            int maximumAttempts,
            string stepName = "Timeout")
        {
            LogAssert.Expect(
                LogType.Warning,
                new Regex(
                    $"Game flow phase 'Startup', step '{stepName}'.*" +
                    $"attempt {attempt}/{maximumAttempts}; action: {action}",
                    RegexOptions.Singleline));
        }

        private static void ExpectAbandonedWarning(string stepName)
        {
            LogAssert.Expect(LogType.Warning, new Regex($"'{stepName}' ignored cancellation .* was abandoned"));
        }

        private static void ExpectAbandonedCompletion(string stepName)
        {
            LogAssert.Expect(LogType.Warning, $"Abandoned game flow step '{stepName}' finished after its timeout.");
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

        private sealed class ControlledOutcomeStep : GameFlowStep
        {
            private readonly TaskCompletionSource<bool> _release = CreateCompletionSource();
            private readonly TaskCompletionSource<bool> _cancellationObserved = CreateCompletionSource();

            public Exception Failure { get; set; }
            public bool ThrowSynchronously { get; set; }
            public int ExecutionCount { get; private set; }
            public bool Completed { get; private set; }
            public CancellationToken ReceivedToken { get; private set; }
            public Task CancellationObserved => _cancellationObserved.Task;

            public override UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                ReceivedToken = cancellationToken;
                ExecutionCount++;
                if (ThrowSynchronously && Failure != null)
                {
                    throw Failure;
                }

                return CompleteAsync(cancellationToken);
            }

            private async UniTask CompleteAsync(CancellationToken cancellationToken)
            {
                using (CancellationTokenRegistration registration = cancellationToken.Register(() => _cancellationObserved.TrySetResult(true)))
                {
                    await _release.Task;
                    Completed = true;

                    if (Failure != null)
                    {
                        throw Failure;
                    }
                }
            }

            public void Release()
            {
                _release.TrySetResult(true);
            }
        }

        private class TimeoutStep : GameFlowStep
        {
            private readonly TaskCompletionSource<bool> _started = CreateCompletionSource();
            private readonly TaskCompletionSource<bool> _cancellationObserved = CreateCompletionSource();
            private readonly TaskCompletionSource<bool> _cleanupStarted = CreateCompletionSource();
            private readonly TaskCompletionSource<bool> _completion = CreateCompletionSource();

            public Task CleanupRelease { get; set; }

            public Task Started => _started.Task;

            public Task CancellationObserved => _cancellationObserved.Task;

            public Task CleanupStarted => _cleanupStarted.Task;

            public CancellationToken ReceivedToken { get; private set; }

            public bool CleanupCompleted { get; private set; }

            public override async UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                ReceivedToken = cancellationToken;

                using (cancellationToken.Register(() => _cancellationObserved.TrySetResult(true)))
                {
                    _started.TrySetResult(true);

                    try
                    {
                        await _completion.Task
                            .AsUniTask()
                            .AttachExternalCancellation(cancellationToken);
                    }
                    finally
                    {
                        _cleanupStarted.TrySetResult(true);
                        await CleanupRelease.AsUniTask();
                        CleanupCompleted = true;
                    }
                }
            }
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

        private sealed class TrackingScope : GameFlowPhaseScope
        {
            public Func<bool> IsAttemptCompleted { get; set; }
            public bool Exited { get; private set; }
            public bool AttemptCompletedAtExit { get; private set; }

            public override async UniTask ExecuteAsync(
                Func<CancellationToken, UniTask> operation, GameFlowContext context, CancellationToken cancellationToken = default)
            {
                try
                {
                    await operation(cancellationToken);
                }
                finally
                {
                    AttemptCompletedAtExit = IsAttemptCompleted();
                    Exited = true;
                }
            }
        }

        private sealed class NonCooperativeStep : GameFlowStep
        {
            private readonly TaskCompletionSource<bool> _release = CreateCompletionSource();
            private CancellationToken _receivedToken;

            public int ExecutionCount { get; private set; }
            public bool Completed { get; private set; }
            public Exception LateFailure { get; set; }

            public void Release()
            {
                _release.TrySetResult(true);
            }

            public bool CanAccessCancellationResources()
            {
                try
                {
                    return _receivedToken.WaitHandle.WaitOne(0);
                }
                catch (ObjectDisposedException)
                {
                    return false;
                }
            }

            public override async UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                _receivedToken = cancellationToken;
                ExecutionCount++;
                await _release.Task;
                Completed = true;

                if (LateFailure != null)
                {
                    throw LateFailure;
                }
            }
        }

        private sealed class RetryAfterTimeoutStep : TimeoutStep
        {
            public int ExecutionCount { get; private set; }

            public bool FirstAttemptCleanupCompleted => CleanupCompleted;

            public override async UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                ExecutionCount++;

                if (ExecutionCount == 1)
                {
                    await base.ExecuteAsync(context, cancellationToken);
                    return;
                }

                cancellationToken.ThrowIfCancellationRequested();
            }
        }
    }
}
