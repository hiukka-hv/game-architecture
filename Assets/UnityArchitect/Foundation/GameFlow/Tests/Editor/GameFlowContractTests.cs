using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.GameFlow.Tests
{
    [Timeout(10000)]
    public sealed class GameFlowContractTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();
        private RecordingFailureHandler _failureHandler;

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
            _failureHandler = null;
        }

        [Test]
        public async Task RunAsync_WhenConditionFails_ReportsPhaseFailureOnce()
        {
            RecordingCondition condition = CreateAsset<RecordingCondition>();
            condition.Failure = new InvalidOperationException("condition failed");
            _failureHandler = new RecordingFailureHandler();

            using (IApplication application = BuildApplication(
                condition, CreateAsset<RecordingScope>(), CreateAsset<RecordingStep>()))
            {
                try
                {
                    await application.Services.GetRequiredService<IGameFlow>().RunAsync().AsTask();
                }
                catch (InvalidOperationException)
                {
                }
            }

            Assert.That(_failureHandler.Failures, Has.Count.EqualTo(1));
            Assert.That(_failureHandler.Failures[0].Step, Is.Null);
            Assert.That(_failureHandler.Failures[0].PhaseName, Is.EqualTo("Startup"));
            Assert.That(_failureHandler.Failures[0].WillContinue, Is.False);
        }

        [Test]
        public async Task RunAsync_WhenConditionSkipsPhase_SkipsScopeAndStep()
        {
            RecordingCondition condition = CreateAsset<RecordingCondition>();
            RecordingScope scope = CreateAsset<RecordingScope>();
            RecordingStep step = CreateAsset<RecordingStep>();
            condition.Result = false;
            condition.name = "SkipStartup";
            scope.name = "StartupScope";
            step.name = "SkippedStep";

            using (IApplication application = BuildApplication(condition, scope, step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();

                await flow.RunAsync().AsTask();

                Assert.That(flow.IsCompleted, Is.True);
                Assert.That(condition.EvaluationCount, Is.EqualTo(1));
                Assert.That(scope.ExecutionCount, Is.Zero);
                Assert.That(step.ExecutionCount, Is.Zero);

                GameFlowProgressSnapshot progress = application.Services.GetRequiredService<IGameFlowProgress>().GetSnapshot();
                Assert.That(progress.OverallProgress, Is.EqualTo(1f));
                Assert.That(progress.Entries[0].State, Is.EqualTo(GameFlowProgressState.Skipped));

                GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Succeeded));
                Assert.That(diagnostics.Steps, Is.Empty);
            }
        }

        [Test]
        public async Task RunAsync_WhenConditionFails_WrapsFailureWithPhaseContext()
        {
            InvalidOperationException failure = new InvalidOperationException("condition failed");
            RecordingCondition condition = CreateAsset<RecordingCondition>();
            RecordingScope scope = CreateAsset<RecordingScope>();
            RecordingStep step = CreateAsset<RecordingStep>();
            condition.Failure = failure;
            condition.name = "StartupCondition";
            scope.name = "StartupScope";
            step.name = "BlockedStep";

            using (IApplication application = BuildApplication(condition, scope, step))
            {
                InvalidOperationException actual = null;

                try
                {
                    await application.Services.GetRequiredService<IGameFlow>().RunAsync().AsTask();
                }
                catch (InvalidOperationException exception)
                {
                    actual = exception;
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.InnerException, Is.SameAs(failure));
                Assert.That(actual.Message, Does.Contain("StartupCondition"));
                Assert.That(actual.Message, Does.Contain("Startup"));
                Assert.That(scope.ExecutionCount, Is.Zero);
                Assert.That(step.ExecutionCount, Is.Zero);
                Assert.That(
                    application.Services
                        .GetRequiredService<IGameFlowDiagnostics>()
                        .GetSnapshot()
                        .State,
                    Is.EqualTo(GameFlowRunState.Failed));
            }
        }

        [TestCase(true, "destroyed condition")]
        [TestCase(false, "destroyed scope")]
        public async Task RunAsync_WhenRequiredPhaseReferenceIsDestroyed_RejectsExecution(bool destroyCondition, string expectedMessage)
        {
            RecordingCondition condition = CreateAsset<RecordingCondition>();
            RecordingScope scope = CreateAsset<RecordingScope>();
            RecordingStep step = CreateAsset<RecordingStep>();

            using (IApplication application = BuildApplication(condition, scope, step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                UnityEngine.Object reference = destroyCondition ? (UnityEngine.Object)condition : scope;
                UnityEngine.Object.DestroyImmediate(reference);

                Assert.That(ReferenceEquals(reference, null), Is.False);
                Assert.That(reference == null, Is.True);

                InvalidOperationException actual = null;

                try
                {
                    await flow.RunAsync().AsTask();
                }
                catch (InvalidOperationException exception)
                {
                    actual = exception;
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.Message, Does.Contain("Startup").And.Contain(expectedMessage));
                Assert.That(condition.EvaluationCount, Is.EqualTo(destroyCondition ? 0 : 1));
                Assert.That(scope.ExecutionCount, Is.Zero);
                Assert.That(step.ExecutionCount, Is.Zero);
                Assert.That(flow.IsCompleted, Is.False);
                Assert.That(application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot().State,
                    Is.EqualTo(GameFlowRunState.Failed));
            }
        }

        [Test]
        public async Task RunAsync_WhenConditionSkipsPhaseAndScopeIsDestroyed_SkipsExecution()
        {
            RecordingCondition condition = CreateAsset<RecordingCondition>();
            RecordingScope scope = CreateAsset<RecordingScope>();
            RecordingStep step = CreateAsset<RecordingStep>();
            condition.Result = false;

            using (IApplication application = BuildApplication(condition, scope, step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                UnityEngine.Object.DestroyImmediate(scope);

                Assert.That(ReferenceEquals(scope, null), Is.False);
                Assert.That(scope == null, Is.True);
                await flow.RunAsync().AsTask();

                Assert.That(flow.IsCompleted, Is.True);
                Assert.That(condition.EvaluationCount, Is.EqualTo(1));
                Assert.That(scope.ExecutionCount, Is.Zero);
                Assert.That(step.ExecutionCount, Is.Zero);

                GameFlowProgressSnapshot progress = application.Services.GetRequiredService<IGameFlowProgress>().GetSnapshot();
                Assert.That(progress.Entries[0].State, Is.EqualTo(GameFlowProgressState.Skipped));
                Assert.That(application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot().State,
                    Is.EqualTo(GameFlowRunState.Succeeded));
            }
        }

        [Test]
        public async Task RunAsync_WhenScopeWrapsPhase_PreservesExecutionOrder()
        {
            List<string> calls = new List<string>();
            RecordingScope scope = CreateAsset<RecordingScope>();
            RecordingStep step = CreateAsset<RecordingStep>();
            scope.Calls = calls;
            scope.name = "StartupScope";
            step.Calls = calls;
            step.name = "Initialize";

            using (IApplication application = BuildApplication(null, scope, step))
            {
                await application.Services.GetRequiredService<IGameFlow>().RunAsync().AsTask();

                Assert.That(calls, Is.EqualTo(new[]
                        {
                            "scope-before",
                            "step",
                            "scope-after"
                        }));
                Assert.That(scope.ExecutionCount, Is.EqualTo(1));
                Assert.That(step.ExecutionCount, Is.EqualTo(1));
                Assert.That(scope.ReceivedContext, Is.Not.Null);
                Assert.That(scope.ReceivedToken.CanBeCanceled, Is.True);
            }
        }

        [Test]
        public void ScopeValidate_WhenReferenceIsMissing_ReportsOwnedField()
        {
            RequiredReferenceScope scope = CreateAsset<RequiredReferenceScope>();
            scope.name = "OwnedScope";

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(scope.Validate);

            Assert.That(exception.Message, Does.Contain("OwnedScope"));
            Assert.That(exception.Message, Does.Contain("reference"));

            scope.Reference = CreateAsset<RecordingStep>();

            Assert.DoesNotThrow(scope.Validate);
        }

        [Test]
        public async Task RunAsync_WhenCalledAfterCompletion_RejectsSecondRun()
        {
            RecordingStep step = CreateAsset<RecordingStep>();
            step.name = "Once";

            using (IApplication application = BuildApplication(null, null, step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();

                await flow.RunAsync().AsTask();

                InvalidOperationException actual = null;

                try
                {
                    await flow.RunAsync().AsTask();
                }
                catch (InvalidOperationException exception)
                {
                    actual = exception;
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.Message, Does.Contain("already started"));
                Assert.That(step.ExecutionCount, Is.EqualTo(1));
                Assert.That(flow.IsCompleted, Is.True);
            }
        }

        [Test]
        public async Task Dispose_WhenCalledBeforeRun_PreventsExecutionAndRepeatsSafely()
        {
            RecordingStep step = CreateAsset<RecordingStep>();
            step.name = "NeverRuns";
            IApplication application = BuildApplication(null, null, step);

            try
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                IDisposable disposable = (IDisposable)flow;

                Assert.DoesNotThrow(disposable.Dispose);
                Assert.DoesNotThrow(disposable.Dispose);

                ObjectDisposedException actual = null;

                try
                {
                    await flow.RunAsync().AsTask();
                }
                catch (ObjectDisposedException exception)
                {
                    actual = exception;
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(step.ExecutionCount, Is.Zero);
                Assert.That(flow.IsCompleted, Is.False);
            }
            finally
            {
                application.Dispose();
            }
        }

        [TestCase(GameFlowExecutionMode.Sequential)]
        [TestCase(GameFlowExecutionMode.Parallel)]
        public async Task RunAsync_WhenStepIsDestroyedBeforeExecution_RejectsWithoutAttempt(GameFlowExecutionMode executionMode)
        {
            RecordingStep step = CreateAsset<RecordingStep>();
            step.name = "DestroyedStep";

            using (IApplication application = BuildApplication(executionMode, null, null, step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                UnityEngine.Object.DestroyImmediate(step);
                InvalidOperationException actual = null;

                try
                {
                    await flow.RunAsync().AsTask();
                }
                catch (InvalidOperationException exception)
                {
                    actual = exception;
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.Message, Does.Contain("Startup").And.Contain("DestroyedStep"));
                Assert.That(step.ExecutionCount, Is.Zero);
                Assert.That(flow.IsCompleted, Is.False);
                GameFlowDiagnosticsSnapshot diagnostics = application.Services.GetRequiredService<IGameFlowDiagnostics>().GetSnapshot();
                Assert.That(diagnostics.Steps, Is.Empty);
                Assert.That(diagnostics.State, Is.EqualTo(GameFlowRunState.Failed));
                GameFlowProgressSnapshot progress = application.Services.GetRequiredService<IGameFlowProgress>().GetSnapshot();
                Assert.That(progress.Entries[0].State, Is.EqualTo(GameFlowProgressState.Failed));
            }
        }

        [Test]
        public async Task RunAsync_WhenConditionDestroysItselfAndFails_PreservesFailure()
        {
            InvalidOperationException failure = new InvalidOperationException("condition destroyed");
            RecordingCondition condition = CreateAsset<RecordingCondition>();
            RecordingStep step = CreateAsset<RecordingStep>();
            condition.name = "OriginalCondition";
            condition.Failure = failure;
            condition.BeforeFailure = () => UnityEngine.Object.DestroyImmediate(condition);

            using (IApplication application = BuildApplication(condition, null, step))
            {
                IGameFlow flow = application.Services.GetRequiredService<IGameFlow>();
                InvalidOperationException actual = null;

                try
                {
                    await flow.RunAsync().AsTask();
                }
                catch (InvalidOperationException exception)
                {
                    actual = exception;
                }

                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.Message, Does.Contain("OriginalCondition").And.Contain("Startup"));
                Assert.That(actual.InnerException, Is.SameAs(failure));
                Assert.That(step.ExecutionCount, Is.Zero);
                Assert.That(flow.IsCompleted, Is.False);
            }
        }

        private IApplication BuildApplication(GameFlowCondition condition, GameFlowPhaseScope scope, params GameFlowStep[] steps)
        {
            return BuildApplication(GameFlowExecutionMode.Sequential, condition, scope, steps);
        }

        private IApplication BuildApplication(
            GameFlowExecutionMode executionMode,
            GameFlowCondition condition,
            GameFlowPhaseScope scope,
            params GameFlowStep[] steps)
        {
            GameFlowPhase phase = new GameFlowPhase();
            SetField(phase, "name", "Startup");
            SetField(phase, "executionMode", executionMode);
            SetField(phase, "condition", condition);
            SetField(phase, "scope", scope);
            SetField(phase, "steps", steps);

            GameFlowPipelineConfig pipeline = CreateAsset<GameFlowPipelineConfig>();
            SetField(pipeline, "phases", new[] { phase });

            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton(pipeline);
            if (_failureHandler != null)
            {
                builder.Services.AddSingletonToCollection<IGameFlowFailureHandler>(_failureHandler);
            }

            builder.Modules.Add(new GameFlowModule());
            return builder.Build();
        }

        private sealed class RecordingFailureHandler : IGameFlowFailureHandler
        {
            public List<GameFlowFailure> Failures { get; } = new List<GameFlowFailure>();

            public UniTask HandleAsync(GameFlowFailure failure, CancellationToken cancellationToken = default)
            {
                Failures.Add(failure);
                return UniTask.CompletedTask;
            }
        }

        private TAsset CreateAsset<TAsset>()
            where TAsset : ScriptableObject
        {
            TAsset asset = ScriptableObject.CreateInstance<TAsset>();
            _createdObjects.Add(asset);
            return asset;
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(field, Is.Not.Null, $"Expected serialized field '{fieldName}'.");
            field.SetValue(target, value);
        }

        private sealed class RecordingCondition : GameFlowCondition
        {
            public bool Result { get; set; } = true;

            public Exception Failure { get; set; }

            public Action BeforeFailure { get; set; }

            public int EvaluationCount { get; private set; }

            public override UniTask<bool> EvaluateAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                EvaluationCount++;

                if (Failure != null)
                {
                    BeforeFailure?.Invoke();
                    throw Failure;
                }

                return UniTask.FromResult(Result);
            }
        }

        private sealed class RecordingScope : GameFlowPhaseScope
        {
            public List<string> Calls { get; set; }

            public int ExecutionCount { get; private set; }

            public GameFlowContext ReceivedContext { get; private set; }

            public CancellationToken ReceivedToken { get; private set; }

            public override async UniTask ExecuteAsync(
                Func<CancellationToken, UniTask> operation,
                GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                ExecutionCount++;
                ReceivedContext = context;
                ReceivedToken = cancellationToken;
                Calls?.Add("scope-before");
                await operation(cancellationToken);
                Calls?.Add("scope-after");
            }
        }

        private sealed class RequiredReferenceScope : GameFlowPhaseScope
        {
            public UnityEngine.Object Reference { get; set; }

            public override void Validate()
            {
                Require(Reference, "reference");
            }

            public override UniTask ExecuteAsync(
                Func<CancellationToken, UniTask> operation,
                GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                return operation(cancellationToken);
            }
        }

        private sealed class RecordingStep : GameFlowStep
        {
            public List<string> Calls { get; set; }

            public int ExecutionCount { get; private set; }

            public override UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ExecutionCount++;
                Calls?.Add("step");
                return UniTask.CompletedTask;
            }
        }
    }
}
