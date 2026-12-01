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
    public sealed class GameFlowFailurePolicyTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _createdObjects.Count - 1;
                 index >= 0;
                 index--)
            {
                UnityEngine.Object asset = _createdObjects[index];
                if (asset != null)
                {
                    UnityEngine.Object.DestroyImmediate(asset);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void GameFlowFailure_WhenStateIsInvalid_RejectsConstruction()
        {
            ScriptedStep step = CreateStep("Fail");
            InvalidOperationException failure = new InvalidOperationException("failed");

            Assert.Throws<ArgumentException>(() => CreateFailure(" ", step, failure, 1, 1));
            Assert.Throws<ArgumentNullException>(() => CreateFailure("Startup", null, failure, 1, 1));
            Assert.Throws<ArgumentNullException>(() => CreateFailure("Startup", step, null, 1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => CreateFailure("Startup", step, failure, 0, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => CreateFailure("Startup", step, failure, 1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => CreateFailure("Startup", step, failure, 2, 1));
            Assert.Throws<ArgumentException>(() => CreateFailure("Startup", step, failure, 1, 2, true, true));
            Assert.Throws<ArgumentException>(() => CreateFailure("Startup", step, failure, 2, 2, true));
        }

        [Test]
        public void GameFlowFailure_WhenStateIsValid_PreservesSnapshot()
        {
            ScriptedStep step = CreateStep("Fail");
            InvalidOperationException exception = new InvalidOperationException("failed");

            GameFlowFailure failure = new GameFlowFailure("Startup", step, exception, 1, 2, true, false);

            Assert.That(failure.PhaseName, Is.EqualTo("Startup"));
            Assert.That(failure.Step, Is.SameAs(step));
            Assert.That(failure.Exception, Is.SameAs(exception));
            Assert.That(failure.Attempt, Is.EqualTo(1));
            Assert.That(failure.MaximumAttempts, Is.EqualTo(2));
            Assert.That(failure.WillRetry, Is.True);
            Assert.That(failure.WillContinue, Is.False);
        }

        [Test]
        public void FailureExceptions_WhenStateIsInvalid_RejectConstruction()
        {
            InvalidOperationException failure = new InvalidOperationException("failed");

            Assert.Throws<ArgumentException>(() => new GameFlowStepException(" ", "Step", failure));
            Assert.Throws<ArgumentException>(() => new GameFlowStepException("Startup", " ", failure));
            Assert.Throws<ArgumentNullException>(() => new GameFlowStepException("Startup", "Step", null));
            Assert.Throws<ArgumentException>(() => new GameFlowStepTimeoutException(" ", 1f, failure));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameFlowStepTimeoutException("Step", float.NaN, failure));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameFlowStepTimeoutException("Step", float.PositiveInfinity, failure));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameFlowStepTimeoutException("Step", 0f, failure));
            Assert.Throws<ArgumentNullException>(() => new GameFlowStepTimeoutException("Step", 1f, null));
        }

        [Test]
        public async Task RunAsync_WhenAbortFails_WrapsOriginalFailure()
        {
            InvalidOperationException failure = new InvalidOperationException("abort failure");
            ScriptedStep step = CreateStep("Fail", failure, int.MaxValue);
            ConfigureFailurePolicy(step, GameFlowFailureMode.Abort);
            ExpectFailureWarning("abort", 1, 1);

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                GameFlowStepException actual = null;

                try
                {
                    await flow.RunAsync().AsTask();
                }
                catch (GameFlowStepException exception)
                {
                    actual = exception;
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.InnerException, Is.SameAs(failure));
                Assert.That(actual.PhaseName, Is.EqualTo("Startup"));
                Assert.That(actual.StepName, Is.EqualTo("Fail"));
                Assert.That(flow.IsCompleted, Is.False);
                Assert.That(step.ExecutionCount, Is.EqualTo(1));

                GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                GameFlowProgressSnapshot progress = application.Services.GetRequiredService<IGameFlowProgress>().GetSnapshot();

                Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Failed));
                Assert.That(diagnostics.Steps, Has.Count.EqualTo(1));
                Assert.That(diagnostics.Steps[0].State, Is.EqualTo(GameFlowStepState.Failed));
                Assert.That(diagnostics.Steps[0].Action, Is.EqualTo("abort"));
                Assert.That(progress.Entries[0].State, Is.EqualTo(GameFlowProgressState.Failed));
            }
        }

        [Test]
        public async Task RunAsync_WhenContinueFails_AdvancesWithFailureEvidence()
        {
            List<string> calls = new List<string>();
            ScriptedStep failing = CreateStep("Optional", new InvalidOperationException("optional failed"), int.MaxValue, calls);
            ScriptedStep next = CreateStep("Required", calls: calls);
            ConfigureFailurePolicy(failing, GameFlowFailureMode.Continue);
            ExpectFailureWarning("continue", 1, 1, "Optional");

            using (IApplication application = BuildApplication(failing, next))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();

                await flow.RunAsync().AsTask();

                Assert.That(flow.IsCompleted, Is.True);
                Assert.That(calls, Is.EqualTo(new[] { "Optional", "Required" }));

                GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                GameFlowProgressSnapshot progress = application.Services.GetRequiredService<IGameFlowProgress>().GetSnapshot();

                Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Succeeded));
                Assert.That(diagnostics.Steps, Has.Count.EqualTo(2));
                Assert.That(diagnostics.Steps[0].State, Is.EqualTo(GameFlowStepState.Failed));
                Assert.That(diagnostics.Steps[0].Action, Is.EqualTo("continue"));
                Assert.That(diagnostics.Steps[1].State, Is.EqualTo(GameFlowStepState.Succeeded));
                Assert.That(progress.Entries[0].State, Is.EqualTo(GameFlowProgressState.Skipped));
                Assert.That(progress.Entries[1].State, Is.EqualTo(GameFlowProgressState.Completed));
                Assert.That(progress.OverallProgress, Is.EqualTo(1f));
            }
        }

        [Test]
        public async Task RunAsync_WhenRetrySucceeds_UsesBoundedAttempts()
        {
            InvalidOperationException failure = new InvalidOperationException("retry failure");
            ScriptedStep step = CreateStep("Retry", failure, 2);
            ConfigureFailurePolicy(step, GameFlowFailureMode.RetryThenAbort, 2);
            RecordingFailureHandler handler = new RecordingFailureHandler();
            ExpectFailureWarning("retry", 1, 3, "Retry");
            ExpectFailureWarning("retry", 2, 3, "Retry");

            using (IApplication application =
                   BuildApplication(new[] { step }, handler))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();

                await flow.RunAsync().AsTask();

                Assert.That(flow.IsCompleted, Is.True);
                Assert.That(step.ExecutionCount, Is.EqualTo(3));
                Assert.That(handler.Failures, Has.Count.EqualTo(2));
                Assert.That(handler.Failures[0].Attempt, Is.EqualTo(1));
                Assert.That(handler.Failures[1].Attempt, Is.EqualTo(2));
                Assert.That(handler.Failures[0].MaximumAttempts, Is.EqualTo(3));
                Assert.That(handler.Failures[0].WillRetry, Is.True);
                Assert.That(handler.Failures[1].WillRetry, Is.True);

                GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                Assert.That(diagnostics.Steps, Has.Count.EqualTo(3));
                Assert.That(diagnostics.Steps[0].Action, Is.EqualTo("retry"));
                Assert.That(diagnostics.Steps[1].Action, Is.EqualTo("retry"));
                Assert.That(diagnostics.Steps[2].State, Is.EqualTo(GameFlowStepState.Succeeded));
            }
        }

        [Test]
        public async Task RunAsync_WhenRetryPolicyChangesAfterPlanCreation_UsesOriginalPolicy()
        {
            ScriptedStep step = CreateStep("Retry", new InvalidOperationException("retry failure"), 1);
            ConfigureFailurePolicy(step, GameFlowFailureMode.RetryThenAbort, 1);
            RecordingFailureHandler handler = new RecordingFailureHandler();
            ExpectFailureWarning("retry", 1, 2, "Retry");

            using (IApplication application = BuildApplication(new[] { step }, handler))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                ConfigureFailurePolicy(step, GameFlowFailureMode.RetryThenAbort, int.MaxValue);

                await flow.RunAsync().AsTask();

                Assert.That(flow.IsCompleted, Is.True);
                Assert.That(step.ExecutionCount, Is.EqualTo(2));
                Assert.That(handler.Failures, Has.Count.EqualTo(1));
                Assert.That(handler.Failures[0].Step, Is.SameAs(step));
                Assert.That(handler.Failures[0].MaximumAttempts, Is.EqualTo(2));
                Assert.That(handler.Failures[0].WillRetry, Is.True);
            }
        }

        [Test]
        public async Task RunAsync_WhenFailureModeChangesBetweenAttempts_UsesOriginalFinalAction()
        {
            ScriptedStep step = CreateStep("Retry", new InvalidOperationException("retry exhausted"), 2);
            ScriptedStep next = CreateStep("Next");
            ConfigureFailurePolicy(step, GameFlowFailureMode.RetryThenContinue, 1);
            RecordingFailureHandler handler = new RecordingFailureHandler
            {
                OnFailure = failure => ConfigureFailurePolicy(failure.Step, GameFlowFailureMode.Abort)
            };
            ExpectFailureWarning("retry", 1, 2, "Retry");
            ExpectFailureWarning("continue", 2, 2, "Retry");

            using (IApplication application = BuildApplication(new[] { step, next }, handler))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                await flow.RunAsync().AsTask();

                Assert.That(flow.IsCompleted, Is.True);
                Assert.That(step.ExecutionCount, Is.EqualTo(2));
                Assert.That(next.ExecutionCount, Is.EqualTo(1));
                Assert.That(handler.Failures, Has.Count.EqualTo(2));
                Assert.That(handler.Failures[1].WillContinue, Is.True);
                Assert.That(handler.Failures[1].WillRetry, Is.False);
            }
        }

        [Test]
        public async Task RunAsync_WhenRetryDelayChangesAfterPlanCreation_UsesOriginalDelay()
        {
            ScriptedStep step = CreateStep("Retry", new InvalidOperationException("retry failure"), 1);
            ConfigureFailurePolicy(step, GameFlowFailureMode.RetryThenAbort, 1);
            SetField<GameFlowStep, float>(step, "retryDelaySeconds", 0f);
            ExpectFailureWarning("retry", 1, 2, "Retry");

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                SetField<GameFlowStep, float>(step, "retryDelaySeconds", float.MaxValue);

                await flow.RunAsync().AsTask();

                Assert.That(flow.IsCompleted, Is.True);
                Assert.That(step.ExecutionCount, Is.EqualTo(2));
            }
        }

        [Test]
        public async Task RunAsync_WhenTimeoutChangesAfterPlanCreation_UsesOriginalTimeout()
        {
            ScriptedStep step = CreateStep("Untimed");
            SetField<GameFlowStep, float>(step, "timeoutSeconds", 0f);

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                SetField<GameFlowStep, float>(step, "timeoutSeconds", float.MaxValue);

                await flow.RunAsync().AsTask();

                Assert.That(flow.IsCompleted, Is.True);
                Assert.That(step.ExecutionCount, Is.EqualTo(1));
                GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                Assert.That(diagnostics.Steps, Has.Count.EqualTo(1));
                Assert.That(diagnostics.Steps[0].State, Is.EqualTo(GameFlowStepState.Succeeded));
            }
        }

        [Test]
        public async Task RunAsync_WhenRetriesExhausted_UsesFinalContinueAction()
        {
            List<string> calls = new List<string>();
            ScriptedStep retry = CreateStep("Retry", new InvalidOperationException("retry exhausted"), int.MaxValue, calls);
            ScriptedStep next = CreateStep("Next", calls: calls);
            ConfigureFailurePolicy(retry, GameFlowFailureMode.RetryThenContinue, 2);
            ExpectFailureWarning("retry", 1, 3, "Retry");
            ExpectFailureWarning("retry", 2, 3, "Retry");
            ExpectFailureWarning("continue", 3, 3, "Retry");

            using (IApplication application = BuildApplication(retry, next))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();

                await flow.RunAsync().AsTask();

                Assert.That(flow.IsCompleted, Is.True);
                Assert.That(retry.ExecutionCount, Is.EqualTo(3));
                Assert.That(calls, Is.EqualTo(new[]
                {
                    "Retry",
                    "Retry",
                    "Retry",
                    "Next"
                }));

                GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                Assert.That(diagnostics.Steps, Has.Count.EqualTo(4));
                Assert.That(diagnostics.Steps[0].Action, Is.EqualTo("retry"));
                Assert.That(diagnostics.Steps[1].Action, Is.EqualTo("retry"));
                Assert.That(diagnostics.Steps[2].Action, Is.EqualTo("continue"));
                Assert.That(diagnostics.Steps[3].State, Is.EqualTo(GameFlowStepState.Succeeded));
            }
        }

        [Test]
        public async Task RunAsync_WhenFailureHandlerFails_PreservesOriginalFailure()
        {
            InvalidOperationException stepFailure = new InvalidOperationException("step failed");
            InvalidOperationException handlerFailure = new InvalidOperationException("handler failed");
            ScriptedStep step = CreateStep("Fail", stepFailure, int.MaxValue);
            ConfigureFailurePolicy(step, GameFlowFailureMode.Abort);
            FailingFailureHandler failingHandler = new FailingFailureHandler(handlerFailure);
            RecordingFailureHandler recordingHandler = new RecordingFailureHandler();
            LogAssert.Expect(LogType.Exception, new Regex("handler failed", RegexOptions.Singleline));
            ExpectFailureWarning("abort", 1, 1);

            using (IApplication application = BuildApplication(
                       new[] { step },
                       failingHandler,
                       recordingHandler))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                GameFlowStepException actual = null;

                try
                {
                    await flow.RunAsync().AsTask();
                }
                catch (GameFlowStepException exception)
                {
                    actual = exception;
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.InnerException, Is.SameAs(stepFailure));
                Assert.That(recordingHandler.Failures, Has.Count.EqualTo(1));
                Assert.That(recordingHandler.Failures[0].Exception, Is.SameAs(stepFailure));
            }
        }

        [Test]
        public async Task RunAsync_WhenStepDestroysItselfAndFails_AbortsAndPreservesFailure()
        {
            InvalidOperationException failure = new InvalidOperationException("step failed after destruction");
            ScriptedStep step = CreateStep("Destroyed", failure, 1);
            ConfigureFailurePolicy(step, GameFlowFailureMode.RetryThenContinue, 1);
            step.BeforeFailure = () => UnityEngine.Object.DestroyImmediate(step);
            RecordingFailureHandler handler = new RecordingFailureHandler();
            ExpectFailureWarning("abort", 1, 2, "Destroyed");

            using (IApplication application = BuildApplication(new[] { step }, handler))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                GameFlowStepException actual = null;

                try
                {
                    await flow.RunAsync().AsTask();
                }
                catch (GameFlowStepException exception)
                {
                    actual = exception;
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.InnerException, Is.SameAs(failure));
                Assert.That(actual.StepName, Is.EqualTo("Destroyed"));
                Assert.That(step.ExecutionCount, Is.EqualTo(1));
                Assert.That(handler.Failures, Has.Count.EqualTo(1));
                Assert.That(ReferenceEquals(handler.Failures[0].Step, step), Is.True);
                Assert.That(handler.Failures[0].WillRetry, Is.False);
                Assert.That(handler.Failures[0].WillContinue, Is.False);
                Assert.That(flow.IsCompleted, Is.False);
            }
        }

        [Test]
        public async Task RunAsync_WhenFailureHandlerDestroysStepBeforeRetry_PreservesFailure()
        {
            InvalidOperationException failure = new InvalidOperationException("original retry failure");
            ScriptedStep step = CreateStep("Retry", failure, 1);
            ConfigureFailurePolicy(step, GameFlowFailureMode.RetryThenAbort, 1);
            RecordingFailureHandler handler = new RecordingFailureHandler
            {
                OnFailure = evidence => UnityEngine.Object.DestroyImmediate(evidence.Step)
            };
            ExpectFailureWarning("retry", 1, 2, "Retry");

            using (IApplication application = BuildApplication(new[] { step }, handler))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                GameFlowStepException actual = null;

                try
                {
                    await flow.RunAsync().AsTask();
                }
                catch (GameFlowStepException exception)
                {
                    actual = exception;
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.InnerException, Is.SameAs(failure));
                Assert.That(step.ExecutionCount, Is.EqualTo(1));
                Assert.That(handler.Failures, Has.Count.EqualTo(1));
                GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                Assert.That(diagnostics.Steps, Has.Count.EqualTo(1));
                Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Failed));
                GameFlowProgressSnapshot progress = application.Services.GetRequiredService<IGameFlowProgress>().GetSnapshot();
                Assert.That(progress.Entries[0].State, Is.EqualTo(GameFlowProgressState.Failed));
            }
        }

        [Test]
        public async Task RunAsync_WhenFailureHandlerDestroysStepAndThrows_PreservesFailure()
        {
            InvalidOperationException failure = new InvalidOperationException("original continue failure");
            ScriptedStep step = CreateStep("Optional", failure, 1);
            ScriptedStep next = CreateStep("Next");
            ConfigureFailurePolicy(step, GameFlowFailureMode.Continue);
            RecordingFailureHandler handler = new RecordingFailureHandler
            {
                OnFailure = evidence =>
                {
                    UnityEngine.Object.DestroyImmediate(evidence.Step);
                    throw new InvalidOperationException("handler destroyed step");
                }
            };
            LogAssert.Expect(LogType.Exception, new Regex("handler destroyed step", RegexOptions.Singleline));
            ExpectFailureWarning("continue", 1, 1, "Optional");

            using (IApplication application = BuildApplication(new[] { step, next }, handler))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                GameFlowStepException actual = null;

                try
                {
                    await flow.RunAsync().AsTask();
                }
                catch (GameFlowStepException exception)
                {
                    actual = exception;
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.InnerException, Is.SameAs(failure));
                Assert.That(actual.StepName, Is.EqualTo("Optional"));
                Assert.That(next.ExecutionCount, Is.Zero);
                Assert.That(flow.IsCompleted, Is.False);
                Assert.That(application.Services.GetRequiredService<IGameFlowProgress>().GetSnapshot().Entries[0].State,
                    Is.EqualTo(GameFlowProgressState.Failed));
            }
        }

        [Test]
        public async Task RunAsync_WhenStepIsRenamedAfterPlanCreation_PreservesDiagnosticIdentity()
        {
            InvalidOperationException failure = new InvalidOperationException("renamed step failed");
            ScriptedStep step = CreateStep("Original", failure, 1);
            ExpectFailureWarning("abort", 1, 1, "Original");

            using (IApplication application = BuildApplication(step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                step.name = "Renamed";
                GameFlowStepException actual = null;

                try
                {
                    await flow.RunAsync().AsTask();
                }
                catch (GameFlowStepException exception)
                {
                    actual = exception;
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.InnerException, Is.SameAs(failure));
                Assert.That(actual.StepName, Is.EqualTo("Original"));
                GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                Assert.That(diagnostics.Steps[0].StepName, Is.EqualTo("Original"));
                GameFlowProgressSnapshot progress = application.Services.GetRequiredService<IGameFlowProgress>().GetSnapshot();
                Assert.That(progress.Entries[0].StepName, Is.EqualTo("Original"));
            }
        }

        private IApplication BuildApplication(params ScriptedStep[] steps)
        {
            return BuildApplication(steps, Array.Empty<IGameFlowFailureHandler>());
        }

        private IApplication BuildApplication(IReadOnlyList<ScriptedStep> steps, params IGameFlowFailureHandler[] failureHandlers)
        {
            GameFlowPipelineConfig pipeline = CreatePipeline(steps);
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton(pipeline);

            for (int index = 0;
                 index < failureHandlers.Length;
                 index++)
            {
                builder.Services.AddSingletonToCollection<IGameFlowFailureHandler>(failureHandlers[index]);
            }

            builder.Modules.Add(new GameFlowModule());
            return builder.Build();
        }

        private GameFlowPipelineConfig CreatePipeline(IReadOnlyList<ScriptedStep> steps)
        {
            GameFlowStep[] configuredSteps = new GameFlowStep[steps.Count];

            for (int index = 0; index < steps.Count; index++)
            {
                configuredSteps[index] = steps[index];
            }

            GameFlowPhase phase = new GameFlowPhase();
            SetField(phase, "name", "Startup");
            SetField(phase, "executionMode", GameFlowExecutionMode.Sequential);
            SetField(phase, "steps", configuredSteps);

            GameFlowPipelineConfig pipeline = CreateAsset<GameFlowPipelineConfig>();
            SetField(pipeline, "phases", new[] { phase });
            return pipeline;
        }

        private ScriptedStep CreateStep(string name, Exception failure = null, int failuresBeforeSuccess = 0, List<string> calls = null)
        {
            ScriptedStep step = CreateAsset<ScriptedStep>();
            step.name = name;
            step.Failure = failure;
            step.FailuresBeforeSuccess = failuresBeforeSuccess;
            step.Calls = calls;
            return step;
        }

        private static void ConfigureFailurePolicy(GameFlowStep step, GameFlowFailureMode failureMode, int maxRetryCount = 0)
        {
            SetField<GameFlowStep, GameFlowFailureMode>(step, "failureMode", failureMode);
            SetField<GameFlowStep, int>(step, "maxRetryCount", maxRetryCount);
        }

        private static GameFlowFailure CreateFailure(
            string phaseName,
            GameFlowStep step,
            Exception exception,
            int attempt,
            int maximumAttempts,
            bool willRetry = false,
            bool willContinue = false)
        {
            return new GameFlowFailure(phaseName, step, exception, attempt, maximumAttempts, willRetry, willContinue);
        }

        private static void ExpectFailureWarning(string action, int attempt, int maximumAttempts, string stepName = "Fail")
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

        private static void SetField<TTarget, TValue>(TTarget target, string fieldName, TValue value)
        {
            FieldInfo field = typeof(TTarget).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(field, Is.Not.Null, $"Expected serialized field '{fieldName}'.");
            field.SetValue(target, value);
        }

        private sealed class ScriptedStep : GameFlowStep
        {
            public Exception Failure { get; set; }

            public int FailuresBeforeSuccess { get; set; }

            public Action BeforeFailure { get; set; }

            public List<string> Calls { get; set; }

            public int ExecutionCount { get; private set; }

            public override UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ExecutionCount++;
                Calls?.Add(name);

                if (ExecutionCount <= FailuresBeforeSuccess)
                {
                    BeforeFailure?.Invoke();
                    throw Failure ?? new InvalidOperationException("Scripted failure was not configured.");
                }

                return UniTask.CompletedTask;
            }
        }

        private sealed class RecordingFailureHandler : IGameFlowFailureHandler
        {
            public List<GameFlowFailure> Failures { get; } = new List<GameFlowFailure>();

            public Action<GameFlowFailure> OnFailure { get; set; }

            public UniTask HandleAsync(GameFlowFailure failure, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Failures.Add(failure);
                OnFailure?.Invoke(failure);
                return UniTask.CompletedTask;
            }
        }

        private sealed class FailingFailureHandler : IGameFlowFailureHandler
        {
            private readonly Exception _failure;

            public FailingFailureHandler(Exception failure)
            {
                _failure = failure;
            }

            public UniTask HandleAsync(GameFlowFailure failure, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw _failure;
            }
        }
    }
}
