using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.GameFlow.Tests
{
    [TestFixture]
    [Timeout(10000)]
    public sealed class GameFlowEditorAuthoringTests
    {
        private const string AuthoringUtilityTypeName = "UnityArchitect.GameFlow.Editor." + "GameFlowPipelineAuthoringUtility";

        private const string ValidationUtilityTypeName = "UnityArchitect.GameFlow.Editor." + "GameFlowPipelineValidationUtility";

        private const string AuthoringViewTypeName = "UnityArchitect.GameFlow.Editor." + "GameFlowPipelineAuthoringView";

        private const string StepAssetPath =
            "Assets/UnityArchitect/Foundation/GameFlow/Tests/Editor/" +
            "GameFlowEditorAuthoringStep.asset";

        private const string StepCopyAssetPath =
            "Assets/UnityArchitect/Foundation/GameFlow/Tests/Editor/" +
            "GameFlowEditorAuthoringStepCopy.asset";

        private readonly List<string> _temporaryAssetPaths = new List<string>();
        private GameFlowPipelineConfig _pipeline;
        private SerializedObject _pipelineObject;
        private UnityEditor.Editor _pipelineEditor;

        private static Assembly EditorAssembly => typeof(UnityArchitect.GameFlow.Editor.GameFlowPipelineConfigEditor).Assembly;

        [SetUp]
        public void SetUp()
        {
            Assert.That(
                AssetDatabase.LoadMainAssetAtPath(StepAssetPath),
                Is.Null,
                $"Reserved test asset already exists at '{StepAssetPath}'.");
            Assert.That(
                AssetDatabase.LoadMainAssetAtPath(StepCopyAssetPath),
                Is.Null,
                $"Reserved test asset already exists at '{StepCopyAssetPath}'.");

            _pipeline = ScriptableObject.CreateInstance<GameFlowPipelineConfig>();
            _pipelineObject = new SerializedObject(_pipeline);
        }

        [TearDown]
        public void TearDown()
        {
            if (_pipelineEditor != null)
            {
                UnityEngine.Object.DestroyImmediate(_pipelineEditor);
                _pipelineEditor = null;
            }

            if (_pipeline != null)
            {
                Undo.ClearUndo(_pipeline);
                _pipelineObject?.Dispose();
                if (!AssetDatabase.Contains(_pipeline))
                {
                    UnityEngine.Object.DestroyImmediate(_pipeline);
                }

                _pipeline = null;
                _pipelineObject = null;
            }

            for (int index = _temporaryAssetPaths.Count - 1; index >= 0; index--)
            {
                AssetDatabase.DeleteAsset(_temporaryAssetPaths[index]);
            }

            _temporaryAssetPaths.Clear();
            AssetDatabase.DeleteAsset(StepCopyAssetPath);
            AssetDatabase.DeleteAsset(StepAssetPath);
        }

        [Test]
        public void CustomInspector_WhenCreated_OwnsAndDisposesAuthoringView()
        {
            _pipelineEditor = UnityEditor.Editor.CreateEditor(_pipeline);

            Assert.That(_pipelineEditor, Is.TypeOf<UnityArchitect.GameFlow.Editor.GameFlowPipelineConfigEditor>());

            FieldInfo viewField = _pipelineEditor.GetType().GetField("_view", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo inspectorMethod =
                _pipelineEditor.GetType().GetMethod(nameof(UnityEditor.Editor.OnInspectorGUI), BindingFlags.Instance | BindingFlags.Public);
            MethodInfo disableMethod = _pipelineEditor.GetType().GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(viewField, Is.Not.Null);
            Assert.That(viewField.GetValue(_pipelineEditor), Is.Not.Null);
            Assert.That(inspectorMethod, Is.Not.Null);
            Assert.That(inspectorMethod.DeclaringType, Is.EqualTo(_pipelineEditor.GetType()));
            Assert.That(disableMethod, Is.Not.Null);

            disableMethod.Invoke(_pipelineEditor, null);

            Assert.That(viewField.GetValue(_pipelineEditor), Is.Null);
        }

        [Test]
        public void MutationPolicy_WhenPlayModeChanges_FailsClosed()
        {
            Type viewType = GetEditorType(AuthoringViewTypeName);
            MethodInfo method = viewType.GetMethod("IsAuthoringMutationAllowed", BindingFlags.Static | BindingFlags.NonPublic);

            Assert.That(method, Is.Not.Null);
            Assert.That(
                method.Invoke(null, new object[] { false }),
                Is.EqualTo(true));
            Assert.That(
                method.Invoke(null, new object[] { true }),
                Is.EqualTo(false));
        }

        [Test]
        public void StepInputValidation_WhenInputIsInvalid_ReportsActionableError()
        {
            DefaultAsset folder = GetTestFolder();
            object[] validArguments =
            {
                typeof(LoadSceneGameFlowStep),
                "GameFlowEditorAuthoringStep",
                folder,
                1f,
                null
            };
            object[] invalidArguments =
            {
                typeof(LoadSceneGameFlowStep),
                "GameFlowEditorAuthoringStep",
                folder,
                float.NaN,
                null
            };

            bool valid = (bool)InvokeStatic(AuthoringUtilityTypeName, "TryValidateStepAssetInput", validArguments);
            bool invalid = (bool)InvokeStatic(AuthoringUtilityTypeName, "TryValidateStepAssetInput", invalidArguments);

            Assert.That(valid, Is.True);
            Assert.That(validArguments[4], Is.Null);
            Assert.That(invalid, Is.False);
            StringAssert.Contains("finite and non-negative", (string)invalidArguments[4]);
        }

        [Test]
        public void CreateAndCloneStep_WhenPresetIsSelected_PreservesConfiguration()
        {
            GameFlowStep step = CreateStep("RequiredWithRetry", 2.5f);

            GameFlowStep clone = (GameFlowStep)InvokeStatic(AuthoringUtilityTypeName, "CloneStepAsset", step, GetTestFolder());

            Assert.That(AssetDatabase.GetAssetPath(step), Is.EqualTo(StepAssetPath));
            Assert.That(AssetDatabase.GetAssetPath(clone), Is.EqualTo(StepCopyAssetPath));
            AssertStepPolicy(step, GameFlowFailureMode.RetryThenAbort, 2, 1f, 2.5f);
            AssertStepPolicy(clone, GameFlowFailureMode.RetryThenAbort, 2, 1f, 2.5f);
        }

        [Test]
        public void PhaseAuthoring_WhenReorderedAndUndone_PreservesDeterministicState()
        {
            InvokeStatic(AuthoringUtilityTypeName, "AddPhase", _pipelineObject);

            Assert.That(_pipeline.Phases.Count, Is.EqualTo(1));
            Assert.That(_pipeline.Phases[0].Name, Is.EqualTo("New Phase"));

            Undo.PerformUndo();
            _pipelineObject.Update();

            Assert.That(_pipeline.Phases.Count, Is.EqualTo(0));

            InvokeStatic(AuthoringUtilityTypeName, "AddPhase", _pipelineObject);
            InvokeStatic(AuthoringUtilityTypeName, "AddPhase", _pipelineObject);

            Assert.That(_pipeline.Phases.Count, Is.EqualTo(2));
            Assert.That(_pipeline.Phases[1].Name, Is.EqualTo("New Phase 2"));

            InvokeStatic(AuthoringUtilityTypeName, "MovePhase", _pipelineObject, 1, 0);

            Assert.That(_pipeline.Phases[0].Name, Is.EqualTo("New Phase 2"));

            InvokeStatic(AuthoringUtilityTypeName, "RemovePhase", _pipelineObject, 1);

            Assert.That(_pipeline.Phases.Count, Is.EqualTo(1));
        }

        [Test]
        public void StepAuthoring_WhenMutated_PreservesOrderAndRejectsParallelReuse()
        {
            GameFlowStep step = CreateStep("Required", 1f);
            GameFlowStep clone = (GameFlowStep)InvokeStatic(AuthoringUtilityTypeName, "CloneStepAsset", step, GetTestFolder());
            InvokeStatic(AuthoringUtilityTypeName, "AddPhase", _pipelineObject);

            InvokeStatic(AuthoringUtilityTypeName, "InsertStep", _pipelineObject, 0, 0, step);
            InvokeStatic(AuthoringUtilityTypeName, "InsertStep", _pipelineObject, 0, 1, clone);
            InvokeStatic(AuthoringUtilityTypeName, "MoveStep", _pipelineObject, 0, 1, 0);

            Assert.That(_pipeline.Phases[0].Steps.Count, Is.EqualTo(2));
            Assert.That(_pipeline.Phases[0].Steps[0], Is.SameAs(clone));
            Assert.That(_pipeline.Phases[0].Steps[1], Is.SameAs(step));

            InvokeStatic(AuthoringUtilityTypeName, "ReplaceStep", _pipelineObject, 0, 0, step);
            InvokeStatic(AuthoringUtilityTypeName, "RemoveStep", _pipelineObject, 0, 1);

            Assert.That(_pipeline.Phases[0].Steps.Count, Is.EqualTo(1));
            Assert.That(_pipeline.Phases[0].Steps[0], Is.SameAs(step));

            SetExecutionMode(GameFlowExecutionMode.Parallel);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(
                () => InvokeStatic(AuthoringUtilityTypeName, "InsertStep", _pipelineObject, 0, 1, step));

            StringAssert.Contains("already contains step asset", exception.Message);
            Assert.That(_pipeline.Phases[0].Steps.Count, Is.EqualTo(1));
        }

        [Test]
        public void ValidationReport_WhenStepIsReused_IdentifiesEveryUsage()
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            InvokeStatic(AuthoringUtilityTypeName, "AddPhase", _pipelineObject);
            InvokeStatic(AuthoringUtilityTypeName, "AddPhase", _pipelineObject);
            InvokeStatic(AuthoringUtilityTypeName, "InsertStep", _pipelineObject, 0, 0, step);
            InvokeStatic(AuthoringUtilityTypeName, "InsertStep", _pipelineObject, 1, 0, step);

            object report = InvokeStatic(ValidationUtilityTypeName, "Analyze", _pipeline);
            PropertyInfo messagesProperty = report.GetType().GetProperty("Messages");
            PropertyInfo phaseCountProperty = report.GetType().GetProperty("PhaseCount");
            PropertyInfo stepCountProperty = report.GetType().GetProperty("StepCount");

            Assert.That(messagesProperty, Is.Not.Null);
            Assert.That(phaseCountProperty, Is.Not.Null);
            Assert.That(stepCountProperty, Is.Not.Null);
            Assert.That(phaseCountProperty.GetValue(report), Is.EqualTo(2));
            Assert.That(stepCountProperty.GetValue(report), Is.EqualTo(2));

            bool foundReuse = false;
            IEnumerable messages = (IEnumerable)messagesProperty.GetValue(report);
            foreach (object message in messages)
            {
                string text = (string)message.GetType().GetProperty("Message") ?.GetValue(message);
                if (text != null && text.Contains("is reused at"))
                {
                    foundReuse = true;
                    StringAssert.Contains("New Phase[0]", text);
                    StringAssert.Contains("New Phase 2[0]", text);
                }
            }

            Assert.That(foundReuse, Is.True);

            MethodInfo tryGetSnapshot = report.GetType().GetMethod("TryGetStepSnapshot", BindingFlags.Instance | BindingFlags.Public);
            Assert.That(tryGetSnapshot, Is.Not.Null);
            object[] snapshotArguments = { step, null };
            Assert.That(tryGetSnapshot.Invoke(report, snapshotArguments), Is.EqualTo(true));
            object snapshot = snapshotArguments[1];
            Assert.That(snapshot, Is.Not.Null);
            Assert.That(snapshot.GetType().GetProperty("UsageCount") ?.GetValue(snapshot), Is.EqualTo(2));
            Assert.That(snapshot.GetType().GetProperty("ProgressLabel") ?.GetValue(snapshot), Is.EqualTo("50%"));
            Assert.That(snapshot.GetType().GetProperty("FailureLabel") ?.GetValue(snapshot), Is.EqualTo("Optional"));
            Assert.That(snapshot.GetType().GetProperty("SummaryLabel") ?.GetValue(snapshot), Is.EqualTo("50% · Optional"));
        }

        [Test]
        public void ValidationReport_WhenStepHasNoTimeoutAndNoReason_Warns()
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            InvokeStatic(AuthoringUtilityTypeName, "AddPhase", _pipelineObject);
            InvokeStatic(AuthoringUtilityTypeName, "InsertStep", _pipelineObject, 0, 0, step);

            Assert.That(GetValidationTexts(), Has.Some.Contains("no untimed reason"));

            using SerializedObject stepObject = new SerializedObject(step);
            stepObject.FindProperty("untimedReason").intValue = (int)GameFlowUntimedReason.WaitsForPlayer;
            stepObject.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(GetValidationTexts(), Has.None.Contains("no untimed reason"));
        }

        [Test]
        public void ValidationReport_WhenTotalExceedsFloatRange_UsesDoublePrecision()
        {
            GameFlowStep step = CreateStep("Optional", float.MaxValue);
            AddStepForValidation(step, 0);
            AddStepForValidation(step, 1);

            object report = InvokeStatic(ValidationUtilityTypeName, "Analyze", _pipeline);
            double expectedTotal = (double)float.MaxValue * 2d;
            Assert.That(report.GetType().GetProperty("TotalProgressWeight").GetValue(report), Is.EqualTo(expectedTotal));
            Assert.That(report.GetType().GetProperty("StepCount").GetValue(report), Is.EqualTo(2));

            object[] snapshotArguments = { step, null };
            MethodInfo tryGetSnapshot = report.GetType().GetMethod("TryGetStepSnapshot");
            Assert.That(tryGetSnapshot.Invoke(report, snapshotArguments), Is.True);
            object snapshot = snapshotArguments[1];
            Assert.That(snapshot.GetType().GetProperty("ProgressLabel").GetValue(snapshot), Is.EqualTo("50%"));
            Assert.That(GetValidationTexts(), Has.None.Contains("Total progress weight overflowed"));
        }

        [Test]
        public void ValidationReport_WhenAllWeightsAreZero_Warns()
        {
            GameFlowStep step = CreateStep("Optional", 0f);
            AddStepForValidation(step, 0);

            Assert.That(GetValidationTexts(), Has.Some.Contains("Every step has zero progress weight"));
        }

        [Test]
        public void ValidationReport_WhenWeightIsInvalid_DoesNotReportAllZeroWeights()
        {
            GameFlowStep step = CreateStep("Optional", 0f);
            AddStepForValidation(step, 0);

            using (SerializedObject stepObject = new SerializedObject(step))
            {
                stepObject.FindProperty("progressWeight").floatValue = -1f;
                stepObject.ApplyModifiedPropertiesWithoutUndo();
            }

            System.Collections.Generic.List<string> texts = GetValidationTexts();
            Assert.That(texts, Has.Some.Contains("invalid progress weight"));
            Assert.That(texts, Has.None.Contains("Every step has zero progress weight"));
        }

        [TestCase(GameFlowFailureMode.Abort, false)]
        [TestCase(GameFlowFailureMode.Continue, false)]
        [TestCase(GameFlowFailureMode.RetryThenAbort, true)]
        [TestCase(GameFlowFailureMode.RetryThenContinue, true)]
        public void FailureSummary_WhenRetryCountIsConfigured_RespectsFailureMode(GameFlowFailureMode failureMode, bool expectsRetries)
        {
            GameFlowStep step = CreateStep("Optional", 1f);

            using (SerializedObject stepObject = new SerializedObject(step))
            {
                stepObject.FindProperty("failureMode").intValue = (int)failureMode;
                stepObject.FindProperty("maxRetryCount").intValue = 2;
                stepObject.ApplyModifiedPropertiesWithoutUndo();
            }

            string summary = (string)InvokeStatic(ValidationUtilityTypeName, "GetFailureSummary", step);

            Assert.That(summary, Does.StartWith(ObjectNames.NicifyVariableName(failureMode.ToString())));
            Assert.That(summary.Contains(" · 2 retries"), Is.EqualTo(expectsRetries));
        }

        [Test]
        public void FailureSummary_WhenFailureModeIsUnsupported_ReportsUnknownPolicy()
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            AddStepForValidation(step, 0);
            using (SerializedObject stepObject = new SerializedObject(step))
            {
                stepObject.FindProperty("failureMode").intValue = int.MaxValue;
                stepObject.ApplyModifiedPropertiesWithoutUndo();
                stepObject.Update();
                Assert.That(stepObject.FindProperty("failureMode").intValue, Is.EqualTo(int.MaxValue));
            }

            string summary = (string)InvokeStatic(ValidationUtilityTypeName, "GetFailureSummary", step);
            Assert.That(summary, Does.StartWith("Unknown"));
            Assert.That(GetValidationTexts(), Has.Some.Contains("unsupported failure mode"));
        }

        [Test]
        public void FailureSummary_WhenUntimedReasonIsUnsupported_ReportsInvalidReason()
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            AddStepForValidation(step, 0);
            using (SerializedObject stepObject = new SerializedObject(step))
            {
                stepObject.FindProperty("timeoutSeconds").floatValue = 0f;
                stepObject.FindProperty("untimedReason").intValue = int.MaxValue;
                stepObject.ApplyModifiedPropertiesWithoutUndo();
                stepObject.Update();
                Assert.That(stepObject.FindProperty("untimedReason").intValue, Is.EqualTo(int.MaxValue));
            }

            string summary = (string)InvokeStatic(ValidationUtilityTypeName, "GetFailureSummary", step);
            Assert.That(summary, Does.Contain("invalid untimed reason"));
            Assert.That(GetValidationTexts(), Has.Some.Contains("unsupported untimed reason"));
        }

        [TestCase(-1f)]
        [TestCase(float.NaN)]
        public void ValidationReport_WhenTimeoutIsInvalid_DoesNotReportUntimedWarning(float timeout)
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            AddStepForValidation(step, 0);
            using (SerializedObject stepObject = new SerializedObject(step))
            {
                stepObject.FindProperty("timeoutSeconds").floatValue = timeout;
                stepObject.FindProperty("untimedReason").intValue = (int)GameFlowUntimedReason.None;
                stepObject.ApplyModifiedPropertiesWithoutUndo();
                stepObject.Update();
                Assert.That(stepObject.FindProperty("timeoutSeconds").floatValue, Is.EqualTo(timeout));
            }

            List<string> texts = GetValidationTexts();
            Assert.That(texts, Has.Some.Contains("timeout must be finite and non-negative"));
            Assert.That(texts, Has.None.Contains("no untimed reason"));
            string summary = (string)InvokeStatic(ValidationUtilityTypeName, "GetFailureSummary", step);
            Assert.That(summary, Does.Contain("invalid timeout"));
        }

        [Test]
        public void ValidationReport_WhenConfigurationChanges_ReadsFreshValues()
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            AddStepForValidation(step, 0);
            object before = InvokeStatic(ValidationUtilityTypeName, "Analyze", _pipeline);
            Assert.That(before.GetType().GetProperty("TotalProgressWeight").GetValue(before), Is.EqualTo(1d));
            Assert.That(GetValidationTexts(), Has.Some.Contains("no untimed reason"));

            using (SerializedObject stepObject = new SerializedObject(step))
            {
                stepObject.FindProperty("progressWeight").floatValue = 3f;
                stepObject.FindProperty("failureMode").intValue = (int)GameFlowFailureMode.Abort;
                stepObject.FindProperty("timeoutSeconds").floatValue = 5f;
                stepObject.ApplyModifiedPropertiesWithoutUndo();
            }

            object after = InvokeStatic(ValidationUtilityTypeName, "Analyze", _pipeline);
            Assert.That(after.GetType().GetProperty("TotalProgressWeight").GetValue(after), Is.EqualTo(3d));
            Assert.That(before.GetType().GetProperty("TotalProgressWeight").GetValue(before), Is.EqualTo(1d));
            Assert.That(GetValidationTexts(), Has.None.Contains("no untimed reason"));
            Assert.That(InvokeStatic(ValidationUtilityTypeName, "GetProgressWeight", step), Is.EqualTo(3f));
            string summary = (string)InvokeStatic(ValidationUtilityTypeName, "GetFailureSummary", step);
            Assert.That(summary, Does.StartWith("Abort").And.Contain("5s"));
        }

        [TestCase("condition")]
        [TestCase("scope")]
        public void ValidationReport_WhenOptionalReferenceIsUnassigned_DoesNotReportMissing(string fieldName)
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            AddStepForValidation(step, 0);
            _pipelineObject.Update();
            SerializedProperty property = GetReferenceProperty(_pipelineObject, 0, fieldName);
            Assert.That(property.objectReferenceValue == null, Is.True);
            Assert.That(property.objectReferenceInstanceIDValue, Is.Zero);

            Assert.That(GetValidationTexts(), Has.None.Contains($"missing serialized {fieldName} reference"));
        }

        [TestCase("condition")]
        [TestCase("scope")]
        [TestCase("step")]
        public void ValidationReport_WhenSerializedReferenceIsMissing_ReportsLocation(string fieldName)
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            AddStepForValidation(step, 0);
            string missingPath = AssignReferenceForDeletion(fieldName, 0);
            SaveTemporaryPipeline();
            Assert.That(AssetDatabase.DeleteAsset(missingPath), Is.True);
            AssertMissingReference(0, fieldName);

            object report = InvokeStatic(ValidationUtilityTypeName, "Analyze", _pipeline);
            AssertReferenceError(report, 0, fieldName);
        }

        [Test]
        public void ValidationReport_WhenSeveralReferencesAreMissing_ReportsEveryLocation()
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            AddStepForValidation(step, 0);
            AddStepForValidation(step, 1);
            string conditionPath = AssignReferenceForDeletion("condition", 0);
            string scopePath = AssignReferenceForDeletion("scope", 0);
            string stepPath = AssignReferenceForDeletion("step", 1);
            SaveTemporaryPipeline();

            Assert.That(AssetDatabase.DeleteAsset(conditionPath), Is.True);
            Assert.That(AssetDatabase.DeleteAsset(scopePath), Is.True);
            Assert.That(AssetDatabase.DeleteAsset(stepPath), Is.True);
            AssertMissingReference(0, "condition");
            AssertMissingReference(0, "scope");
            AssertMissingReference(1, "step");

            object report = InvokeStatic(ValidationUtilityTypeName, "Analyze", _pipeline);
            AssertReferenceError(report, 0, "condition");
            AssertReferenceError(report, 0, "scope");
            AssertReferenceError(report, 1, "step");
        }

        [Test]
        public void ValidationReport_WhenReferenceIsMissing_DoesNotModifyPipeline()
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            AddStepForValidation(step, 0);
            string missingPath = AssignReferenceForDeletion("condition", 0);
            string pipelinePath = SaveTemporaryPipeline();
            Assert.That(AssetDatabase.DeleteAsset(missingPath), Is.True);
            int instanceId = AssertMissingReference(0, "condition");
            byte[] serializedBefore = File.ReadAllBytes(pipelinePath);
            int dirtyCountBefore = EditorUtility.GetDirtyCount(_pipeline);
            string nameBefore = _pipeline.Phases[0].Name;

            object report = InvokeStatic(ValidationUtilityTypeName, "Analyze", _pipeline);

            AssertReferenceError(report, 0, "condition");
            Assert.That(AssertMissingReference(0, "condition"), Is.EqualTo(instanceId));
            Assert.That(EditorUtility.GetDirtyCount(_pipeline), Is.EqualTo(dirtyCountBefore));
            Assert.That(File.ReadAllBytes(pipelinePath), Is.EqualTo(serializedBefore));
            Assert.That(_pipeline.Phases[0].Name, Is.EqualTo(nameBefore));
            Assert.That(_pipeline.Phases[0].Steps[0], Is.SameAs(step));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void RemoveStep_WhenAdjacentReferencesAreNull_RemovesExactlyOne(int index)
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            AddStepForValidation(step, 0);
            _pipelineObject.Update();
            SerializedProperty steps = _pipelineObject.FindProperty("phases").GetArrayElementAtIndex(0).FindPropertyRelative("steps");
            steps.arraySize = 3;
            steps.GetArrayElementAtIndex(0).objectReferenceValue = null;
            steps.GetArrayElementAtIndex(1).objectReferenceValue = null;
            steps.GetArrayElementAtIndex(2).objectReferenceValue = step;
            _pipelineObject.ApplyModifiedPropertiesWithoutUndo();

            InvokeStatic(AuthoringUtilityTypeName, "RemoveStep", _pipelineObject, 0, index);
            Assert.That(_pipeline.Phases[0].Steps.Count, Is.EqualTo(2));
            Assert.That(_pipeline.Phases[0].Steps[0], Is.Null);
            Assert.That(_pipeline.Phases[0].Steps[1], Is.SameAs(step));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InsertSteps_WhenParallelPlacementIsInvalid_LeavesPipelineUnchanged(bool duplicateIncoming)
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            GameFlowStep clone = (GameFlowStep)InvokeStatic(AuthoringUtilityTypeName, "CloneStepAsset", step, GetTestFolder());
            AddStepForValidation(step, 0);
            SetExecutionMode(GameFlowExecutionMode.Parallel);
            GameFlowStep[] incoming = duplicateIncoming ? new[] { clone, clone } : new[] { clone, step };

            Assert.Throws<InvalidOperationException>(() =>
                InvokeStatic(AuthoringUtilityTypeName, "InsertSteps", _pipelineObject, 0, 1, incoming));
            Assert.That(_pipeline.Phases[0].Steps.Count, Is.EqualTo(1));
            Assert.That(_pipeline.Phases[0].Steps[0], Is.SameAs(step));
        }

        [Test]
        public void InsertSteps_WhenSequentialReuseIsAllowed_PreservesOrder()
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            GameFlowStep clone = (GameFlowStep)InvokeStatic(AuthoringUtilityTypeName, "CloneStepAsset", step, GetTestFolder());
            AddStepForValidation(step, 0);
            InvokeStatic(AuthoringUtilityTypeName, "InsertSteps", _pipelineObject, 0, 0, new[] { clone, step });
            Assert.That(_pipeline.Phases[0].Steps, Is.EqualTo(new[] { clone, step, step }));
        }

        [TestCase(-1)]
        [TestCase(2)]
        public void InsertStep_WhenPositionIsInvalid_RejectsWithoutMutation(int index)
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            AddStepForValidation(step, 0);
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                InvokeStatic(AuthoringUtilityTypeName, "InsertStep", _pipelineObject, 0, index, step));
            Assert.That(_pipeline.Phases[0].Steps.Count, Is.EqualTo(1));
        }

        [Test]
        public void InsertStep_WhenAssetIsUnsaved_RejectsWithoutMutation()
        {
            GameFlowStep step = ScriptableObject.CreateInstance<LoadSceneGameFlowStep>();
            try
            {
                InvokeStatic(AuthoringUtilityTypeName, "AddPhase", _pipelineObject);
                Assert.Throws<InvalidOperationException>(() =>
                    InvokeStatic(AuthoringUtilityTypeName, "InsertStep", _pipelineObject, 0, 0, step));
                Assert.That(_pipeline.Phases[0].Steps, Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(step);
            }
        }

        [Test]
        public void ValidationReport_WhenMultiplePhasesAreInvalid_ReportsBothLocations()
        {
            InvokeStatic(AuthoringUtilityTypeName, "AddPhase", _pipelineObject);
            InvokeStatic(AuthoringUtilityTypeName, "AddPhase", _pipelineObject);
            List<string> messages = GetValidationTexts();
            Assert.That(messages, Has.Some.Contains("Phase [0]"));
            Assert.That(messages, Has.Some.Contains("Phase [1]"));
        }

        [TestCase(-1f)]
        [TestCase(float.NaN)]
        public void ValidationReport_WhenWeightIsInvalid_DoesNotDisplayPercentage(float weight)
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            AddStepForValidation(step, 0);
            using (SerializedObject serialized = new SerializedObject(step))
            {
                serialized.FindProperty("progressWeight").floatValue = weight;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            object report = InvokeStatic(ValidationUtilityTypeName, "Analyze", _pipeline);
            object[] arguments = { step, null };
            Assert.That(report.GetType().GetMethod("TryGetStepSnapshot").Invoke(report, arguments), Is.True);
            Assert.That(arguments[1].GetType().GetProperty("ProgressLabel").GetValue(arguments[1]), Is.EqualTo("Unavailable"));
        }

        [TestCase("Load Scene", "load", true)]
        [TestCase("Load Scene", "LOAD", true)]
        [TestCase("Load Scene", "other", false)]
        [TestCase(null, "load", false)]
        public void TimelineSearch_UsesOrdinalCaseInsensitiveMatching(string value, string search, bool expected)
        {
            Assert.That(InvokeStatic(AuthoringViewTypeName, "MatchesSearch", value, search), Is.EqualTo(expected));
        }

        [Test]
        public void AuthoringView_WhenDisposedRepeatedly_ReleasesInspectorOwnership()
        {
            _pipelineEditor = UnityEditor.Editor.CreateEditor(_pipeline);
            FieldInfo field = _pipelineEditor.GetType().GetField("_view", BindingFlags.Instance | BindingFlags.NonPublic);
            object view = field.GetValue(_pipelineEditor);
            MethodInfo dispose = view.GetType().GetMethod("Dispose");
            Assert.DoesNotThrow(() => dispose.Invoke(view, null));
            Assert.DoesNotThrow(() => dispose.Invoke(view, null));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AuthoringView_WhenDeferredSelectionChanges_RejectsStaleSnapshot(bool change)
        {
            InvokeStatic(AuthoringUtilityTypeName, "AddPhase", _pipelineObject);
            _pipelineEditor = UnityEditor.Editor.CreateEditor(_pipeline);
            object view = _pipelineEditor.GetType().GetField("_view", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(
                _pipelineEditor);
            MethodInfo capture = view.GetType().GetMethod("CaptureSelection", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo current = view.GetType().GetMethod("IsSelectionCurrent", BindingFlags.Instance | BindingFlags.NonPublic);
            object snapshot = capture.Invoke(view, null);
            if (change)
            {
                InvokeStatic(AuthoringUtilityTypeName, "AddPhase", _pipelineObject);
            }
            Assert.That(current.Invoke(view, new[] { snapshot }), Is.EqualTo(!change));
        }

        [Test]
        public void ValidationReport_WhenParallelReferenceRepeats_IdentifiesSecondOccurrence()
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            AddStepForValidation(step, 0);
            InvokeStatic(AuthoringUtilityTypeName, "InsertStep", _pipelineObject, 0, 1, step);
            SetExecutionMode(GameFlowExecutionMode.Parallel);
            object report = InvokeStatic(ValidationUtilityTypeName, "Analyze", _pipeline);
            MethodInfo hasError = report.GetType().GetMethod("HasErrorAt");
            Assert.That(hasError.Invoke(report, new object[] { 0, 1 }), Is.True);
        }

        [TestCase(-1)]
        [TestCase(int.MaxValue)]
        public void ValidationReport_WhenRetryCountIsInvalid_MarksOccurrence(int retryCount)
        {
            GameFlowStep step = CreateStep("RequiredWithRetry", 1f);
            AddStepForValidation(step, 0);
            using (SerializedObject serialized = new SerializedObject(step))
            {
                serialized.FindProperty("maxRetryCount").intValue = retryCount;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            object report = InvokeStatic(ValidationUtilityTypeName, "Analyze", _pipeline);
            Assert.That(report.GetType().GetMethod("HasErrorAt").Invoke(report, new object[] { 0, 0 }), Is.True);
        }

        [TestCase(null, true)]
        [TestCase("", true)]
        [TestCase("  ", true)]
        [TestCase("Load", false)]
        public void TimelineReorder_WhenSearchIsActive_RejectsReorder(string search, bool expected)
        {
            Assert.That(InvokeStatic(AuthoringViewTypeName, "CanReorder", search), Is.EqualTo(expected));
        }

        [Test]
        public void AuthoringView_WhenPipelineIsModifiedExternally_InvalidatesStructure()
        {
            InvokeStatic(AuthoringUtilityTypeName, "AddPhase", _pipelineObject);
            _pipelineEditor = UnityEditor.Editor.CreateEditor(_pipeline);
            object view = _pipelineEditor.GetType().GetField("_view", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(
                _pipelineEditor);
            MethodInfo callback = view.GetType().GetMethod("OnPostprocessModifications", BindingFlags.Instance | BindingFlags.NonPublic);
            UndoPropertyModification modification = new UndoPropertyModification
            {
                currentValue = new PropertyModification { target = _pipeline, propertyPath = "phases.Array.size" }
            };
            callback.Invoke(view, new object[] { new[] { modification } });
            Assert.That(
                view.GetType().GetField("_structureInvalidated", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view),
                Is.True);
        }

        private string AssignReferenceForDeletion(string fieldName, int phaseIndex)
        {
            ScriptableObject reference;
            switch (fieldName)
            {
                case "condition":
                    reference = ScriptableObject.CreateInstance<MissingReferenceCondition>();
                    break;
                case "scope":
                    reference = ScriptableObject.CreateInstance<MissingReferenceScope>();
                    break;
                case "step":
                    reference = ScriptableObject.CreateInstance<LoadSceneGameFlowStep>();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(fieldName));
            }

            string path = CreateTemporaryAsset(reference, fieldName);
            _pipelineObject.Update();
            SerializedProperty property = GetReferenceProperty(_pipelineObject, phaseIndex, fieldName);
            property.objectReferenceValue = reference;
            _pipelineObject.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(property.objectReferenceValue, Is.SameAs(reference));
            return path;
        }

        private string SaveTemporaryPipeline()
        {
            return CreateTemporaryAsset(_pipeline, "pipeline");
        }

        private string CreateTemporaryAsset(ScriptableObject asset, string label)
        {
            string folder = AssetDatabase.GetAssetPath(GetTestFolder());
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/GameFlowMissingReference_{label}.asset");
            AssetDatabase.CreateAsset(asset, path);
            _temporaryAssetPaths.Add(path);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            return path;
        }

        private int AssertMissingReference(int phaseIndex, string fieldName)
        {
            using (SerializedObject pipelineObject = new SerializedObject(_pipeline))
            {
                SerializedProperty property = GetReferenceProperty(pipelineObject, phaseIndex, fieldName);
                Assert.That(property.objectReferenceValue == null, Is.True, "The referenced asset must be absent.");
                Assert.That(
                    property.objectReferenceInstanceIDValue,
                    Is.Not.Zero,
                    "Unity must retain the missing reference identity for this regression.");
                return property.objectReferenceInstanceIDValue;
            }
        }

        private static SerializedProperty GetReferenceProperty(SerializedObject pipelineObject, int phaseIndex, string fieldName)
        {
            SerializedProperty phase = pipelineObject.FindProperty("phases").GetArrayElementAtIndex(phaseIndex);
            return fieldName == "step"
                ? phase.FindPropertyRelative("steps").GetArrayElementAtIndex(0)
                : phase.FindPropertyRelative(fieldName);
        }

        private void AssertReferenceError(object report, int phaseIndex, string fieldName)
        {
            string location = $"Phase '{_pipeline.Phases[phaseIndex].Name}' [{phaseIndex}]";
            if (fieldName == "step")
            {
                location += ", step [0]";
            }

            string expected = $"{location}: missing serialized {fieldName} reference.";
            IEnumerable messages = (IEnumerable)report.GetType().GetProperty("Messages").GetValue(report);
            foreach (object message in messages)
            {
                Type type = message.GetType();
                if ((string)type.GetProperty("Message").GetValue(message) == expected)
                {
                    Assert.That(type.GetProperty("Severity").GetValue(message).ToString(), Is.EqualTo("Error"));
                    return;
                }
            }

            Assert.Fail($"Expected validation error: {expected}");
        }

        private sealed class MissingReferenceCondition : GameFlowCondition
        {
            public override UniTask<bool> EvaluateAsync(GameFlowContext context, CancellationToken cancellationToken = default)
            {
                return UniTask.FromResult(true);
            }
        }

        private sealed class MissingReferenceScope : GameFlowPhaseScope
        {
            public override UniTask ExecuteAsync(
                Func<CancellationToken,
                UniTask> operation,
                GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                return operation(cancellationToken);
            }
        }

        private void AddStepForValidation(GameFlowStep step, int phaseIndex)
        {
            InvokeStatic(AuthoringUtilityTypeName, "AddPhase", _pipelineObject);
            InvokeStatic(AuthoringUtilityTypeName, "InsertStep", _pipelineObject, phaseIndex, 0, step);
        }

        private System.Collections.Generic.List<string> GetValidationTexts()
        {
            object report = InvokeStatic(ValidationUtilityTypeName, "Analyze", _pipeline);
            System.Collections.Generic.List<string> texts = new System.Collections.Generic.List<string>();
            IEnumerable messages = (IEnumerable)report.GetType().GetProperty("Messages").GetValue(report);

            foreach (object message in messages)
            {
                texts.Add((string)message.GetType().GetProperty("Message") ?.GetValue(message));
            }

            return texts;
        }

        private static Type GetEditorType(string typeName)
        {
            Type type = EditorAssembly.GetType(typeName, true);
            Assert.That(type, Is.Not.Null);
            return type;
        }

        private static object InvokeStatic(string typeName, string methodName, params object[] arguments)
        {
            Type type = GetEditorType(typeName);
            MethodInfo method = null;
            MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

            for (int index = 0; index < methods.Length; index++)
            {
                if (methods[index].Name == methodName && methods[index].GetParameters().Length == arguments.Length)
                {
                    method = methods[index];
                    break;
                }
            }

            Assert.That(method, Is.Not.Null);

            try
            {
                return method.Invoke(null, arguments);
            }
            catch (TargetInvocationException exception)
                when (exception.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
                throw;
            }
        }

        private static DefaultAsset GetTestFolder()
        {
            const string folderPath = "Assets/UnityArchitect/Foundation/GameFlow/Tests/Editor";
            DefaultAsset folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(folderPath);

            Assert.That(folder, Is.Not.Null);
            return folder;
        }

        private static GameFlowStep CreateStep(string presetName, float progressWeight)
        {
            Type presetType = GetEditorType("UnityArchitect.GameFlow.Editor." + "GameFlowFailurePreset");
            object preset = Enum.Parse(presetType, presetName);

            return (GameFlowStep)InvokeStatic(
                AuthoringUtilityTypeName,
                "CreateStepAsset",
                typeof(LoadSceneGameFlowStep),
                "GameFlowEditorAuthoringStep",
                GetTestFolder(),
                preset,
                progressWeight);
        }

        private static void AssertStepPolicy(
            GameFlowStep step,
            GameFlowFailureMode expectedMode,
            int expectedRetryCount,
            float expectedRetryDelay,
            float expectedWeight)
        {
            using SerializedObject serialized = new SerializedObject(step);

            Assert.That(serialized.FindProperty("failureMode").intValue, Is.EqualTo((int)expectedMode));
            Assert.That(serialized.FindProperty("maxRetryCount").intValue, Is.EqualTo(expectedRetryCount));
            Assert.That(serialized.FindProperty("retryDelaySeconds").floatValue, Is.EqualTo(expectedRetryDelay));
            Assert.That(serialized.FindProperty("progressWeight").floatValue, Is.EqualTo(expectedWeight));
        }

        private void SetExecutionMode(GameFlowExecutionMode executionMode)
        {
            _pipelineObject.Update();
            SerializedProperty phases = _pipelineObject.FindProperty("phases");
            SerializedProperty phase = phases.GetArrayElementAtIndex(0);
            phase.FindPropertyRelative("executionMode").intValue = (int)executionMode;
            _pipelineObject.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
