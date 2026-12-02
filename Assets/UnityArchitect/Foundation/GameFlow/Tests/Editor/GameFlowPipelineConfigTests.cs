using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace UnityArchitect.GameFlow.Tests
{
    public sealed class GameFlowPipelineConfigTests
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
        public void Collections_WhenRead_ReturnImmutableOrderedSnapshots()
        {
            RecordingStep firstStep = CreateAsset<RecordingStep>();
            RecordingStep secondStep = CreateAsset<RecordingStep>();
            GameFlowStep[] authoredSteps = { firstStep, secondStep };
            GameFlowPhase firstPhase = CreatePhase("First", GameFlowExecutionMode.Sequential, authoredSteps);
            GameFlowPhase secondPhase = CreatePhase("Second", GameFlowExecutionMode.Sequential, secondStep);
            GameFlowPhase[] authoredPhases = { firstPhase, secondPhase };
            GameFlowPipelineConfig pipeline = CreatePipeline(authoredPhases);

            IReadOnlyList<GameFlowPhase> phaseSnapshot = pipeline.Phases;
            IReadOnlyList<GameFlowStep> stepSnapshot = firstPhase.Steps;
            authoredPhases[0] = secondPhase;
            authoredSteps[0] = secondStep;

            Assert.That(phaseSnapshot, Has.Count.EqualTo(2));
            Assert.That(phaseSnapshot[0], Is.SameAs(firstPhase));
            Assert.That(phaseSnapshot[1], Is.SameAs(secondPhase));
            Assert.That(stepSnapshot, Has.Count.EqualTo(2));
            Assert.That(stepSnapshot[0], Is.SameAs(firstStep));
            Assert.That(stepSnapshot[1], Is.SameAs(secondStep));

            IList<GameFlowPhase> mutablePhases = phaseSnapshot as IList<GameFlowPhase>;
            IList<GameFlowStep> mutableSteps = stepSnapshot as IList<GameFlowStep>;

            Assert.That(mutablePhases, Is.Not.Null);
            Assert.That(mutableSteps, Is.Not.Null);
            Assert.Throws<NotSupportedException>(() => mutablePhases[0] = secondPhase);
            Assert.Throws<NotSupportedException>(() => mutableSteps[0] = secondStep);
        }

        [Test]
        public void Validate_WhenConfigurationIsValid_InvokesNestedValidators()
        {
            RecordingCondition condition = CreateAsset<RecordingCondition>();
            RecordingScope scope = CreateAsset<RecordingScope>();
            RecordingStep step = CreateAsset<RecordingStep>();
            GameFlowPhase phase = CreatePhase("Startup", GameFlowExecutionMode.Sequential, step);
            SetField(phase, "condition", condition);
            SetField(phase, "scope", scope);
            GameFlowPipelineConfig pipeline = CreatePipeline(phase);

            Assert.DoesNotThrow(pipeline.Validate);

            Assert.That(condition.ValidationCount, Is.EqualTo(1));
            Assert.That(scope.ValidationCount, Is.EqualTo(1));
            Assert.That(step.ValidationCount, Is.EqualTo(1));
        }

        [Test]
        public void Validate_WhenOptionalReferencesAreUnassigned_AcceptsConfiguration()
        {
            RecordingStep step = CreateAsset<RecordingStep>();
            GameFlowPhase phase = CreatePhase("Startup", GameFlowExecutionMode.Sequential, step);
            GameFlowPipelineConfig pipeline = CreatePipeline(phase);

            Assert.That(ReferenceEquals(phase.Condition, null), Is.True);
            Assert.That(ReferenceEquals(phase.Scope, null), Is.True);
            Assert.DoesNotThrow(pipeline.Validate);
            Assert.That(step.ValidationCount, Is.EqualTo(1));
        }

        [Test]
        public void Validate_WhenConditionIsDestroyed_RejectsConfiguration()
        {
            RecordingCondition condition = CreateAsset<RecordingCondition>();
            RecordingStep step = CreateAsset<RecordingStep>();
            GameFlowPhase phase = CreatePhase("Startup", GameFlowExecutionMode.Sequential, step);
            SetField(phase, "condition", condition);
            GameFlowPipelineConfig pipeline = CreatePipeline(phase);

            UnityEngine.Object.DestroyImmediate(condition);

            Assert.That(ReferenceEquals(phase.Condition, null), Is.False);
            Assert.That(phase.Condition == null, Is.True);
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(pipeline.Validate);
            Assert.That(exception.Message, Does.Contain("Startup").And.Contain("destroyed condition"));
            Assert.That(condition.ValidationCount, Is.Zero);
            Assert.That(step.ValidationCount, Is.Zero);
        }

        [Test]
        public void Validate_WhenScopeIsDestroyed_RejectsConfiguration()
        {
            RecordingScope scope = CreateAsset<RecordingScope>();
            RecordingStep step = CreateAsset<RecordingStep>();
            GameFlowPhase phase = CreatePhase("Startup", GameFlowExecutionMode.Sequential, step);
            SetField(phase, "scope", scope);
            GameFlowPipelineConfig pipeline = CreatePipeline(phase);

            UnityEngine.Object.DestroyImmediate(scope);

            Assert.That(ReferenceEquals(phase.Scope, null), Is.False);
            Assert.That(phase.Scope == null, Is.True);
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(pipeline.Validate);
            Assert.That(exception.Message, Does.Contain("Startup").And.Contain("destroyed scope"));
            Assert.That(scope.ValidationCount, Is.Zero);
            Assert.That(step.ValidationCount, Is.Zero);
        }

        [Test]
        public void Validate_WhenStepIsDestroyed_RejectsConfiguration()
        {
            RecordingStep step = CreateAsset<RecordingStep>();
            GameFlowPhase phase = CreatePhase("Startup", GameFlowExecutionMode.Sequential, step);
            GameFlowPipelineConfig pipeline = CreatePipeline(phase);

            UnityEngine.Object.DestroyImmediate(step);

            Assert.That(ReferenceEquals(phase.Steps[0], null), Is.False);
            Assert.That(phase.Steps[0] == null, Is.True);
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(pipeline.Validate);
            Assert.That(exception.Message, Does.Contain("Startup").And.Contain("index 0"));
            Assert.That(step.ValidationCount, Is.Zero);
        }

        [Test]
        public void Validate_WhenPipelineIsEmpty_RejectsConfiguration()
        {
            GameFlowPipelineConfig pipeline = CreateAsset<GameFlowPipelineConfig>();

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(pipeline.Validate);

            Assert.That(exception.Message, Does.Contain("at least one phase"));
        }

        [Test]
        public void Validate_WhenPipelineContainsNullPhase_ReportsIndex()
        {
            GameFlowPipelineConfig pipeline = CreatePipeline(
                new GameFlowPhase[] { null });

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(pipeline.Validate);

            Assert.That(exception.Message, Does.Contain("index 0"));
        }

        [Test]
        public void Validate_WhenPhaseIdentityIsInvalid_RejectsConfiguration()
        {
            RecordingStep step = CreateAsset<RecordingStep>();
            GameFlowPhase phase = CreatePhase(" ", GameFlowExecutionMode.Sequential, step);
            GameFlowPipelineConfig pipeline = CreatePipeline(phase);

            Assert.Throws<InvalidOperationException>(pipeline.Validate);

            SetField(phase, "name", "Startup");
            SetField(phase, "executionMode", (GameFlowExecutionMode)int.MaxValue);

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(pipeline.Validate);

            Assert.That(exception.Message, Does.Contain("unsupported"));
        }

        [Test]
        public void Validate_WhenPhaseStepsAreInvalid_RejectsConfiguration()
        {
            GameFlowPhase phase = CreatePhase("Startup", GameFlowExecutionMode.Sequential);
            GameFlowPipelineConfig pipeline = CreatePipeline(phase);

            Assert.Throws<InvalidOperationException>(pipeline.Validate);

            SetField<GameFlowPhase, GameFlowStep[]>(phase, "steps", null);
            Assert.Throws<InvalidOperationException>(pipeline.Validate);

            SetField(
                phase,
                "steps",
                new GameFlowStep[] { null });
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(pipeline.Validate);

            Assert.That(exception.Message, Does.Contain("index 0"));
        }

        [Test]
        public void Validate_WhenStepPolicyIsInvalid_RejectsConfiguration()
        {
            RecordingStep step = CreateAsset<RecordingStep>();
            GameFlowPhase phase = CreatePhase("Startup", GameFlowExecutionMode.Sequential, step);
            GameFlowPipelineConfig pipeline = CreatePipeline(phase);

            SetField(step, "failureMode", (GameFlowFailureMode)int.MaxValue);
            Assert.Throws<InvalidOperationException>(pipeline.Validate);

            SetField(step, "failureMode", GameFlowFailureMode.Abort);
            SetField(step, "maxRetryCount", -1);
            Assert.Throws<InvalidOperationException>(pipeline.Validate);

            SetField(step, "maxRetryCount", 0);
            AssertInvalidFloatPolicy(pipeline, step, "retryDelaySeconds");
            AssertInvalidFloatPolicy(pipeline, step, "timeoutSeconds");
            AssertInvalidFloatPolicy(pipeline, step, "progressWeight");

            SetField(step, "failureMode", GameFlowFailureMode.RetryThenAbort);
            Assert.Throws<InvalidOperationException>(pipeline.Validate);

            SetField(step, "maxRetryCount", 1);
            Assert.DoesNotThrow(pipeline.Validate);
        }

        [TestCase("retryDelaySeconds", "retry delay", 0f, true)]
        [TestCase("retryDelaySeconds", "retry delay", 0.001f, true)]
        [TestCase("retryDelaySeconds", "retry delay", float.Epsilon, false)]
        [TestCase("retryDelaySeconds", "retry delay", float.MaxValue, false)]
        [TestCase("timeoutSeconds", "timeout", 0f, true)]
        [TestCase("timeoutSeconds", "timeout", 0.001f, true)]
        [TestCase("timeoutSeconds", "timeout", float.Epsilon, false)]
        [TestCase("timeoutSeconds", "timeout", float.MaxValue, false)]
        public void Validate_WhenTimingIsAtBoundary_EnforcesRepresentableDuration(
            string fieldName,
            string timingName,
            float seconds,
            bool isValid)
        {
            RecordingStep step = CreateAsset<RecordingStep>();
            step.name = "Timing";
            GameFlowPhase phase = CreatePhase("Startup", GameFlowExecutionMode.Sequential, step);
            GameFlowPipelineConfig pipeline = CreatePipeline(phase);

            SetField(step, "failureMode", GameFlowFailureMode.RetryThenAbort);
            SetField(step, "maxRetryCount", 1);
            SetField(step, fieldName, seconds);

            if (isValid)
            {
                Assert.DoesNotThrow(pipeline.Validate);
                Assert.That(step.ValidationCount, Is.EqualTo(1));
            }
            else
            {
                InvalidOperationException exception = Assert.Throws<InvalidOperationException>(pipeline.Validate);
                Assert.That(exception.Message, Does.Contain("Timing").And.Contain(timingName).And.Contain("TimeSpan"));
                Assert.That(step.ValidationCount, Is.Zero);

                if (seconds == float.MaxValue)
                {
                    Assert.That(exception.InnerException, Is.TypeOf<OverflowException>());
                }
            }
        }

        [TestCase(GameFlowFailureMode.RetryThenAbort, int.MaxValue, false)]
        [TestCase(GameFlowFailureMode.RetryThenContinue, int.MaxValue, false)]
        [TestCase(GameFlowFailureMode.RetryThenAbort, int.MaxValue - 1, true)]
        [TestCase(GameFlowFailureMode.RetryThenContinue, int.MaxValue - 1, true)]
        [TestCase(GameFlowFailureMode.Abort, int.MaxValue, true)]
        [TestCase(GameFlowFailureMode.Continue, int.MaxValue, true)]
        public void Validate_WhenRetryCountIsAtBoundary_EnforcesAttemptRange(GameFlowFailureMode failureMode, int retryCount, bool isValid)
        {
            RecordingStep step = CreateAsset<RecordingStep>();
            GameFlowPhase phase = CreatePhase("Startup", GameFlowExecutionMode.Sequential, step);
            GameFlowPipelineConfig pipeline = CreatePipeline(phase);

            SetField(step, "failureMode", failureMode);
            SetField(step, "maxRetryCount", retryCount);

            if (isValid)
            {
                Assert.DoesNotThrow(pipeline.Validate);
                Assert.That(step.ValidationCount, Is.EqualTo(1));
            }
            else
            {
                InvalidOperationException exception = Assert.Throws<InvalidOperationException>(pipeline.Validate);
                Assert.That(exception.Message, Does.Contain("retry count exceeds the supported range"));
                Assert.That(step.ValidationCount, Is.Zero);
            }
        }

        [Test]
        public void Validate_WhenParallelPhaseRepeatsStep_RejectsConfiguration()
        {
            RecordingStep step = CreateAsset<RecordingStep>();
            GameFlowPhase phase = CreatePhase("Startup", GameFlowExecutionMode.Parallel, step, step);
            GameFlowPipelineConfig pipeline = CreatePipeline(phase);

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(pipeline.Validate);

            Assert.That(exception.Message, Does.Contain("more than once"));
        }

        [Test]
        public void Validate_WhenNestedValidatorFails_PropagatesFailure()
        {
            RecordingCondition condition = CreateAsset<RecordingCondition>();
            RecordingScope scope = CreateAsset<RecordingScope>();
            RecordingStep step = CreateAsset<RecordingStep>();
            GameFlowPhase phase = CreatePhase("Startup", GameFlowExecutionMode.Sequential, step);
            SetField(phase, "condition", condition);
            SetField(phase, "scope", scope);
            GameFlowPipelineConfig pipeline = CreatePipeline(phase);

            InvalidOperationException conditionFailure = new InvalidOperationException("condition failed");
            condition.ValidationFailure = conditionFailure;
            Assert.That(Assert.Throws<InvalidOperationException>(pipeline.Validate), Is.SameAs(conditionFailure));

            condition.ValidationFailure = null;
            InvalidOperationException scopeFailure = new InvalidOperationException("scope failed");
            scope.ValidationFailure = scopeFailure;
            Assert.That(Assert.Throws<InvalidOperationException>(pipeline.Validate), Is.SameAs(scopeFailure));

            scope.ValidationFailure = null;
            InvalidOperationException stepFailure = new InvalidOperationException("step failed");
            step.ValidationFailure = stepFailure;
            Assert.That(Assert.Throws<InvalidOperationException>(pipeline.Validate), Is.SameAs(stepFailure));
        }

        private static void AssertInvalidFloatPolicy(GameFlowPipelineConfig pipeline, RecordingStep step, string fieldName)
        {
            float[] invalidValues =
            {
                float.NaN,
                float.PositiveInfinity,
                float.NegativeInfinity,
                -0.01f
            };

            for (int index = 0; index < invalidValues.Length; index++)
            {
                SetField(step, fieldName, invalidValues[index]);
                Assert.Throws<InvalidOperationException>(pipeline.Validate);
            }

            SetField(step, fieldName, 0f);
        }

        private GameFlowPipelineConfig CreatePipeline(params GameFlowPhase[] phases)
        {
            GameFlowPipelineConfig pipeline = CreateAsset<GameFlowPipelineConfig>();
            SetField(pipeline, "phases", phases);
            return pipeline;
        }

        private static GameFlowPhase CreatePhase(string name, GameFlowExecutionMode executionMode, params GameFlowStep[] steps)
        {
            GameFlowPhase phase = new GameFlowPhase();
            SetField(phase, "name", name);
            SetField(phase, "executionMode", executionMode);
            SetField(phase, "steps", steps);
            return phase;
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
            Type targetType = target.GetType();
            FieldInfo field = null;

            while (targetType != null && field == null)
            {
                field = targetType.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                targetType = targetType.BaseType;
            }

            Assert.That(field, Is.Not.Null, $"Expected serialized field '{fieldName}'.");
            field.SetValue(target, value);
        }

        private sealed class RecordingCondition : GameFlowCondition
        {
            public int ValidationCount { get; private set; }

            public Exception ValidationFailure { get; set; }

            public override void Validate()
            {
                ValidationCount++;

                if (ValidationFailure != null)
                {
                    throw ValidationFailure;
                }
            }

            public override UniTask<bool> EvaluateAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                return UniTask.FromResult(true);
            }
        }

        private sealed class RecordingScope : GameFlowPhaseScope
        {
            public int ValidationCount { get; private set; }

            public Exception ValidationFailure { get; set; }

            public override void Validate()
            {
                ValidationCount++;

                if (ValidationFailure != null)
                {
                    throw ValidationFailure;
                }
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
            public int ValidationCount { get; private set; }

            public Exception ValidationFailure { get; set; }

            public override void Validate()
            {
                ValidationCount++;

                if (ValidationFailure != null)
                {
                    throw ValidationFailure;
                }
            }

            public override UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }
        }
    }
}
