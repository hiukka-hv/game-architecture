using System;
using System.Collections;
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
        private const string AuthoringUtilityTypeName =
            "UnityArchitect.GameFlow.Editor." +
            "GameFlowPipelineAuthoringUtility";

        private const string ValidationUtilityTypeName =
            "UnityArchitect.GameFlow.Editor." +
            "GameFlowPipelineValidationUtility";

        private const string AuthoringViewTypeName =
            "UnityArchitect.GameFlow.Editor." +
            "GameFlowPipelineAuthoringView";

        private const string StepAssetPath =
            "Assets/UnityArchitect/Foundation/GameFlow/Tests/Editor/" +
            "GameFlowEditorAuthoringStep.asset";

        private const string StepCopyAssetPath =
            "Assets/UnityArchitect/Foundation/GameFlow/Tests/Editor/" +
            "GameFlowEditorAuthoringStepCopy.asset";

        private GameFlowPipelineConfig _pipeline;
        private SerializedObject _pipelineObject;
        private UnityEditor.Editor _pipelineEditor;

        private static Assembly EditorAssembly =>
            typeof(UnityArchitect.GameFlow.Editor
                .GameFlowPipelineConfigEditor).Assembly;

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

            _pipeline =
                ScriptableObject.CreateInstance<GameFlowPipelineConfig>();
            _pipelineObject =
                new SerializedObject(_pipeline);
        }

        [TearDown]
        public void TearDown()
        {
            if (_pipelineEditor != null)
            {
                UnityEngine.Object.DestroyImmediate(
                    _pipelineEditor);
                _pipelineEditor = null;
            }

            if (_pipeline != null)
            {
                Undo.ClearUndo(_pipeline);
                UnityEngine.Object.DestroyImmediate(_pipeline);
                _pipeline = null;
                _pipelineObject = null;
            }

            AssetDatabase.DeleteAsset(StepCopyAssetPath);
            AssetDatabase.DeleteAsset(StepAssetPath);
        }

        [Test]
        public void CustomInspector_WhenCreated_OwnsAndDisposesAuthoringView()
        {
            _pipelineEditor =
                UnityEditor.Editor.CreateEditor(_pipeline);

            Assert.That(
                _pipelineEditor,
                Is.TypeOf<UnityArchitect.GameFlow.Editor
                    .GameFlowPipelineConfigEditor>());

            FieldInfo viewField =
                _pipelineEditor.GetType().GetField(
                    "_view",
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);
            MethodInfo inspectorMethod =
                _pipelineEditor.GetType().GetMethod(
                    nameof(UnityEditor.Editor.OnInspectorGUI),
                    BindingFlags.Instance |
                    BindingFlags.Public);
            MethodInfo disableMethod =
                _pipelineEditor.GetType().GetMethod(
                    "OnDisable",
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);

            Assert.That(viewField, Is.Not.Null);
            Assert.That(viewField.GetValue(_pipelineEditor), Is.Not.Null);
            Assert.That(inspectorMethod, Is.Not.Null);
            Assert.That(
                inspectorMethod.DeclaringType,
                Is.EqualTo(_pipelineEditor.GetType()));
            Assert.That(disableMethod, Is.Not.Null);

            disableMethod.Invoke(_pipelineEditor, null);

            Assert.That(viewField.GetValue(_pipelineEditor), Is.Null);
        }

        [Test]
        public void MutationPolicy_WhenPlayModeChanges_FailsClosed()
        {
            Type viewType =
                GetEditorType(AuthoringViewTypeName);
            MethodInfo method =
                viewType.GetMethod(
                    "IsAuthoringMutationAllowed",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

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

            bool valid =
                (bool)InvokeStatic(
                    AuthoringUtilityTypeName,
                    "TryValidateStepAssetInput",
                    validArguments);
            bool invalid =
                (bool)InvokeStatic(
                    AuthoringUtilityTypeName,
                    "TryValidateStepAssetInput",
                    invalidArguments);

            Assert.That(valid, Is.True);
            Assert.That(validArguments[4], Is.Null);
            Assert.That(invalid, Is.False);
            StringAssert.Contains(
                "finite and non-negative",
                (string)invalidArguments[4]);
        }

        [Test]
        public void CreateAndCloneStep_WhenPresetIsSelected_PreservesConfiguration()
        {
            GameFlowStep step = CreateStep(
                "RequiredWithRetry",
                2.5f);

            GameFlowStep clone =
                (GameFlowStep)InvokeStatic(
                    AuthoringUtilityTypeName,
                    "CloneStepAsset",
                    step,
                    GetTestFolder());

            Assert.That(
                AssetDatabase.GetAssetPath(step),
                Is.EqualTo(StepAssetPath));
            Assert.That(
                AssetDatabase.GetAssetPath(clone),
                Is.EqualTo(StepCopyAssetPath));
            AssertStepPolicy(
                step,
                GameFlowFailureMode.RetryThenAbort,
                2,
                1f,
                2.5f);
            AssertStepPolicy(
                clone,
                GameFlowFailureMode.RetryThenAbort,
                2,
                1f,
                2.5f);
        }

        [Test]
        public void PhaseAuthoring_WhenReorderedAndUndone_PreservesDeterministicState()
        {
            InvokeStatic(
                AuthoringUtilityTypeName,
                "AddPhase",
                _pipelineObject);

            Assert.That(_pipeline.Phases.Count, Is.EqualTo(1));
            Assert.That(
                _pipeline.Phases[0].Name,
                Is.EqualTo("New Phase"));

            Undo.PerformUndo();
            _pipelineObject.Update();

            Assert.That(_pipeline.Phases.Count, Is.EqualTo(0));

            InvokeStatic(
                AuthoringUtilityTypeName,
                "AddPhase",
                _pipelineObject);
            InvokeStatic(
                AuthoringUtilityTypeName,
                "AddPhase",
                _pipelineObject);

            Assert.That(_pipeline.Phases.Count, Is.EqualTo(2));
            Assert.That(
                _pipeline.Phases[1].Name,
                Is.EqualTo("New Phase 2"));

            InvokeStatic(
                AuthoringUtilityTypeName,
                "MovePhase",
                _pipelineObject,
                1,
                0);

            Assert.That(
                _pipeline.Phases[0].Name,
                Is.EqualTo("New Phase 2"));

            InvokeStatic(
                AuthoringUtilityTypeName,
                "RemovePhase",
                _pipelineObject,
                1);

            Assert.That(_pipeline.Phases.Count, Is.EqualTo(1));
        }

        [Test]
        public void StepAuthoring_WhenMutated_PreservesOrderAndRejectsParallelReuse()
        {
            GameFlowStep step = CreateStep("Required", 1f);
            GameFlowStep clone =
                (GameFlowStep)InvokeStatic(
                    AuthoringUtilityTypeName,
                    "CloneStepAsset",
                    step,
                    GetTestFolder());
            InvokeStatic(
                AuthoringUtilityTypeName,
                "AddPhase",
                _pipelineObject);

            InvokeStatic(
                AuthoringUtilityTypeName,
                "InsertStep",
                _pipelineObject,
                0,
                0,
                step);
            InvokeStatic(
                AuthoringUtilityTypeName,
                "InsertStep",
                _pipelineObject,
                0,
                1,
                clone);
            InvokeStatic(
                AuthoringUtilityTypeName,
                "MoveStep",
                _pipelineObject,
                0,
                1,
                0);

            Assert.That(_pipeline.Phases[0].Steps.Count, Is.EqualTo(2));
            Assert.That(_pipeline.Phases[0].Steps[0], Is.SameAs(clone));
            Assert.That(_pipeline.Phases[0].Steps[1], Is.SameAs(step));

            InvokeStatic(
                AuthoringUtilityTypeName,
                "ReplaceStep",
                _pipelineObject,
                0,
                0,
                step);
            InvokeStatic(
                AuthoringUtilityTypeName,
                "RemoveStep",
                _pipelineObject,
                0,
                1);

            Assert.That(_pipeline.Phases[0].Steps.Count, Is.EqualTo(1));
            Assert.That(_pipeline.Phases[0].Steps[0], Is.SameAs(step));

            SetExecutionMode(GameFlowExecutionMode.Parallel);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(
                () =>
                    InvokeStatic(
                        AuthoringUtilityTypeName,
                        "InsertStep",
                        _pipelineObject,
                        0,
                        1,
                        step));

            StringAssert.Contains(
                "already contains step asset",
                exception.Message);
            Assert.That(_pipeline.Phases[0].Steps.Count, Is.EqualTo(1));
        }

        [Test]
        public void ValidationReport_WhenStepIsReused_IdentifiesEveryUsage()
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            InvokeStatic(
                AuthoringUtilityTypeName,
                "AddPhase",
                _pipelineObject);
            InvokeStatic(
                AuthoringUtilityTypeName,
                "AddPhase",
                _pipelineObject);
            InvokeStatic(
                AuthoringUtilityTypeName,
                "InsertStep",
                _pipelineObject,
                0,
                0,
                step);
            InvokeStatic(
                AuthoringUtilityTypeName,
                "InsertStep",
                _pipelineObject,
                1,
                0,
                step);

            object report =
                InvokeStatic(
                    ValidationUtilityTypeName,
                    "Analyze",
                    _pipeline);
            PropertyInfo messagesProperty =
                report.GetType().GetProperty("Messages");
            PropertyInfo phaseCountProperty =
                report.GetType().GetProperty("PhaseCount");
            PropertyInfo stepCountProperty =
                report.GetType().GetProperty("StepCount");

            Assert.That(messagesProperty, Is.Not.Null);
            Assert.That(phaseCountProperty, Is.Not.Null);
            Assert.That(stepCountProperty, Is.Not.Null);
            Assert.That(
                phaseCountProperty.GetValue(report),
                Is.EqualTo(2));
            Assert.That(
                stepCountProperty.GetValue(report),
                Is.EqualTo(2));

            bool foundReuse = false;
            IEnumerable messages =
                (IEnumerable)messagesProperty.GetValue(report);
            foreach (object message in messages)
            {
                string text =
                    (string)message.GetType()
                        .GetProperty("Message")
                        ?.GetValue(message);
                if (text != null &&
                    text.Contains("is reused at"))
                {
                    foundReuse = true;
                    StringAssert.Contains("New Phase[0]", text);
                    StringAssert.Contains("New Phase 2[0]", text);
                }
            }

            Assert.That(foundReuse, Is.True);

            MethodInfo tryGetSnapshot = report.GetType().GetMethod(
                "TryGetStepSnapshot",
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(tryGetSnapshot, Is.Not.Null);
            object[] snapshotArguments = { step, null };
            Assert.That(
                tryGetSnapshot.Invoke(report, snapshotArguments),
                Is.EqualTo(true));
            object snapshot = snapshotArguments[1];
            Assert.That(snapshot, Is.Not.Null);
            Assert.That(
                snapshot.GetType().GetProperty("UsageCount")
                    ?.GetValue(snapshot),
                Is.EqualTo(2));
            Assert.That(
                snapshot.GetType().GetProperty("ProgressLabel")
                    ?.GetValue(snapshot),
                Is.EqualTo("50%"));
            Assert.That(
                snapshot.GetType().GetProperty("FailureLabel")
                    ?.GetValue(snapshot),
                Is.EqualTo("Optional"));
            Assert.That(
                snapshot.GetType().GetProperty("SummaryLabel")
                    ?.GetValue(snapshot),
                Is.EqualTo("50% · Optional"));
        }

        [Test]
        public void ValidationReport_WhenStepHasNoTimeoutAndNoReason_Warns()
        {
            GameFlowStep step = CreateStep("Optional", 1f);
            InvokeStatic(
                AuthoringUtilityTypeName,
                "AddPhase",
                _pipelineObject);
            InvokeStatic(
                AuthoringUtilityTypeName,
                "InsertStep",
                _pipelineObject,
                0,
                0,
                step);

            Assert.That(
                GetValidationTexts(),
                Has.Some.Contains("no untimed reason"));

            SerializedObject stepObject = new SerializedObject(step);
            stepObject.FindProperty("untimedReason").enumValueIndex =
                (int)GameFlowUntimedReason.WaitsForPlayer;
            stepObject.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(
                GetValidationTexts(),
                Has.None.Contains("no untimed reason"));
        }

        private System.Collections.Generic.List<string> GetValidationTexts()
        {
            object report =
                InvokeStatic(
                    ValidationUtilityTypeName,
                    "Analyze",
                    _pipeline);
            System.Collections.Generic.List<string> texts =
                new System.Collections.Generic.List<string>();
            IEnumerable messages =
                (IEnumerable)report.GetType()
                    .GetProperty("Messages")
                    .GetValue(report);

            foreach (object message in messages)
            {
                texts.Add(
                    (string)message.GetType()
                        .GetProperty("Message")
                        ?.GetValue(message));
            }

            return texts;
        }

        private static Type GetEditorType(string typeName)
        {
            Type type = EditorAssembly.GetType(typeName, true);
            Assert.That(type, Is.Not.Null);
            return type;
        }

        private static object InvokeStatic(
            string typeName,
            string methodName,
            params object[] arguments)
        {
            Type type = GetEditorType(typeName);
            MethodInfo method = null;
            MethodInfo[] methods =
                type.GetMethods(
                    BindingFlags.Static |
                    BindingFlags.Public |
                    BindingFlags.NonPublic);

            for (int index = 0; index < methods.Length; index++)
            {
                if (methods[index].Name == methodName &&
                    methods[index].GetParameters().Length ==
                    arguments.Length)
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
                ExceptionDispatchInfo.Capture(
                    exception.InnerException).Throw();
                throw;
            }
        }

        private static DefaultAsset GetTestFolder()
        {
            const string folderPath =
                "Assets/UnityArchitect/Foundation/GameFlow/Tests/Editor";
            DefaultAsset folder =
                AssetDatabase.LoadAssetAtPath<DefaultAsset>(
                    folderPath);

            Assert.That(folder, Is.Not.Null);
            return folder;
        }

        private static GameFlowStep CreateStep(
            string presetName,
            float progressWeight)
        {
            Type presetType =
                GetEditorType(
                    "UnityArchitect.GameFlow.Editor." +
                    "GameFlowFailurePreset");
            object preset =
                Enum.Parse(presetType, presetName);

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
            SerializedObject serialized =
                new SerializedObject(step);

            Assert.That(
                serialized.FindProperty("failureMode").enumValueIndex,
                Is.EqualTo((int)expectedMode));
            Assert.That(
                serialized.FindProperty("maxRetryCount").intValue,
                Is.EqualTo(expectedRetryCount));
            Assert.That(
                serialized.FindProperty("retryDelaySeconds").floatValue,
                Is.EqualTo(expectedRetryDelay));
            Assert.That(
                serialized.FindProperty("progressWeight").floatValue,
                Is.EqualTo(expectedWeight));
        }

        private void SetExecutionMode(GameFlowExecutionMode executionMode)
        {
            _pipelineObject.Update();
            SerializedProperty phases =
                _pipelineObject.FindProperty("phases");
            SerializedProperty phase =
                phases.GetArrayElementAtIndex(0);
            phase.FindPropertyRelative("executionMode")
                .enumValueIndex =
                (int)executionMode;
            _pipelineObject.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
