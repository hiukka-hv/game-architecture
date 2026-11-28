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
        public async Task RunAsync_WhenAttemptTimesOut_AwaitsCleanupBeforeFailure()
        {
            TaskCompletionSource<bool> cleanupRelease =
                CreateCompletionSource();
            TimeoutStep step = CreateAsset<TimeoutStep>();
            step.name = "Timeout";
            step.CleanupRelease = cleanupRelease.Task;
            ConfigureFailurePolicy(
                step,
                GameFlowFailureMode.Abort,
                timeoutSeconds: 0.05f);
            ExpectFailureWarning("abort", 1, 1);

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow =
                    application.Services.GetRequiredService<IGameFlow>();
                Task run = flow.RunAsync().AsTask();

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
        }

        [Test]
        public async Task RunAsync_WhenTimeoutRetries_WaitsForCleanupBeforeRetry()
        {
            TaskCompletionSource<bool> cleanupRelease =
                CreateCompletionSource();
            RetryAfterTimeoutStep step =
                CreateAsset<RetryAfterTimeoutStep>();
            step.name = "RetryTimeout";
            step.CleanupRelease = cleanupRelease.Task;
            ConfigureFailurePolicy(
                step,
                GameFlowFailureMode.RetryThenAbort,
                maxRetryCount: 1,
                timeoutSeconds: 0.05f);
            ExpectFailureWarning("retry", 1, 2, "RetryTimeout");

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow =
                    application.Services.GetRequiredService<IGameFlow>();
                Task run = flow.RunAsync().AsTask();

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
                Assert.That(
                    diagnostics.Steps[1].State,
                    Is.EqualTo(GameFlowStepState.Succeeded));
            }
        }

        [Test]
        public async Task RunAsync_WhenCallerCancelsBeforeTimeout_PreservesCallerCancellation()
        {
            TaskCompletionSource<bool> cleanupRelease =
                CreateCompletionSource();
            TimeoutStep step = CreateAsset<TimeoutStep>();
            step.name = "CallerCancellation";
            step.CleanupRelease = cleanupRelease.Task;
            ConfigureFailurePolicy(
                step,
                GameFlowFailureMode.Abort,
                timeoutSeconds: 5f);

            using (IApplication application = BuildApplication(step))
            using (CancellationTokenSource cancellation =
                   new CancellationTokenSource())
            {
                IGameFlow flow =
                    application.Services.GetRequiredService<IGameFlow>();
                Task run = flow.RunAsync(cancellation.Token).AsTask();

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
                Assert.That(
                    actual.CancellationToken,
                    Is.EqualTo(cancellation.Token));
                Assert.That(step.CleanupCompleted, Is.True);

                GameFlowDiagnosticsSnapshot diagnostics = application.Services
                    .GetRequiredService<IGameFlowDiagnostics>()
                    .GetSnapshot();
                Assert.That(
                    diagnostics.State,
                    Is.EqualTo(GameFlowRunState.Cancelled));
                Assert.That(
                    diagnostics.Steps[0].State,
                    Is.EqualTo(GameFlowStepState.Cancelled));
            }
        }

        [Test]
        public async Task RunAsync_WhenTimeoutCallbackFails_PreservesTimeoutFailure()
        {
            TaskCompletionSource<bool> cleanupRelease =
                CreateCompletionSource();
            TimeoutStep step = CreateAsset<TimeoutStep>();
            step.name = "CallbackFailure";
            step.CleanupRelease = cleanupRelease.Task;
            ConfigureFailurePolicy(
                step,
                GameFlowFailureMode.Abort,
                timeoutSeconds: 0.1f);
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
                IGameFlow flow =
                    application.Services.GetRequiredService<IGameFlow>();
                Task run = flow.RunAsync().AsTask();

                await step.Started;

                using (CancellationTokenRegistration registration =
                       step.ReceivedToken.Register(
                           state => throw (Exception)state,
                           callbackFailure))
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
        }

        [Test]
        public async Task RunAsync_WhenAttemptIgnoresCancellation_AbandonsWithoutRetry()
        {
            NonCooperativeStep step = CreateAsset<NonCooperativeStep>();
            step.name = "Stuck";
            ConfigureFailurePolicy(
                step,
                GameFlowFailureMode.RetryThenAbort,
                maxRetryCount: 1,
                timeoutSeconds: 0.05f);
            LogAssert.Expect(
                LogType.Warning,
                new Regex("'Stuck' ignored cancellation .* was abandoned"));
            ExpectFailureWarning("abort", 1, 2, "Stuck");

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow =
                    application.Services.GetRequiredService<IGameFlow>();
                System.Diagnostics.Stopwatch elapsed =
                    System.Diagnostics.Stopwatch.StartNew();
                GameFlowStepException actual = null;

                try
                {
                    await flow.RunAsync();
                }
                catch (GameFlowStepException exception)
                {
                    actual = exception;
                }

                elapsed.Stop();
                step.Release();

                AssertTimeoutFailure(actual);
                GameFlowStepTimeoutException timeout =
                    (GameFlowStepTimeoutException)actual.InnerException;
                Assert.That(timeout.AttemptAbandoned, Is.True);
                Assert.That(step.ExecutionCount, Is.EqualTo(1));
                Assert.That(
                    elapsed.Elapsed.TotalSeconds,
                    Is.LessThan(5d)); // timeout + 2 s grace, never the step's own duration
                AssertFailureEvidence(application, "abort");
            }
        }

        private IApplication BuildApplication(
            params GameFlowStep[] steps)
        {
            GameFlowPhase phase = new GameFlowPhase();
            SetField(phase, "name", "Startup");
            SetField(
                phase,
                "executionMode",
                GameFlowExecutionMode.Sequential);
            SetField(phase, "steps", steps);

            GameFlowPipelineConfig pipeline =
                CreateAsset<GameFlowPipelineConfig>();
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

        private static void AssertTimeoutFailure(
            GameFlowStepException failure)
        {
            Assert.That(failure, Is.Not.Null);
            Assert.That(
                failure.InnerException,
                Is.TypeOf<GameFlowStepTimeoutException>());
            GameFlowStepTimeoutException timeout =
                (GameFlowStepTimeoutException)failure.InnerException;
            Assert.That(timeout.StepName, Is.Not.Empty);
            Assert.That(timeout.TimeoutSeconds, Is.GreaterThan(0f));
            Assert.That(timeout.InnerException, Is.Not.Null);
        }

        private static void AssertFailureEvidence(
            IApplication application,
            string action)
        {
            GameFlowDiagnosticsSnapshot diagnostics = application.Services
                .GetRequiredService<IGameFlowDiagnostics>()
                .GetSnapshot();
            GameFlowProgressSnapshot progress = application.Services
                .GetRequiredService<IGameFlowProgress>()
                .GetSnapshot();

            Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Failed));
            Assert.That(diagnostics.Steps, Has.Count.EqualTo(1));
            Assert.That(
                diagnostics.Steps[0].State,
                Is.EqualTo(GameFlowStepState.Failed));
            Assert.That(diagnostics.Steps[0].Action, Is.EqualTo(action));
            Assert.That(
                progress.Entries[0].State,
                Is.EqualTo(GameFlowProgressState.Failed));
        }

        private static TaskCompletionSource<bool> CreateCompletionSource()
        {
            return new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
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

        private class TimeoutStep : GameFlowStep
        {
            private readonly TaskCompletionSource<bool> _started =
                CreateCompletionSource();
            private readonly TaskCompletionSource<bool> _cancellationObserved =
                CreateCompletionSource();
            private readonly TaskCompletionSource<bool> _cleanupStarted =
                CreateCompletionSource();
            private readonly TaskCompletionSource<bool> _completion =
                CreateCompletionSource();

            public Task CleanupRelease { get; set; }

            public Task Started => _started.Task;

            public Task CancellationObserved =>
                _cancellationObserved.Task;

            public Task CleanupStarted =>
                _cleanupStarted.Task;

            public CancellationToken ReceivedToken { get; private set; }

            public bool CleanupCompleted { get; private set; }

            public override async UniTask ExecuteAsync(
                GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                ReceivedToken = cancellationToken;

                using (cancellationToken.Register(
                           () => _cancellationObserved.TrySetResult(true)))
                {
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
                        _cleanupStarted.TrySetResult(true);
                        await CleanupRelease.AsUniTask();
                        CleanupCompleted = true;
                    }
                }
            }
        }

        // Ignores its cancellation token, like a native SDK call that cannot be
        // interrupted.
        private sealed class NonCooperativeStep : GameFlowStep
        {
            private readonly TaskCompletionSource<bool> _release =
                CreateCompletionSource();

            public int ExecutionCount { get; private set; }

            public void Release()
            {
                _release.TrySetResult(true);
            }

            public override async UniTask ExecuteAsync(
                GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                ExecutionCount++;
                await _release.Task;
            }
        }

        private sealed class RetryAfterTimeoutStep : TimeoutStep
        {
            public int ExecutionCount { get; private set; }

            public bool FirstAttemptCleanupCompleted =>
                CleanupCompleted;

            public override async UniTask ExecuteAsync(
                GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                ExecutionCount++;

                if (ExecutionCount == 1)
                {
                    await base.ExecuteAsync(
                        context,
                        cancellationToken);
                    return;
                }

                cancellationToken.ThrowIfCancellationRequested();
            }
        }
    }
}
