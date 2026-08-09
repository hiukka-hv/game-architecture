using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.GameFlow.Editor
{
    internal enum GameFlowFailurePreset
    {
        Required = 0,
        RequiredWithRetry = 1,
        Optional = 2,
        OptionalWithRetry = 3
    }

    internal static class GameFlowPipelineAuthoringUtility
    {
        public static bool TryValidateStepAssetInput(
            Type stepType,
            string assetName,
            DefaultAsset folder,
            float progressWeight,
            out string error)
        {
            try
            {
                ValidateStepType(stepType);
                ValidateAssetName(assetName);
                GetFolderPath(folder);

                if (float.IsNaN(progressWeight) ||
                    float.IsInfinity(progressWeight) ||
                    progressWeight < 0f)
                {
                    throw new InvalidOperationException(
                        "Progress weight must be finite and non-negative.");
                }

                error = null;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        public static IReadOnlyList<Type> FindStepTypes()
        {
            List<Type> types =
                new List<Type>();

            TypeCache.TypeCollection discovered =
                TypeCache.GetTypesDerivedFrom<GameFlowStep>();

            for (int index = 0;
                 index < discovered.Count;
                 index++)
            {
                Type type = discovered[index];
                if (type == null ||
                    type.IsAbstract ||
                    type.IsGenericTypeDefinition ||
                    !typeof(ScriptableObject)
                        .IsAssignableFrom(type))
                {
                    continue;
                }

                types.Add(type);
            }

            types.Sort(
                (left, right) =>
                    string.Compare(
                        GetStepTypeDisplayName(left),
                        GetStepTypeDisplayName(right),
                        StringComparison.Ordinal));

            return types;
        }

        public static string GetStepTypeDisplayName(
            Type type)
        {
            if (type == null)
            {
                return "Missing Type";
            }

            CreateAssetMenuAttribute menu =
                (CreateAssetMenuAttribute)
                Attribute.GetCustomAttribute(
                    type,
                    typeof(CreateAssetMenuAttribute));

            if (menu != null &&
                !string.IsNullOrWhiteSpace(menu.menuName))
            {
                const string prefix =
                    "Unity Architect/Game Flow/Steps/";

                return menu.menuName.StartsWith(
                        prefix,
                        StringComparison.Ordinal)
                    ? menu.menuName.Substring(prefix.Length)
                    : menu.menuName;
            }

            return ObjectNames.NicifyVariableName(
                type.Name);
        }

        public static string GetDefaultStepName(
            Type type)
        {
            if (type == null)
            {
                return "NewStep";
            }

            string name = type.Name;
            const string gameFlowSuffix =
                "GameFlowStep";
            const string stepSuffix =
                "Step";

            if (name.EndsWith(
                    gameFlowSuffix,
                    StringComparison.Ordinal))
            {
                name =
                    name.Substring(
                        0,
                        name.Length -
                        gameFlowSuffix.Length);
            }

            if (!name.EndsWith(
                    stepSuffix,
                    StringComparison.Ordinal))
            {
                name += stepSuffix;
            }

            return name;
        }

        public static GameFlowStep CreateStepAsset(
            Type stepType,
            string assetName,
            DefaultAsset folder,
            GameFlowFailurePreset preset,
            float progressWeight)
        {
            if (!TryValidateStepAssetInput(
                    stepType,
                    assetName,
                    folder,
                    progressWeight,
                    out string validationError))
            {
                throw new InvalidOperationException(
                    validationError);
            }

            string folderPath =
                GetFolderPath(folder);
            string assetPath =
                AssetDatabase.GenerateUniqueAssetPath(
                    $"{folderPath}/{assetName}.asset");

            GameFlowStep step =
                (GameFlowStep)
                ScriptableObject.CreateInstance(
                    stepType);
            step.name =
                Path.GetFileNameWithoutExtension(
                    assetPath);

            ApplyPreset(
                step,
                preset,
                progressWeight);

            AssetDatabase.CreateAsset(
                step,
                assetPath);
            Undo.RegisterCreatedObjectUndo(
                step,
                "Create Game Flow Step");
            AssetDatabase.SaveAssets();

            return step;
        }

        public static GameFlowStep CloneStepAsset(
            GameFlowStep source,
            DefaultAsset fallbackFolder)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            string sourcePath =
                AssetDatabase.GetAssetPath(source);
            string folderPath =
                string.IsNullOrEmpty(sourcePath)
                    ? GetFolderPath(fallbackFolder)
                    : Path.GetDirectoryName(sourcePath)
                        ?.Replace('\\', '/');

            if (string.IsNullOrEmpty(folderPath) ||
                !AssetDatabase.IsValidFolder(folderPath))
            {
                folderPath =
                    GetFolderPath(fallbackFolder);
            }

            string assetPath =
                AssetDatabase.GenerateUniqueAssetPath(
                    $"{folderPath}/{source.name}Copy.asset");

            GameFlowStep clone =
                (GameFlowStep)
                ScriptableObject.CreateInstance(
                    source.GetType());
            EditorUtility.CopySerialized(
                source,
                clone);
            clone.name =
                Path.GetFileNameWithoutExtension(
                    assetPath);

            AssetDatabase.CreateAsset(
                clone,
                assetPath);
            Undo.RegisterCreatedObjectUndo(
                clone,
                "Clone Game Flow Step");
            AssetDatabase.SaveAssets();

            return clone;
        }

        public static void InsertStep(
            SerializedObject pipelineObject,
            int phaseIndex,
            int insertIndex,
            GameFlowStep step)
        {
            if (pipelineObject == null)
            {
                throw new ArgumentNullException(
                    nameof(pipelineObject));
            }

            if (step == null)
            {
                throw new ArgumentNullException(nameof(step));
            }

            SerializedProperty phases =
                GetPhases(pipelineObject);
            SerializedProperty phase =
                GetArrayElement(
                    phases,
                    phaseIndex,
                    "phase");
            SerializedProperty steps =
                phase.FindPropertyRelative("steps");

            ValidateParallelPlacement(
                phase,
                steps,
                step,
                -1);

            int clampedIndex =
                Mathf.Clamp(
                    insertIndex,
                    0,
                    steps.arraySize);

            Undo.RecordObject(
                pipelineObject.targetObject,
                "Insert Game Flow Step");

            int lastIndex = steps.arraySize;
            steps.arraySize++;
            steps.GetArrayElementAtIndex(lastIndex)
                .objectReferenceValue = step;
            if (clampedIndex != lastIndex)
            {
                steps.MoveArrayElement(
                    lastIndex,
                    clampedIndex);
            }

            pipelineObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(
                pipelineObject.targetObject);
        }

        public static void ReplaceStep(
            SerializedObject pipelineObject,
            int phaseIndex,
            int stepIndex,
            GameFlowStep step)
        {
            if (step == null)
            {
                throw new ArgumentNullException(nameof(step));
            }

            SerializedProperty phases =
                GetPhases(pipelineObject);
            SerializedProperty phase =
                GetArrayElement(
                    phases,
                    phaseIndex,
                    "phase");
            SerializedProperty steps =
                phase.FindPropertyRelative("steps");
            SerializedProperty current =
                GetArrayElement(
                    steps,
                    stepIndex,
                    "step");

            ValidateParallelPlacement(
                phase,
                steps,
                step,
                stepIndex);

            Undo.RecordObject(
                pipelineObject.targetObject,
                "Replace Game Flow Step");
            current.objectReferenceValue =
                step;
            pipelineObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(
                pipelineObject.targetObject);
        }

        public static void RemoveStep(
            SerializedObject pipelineObject,
            int phaseIndex,
            int stepIndex)
        {
            SerializedProperty steps =
                GetSteps(
                    pipelineObject,
                    phaseIndex);
            GetArrayElement(
                steps,
                stepIndex,
                "step");

            Undo.RecordObject(
                pipelineObject.targetObject,
                "Remove Game Flow Step");

            steps.DeleteArrayElementAtIndex(
                stepIndex);
            if (stepIndex < steps.arraySize &&
                steps.GetArrayElementAtIndex(stepIndex)
                    .objectReferenceValue == null)
            {
                steps.DeleteArrayElementAtIndex(
                    stepIndex);
            }

            pipelineObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(
                pipelineObject.targetObject);
        }

        public static void MoveStep(
            SerializedObject pipelineObject,
            int phaseIndex,
            int fromIndex,
            int toIndex)
        {
            SerializedProperty steps =
                GetSteps(
                    pipelineObject,
                    phaseIndex);
            GetArrayElement(
                steps,
                fromIndex,
                "step");
            GetArrayElement(
                steps,
                toIndex,
                "step");

            Undo.RecordObject(
                pipelineObject.targetObject,
                "Move Game Flow Step");
            steps.MoveArrayElement(
                fromIndex,
                toIndex);
            pipelineObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(
                pipelineObject.targetObject);
        }

        public static void AddPhase(
            SerializedObject pipelineObject)
        {
            SerializedProperty phases =
                GetPhases(pipelineObject);

            Undo.RecordObject(
                pipelineObject.targetObject,
                "Add Game Flow Phase");

            int index = phases.arraySize;
            phases.arraySize++;

            SerializedProperty phase =
                phases.GetArrayElementAtIndex(index);
            phase.FindPropertyRelative("name").stringValue =
                GetUniquePhaseName(
                    phases,
                    index);
            phase.FindPropertyRelative("executionMode")
                .enumValueIndex =
                (int)GameFlowExecutionMode.Sequential;
            phase.FindPropertyRelative("condition")
                .objectReferenceValue = null;
            phase.FindPropertyRelative("scope")
                .objectReferenceValue = null;
            phase.FindPropertyRelative("steps")
                .arraySize = 0;
            phase.isExpanded = true;

            pipelineObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(
                pipelineObject.targetObject);
        }

        public static void RemovePhase(
            SerializedObject pipelineObject,
            int phaseIndex)
        {
            SerializedProperty phases =
                GetPhases(pipelineObject);
            GetArrayElement(
                phases,
                phaseIndex,
                "phase");

            Undo.RecordObject(
                pipelineObject.targetObject,
                "Remove Game Flow Phase");
            phases.DeleteArrayElementAtIndex(
                phaseIndex);
            pipelineObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(
                pipelineObject.targetObject);
        }

        public static void MovePhase(
            SerializedObject pipelineObject,
            int fromIndex,
            int toIndex)
        {
            SerializedProperty phases =
                GetPhases(pipelineObject);
            GetArrayElement(
                phases,
                fromIndex,
                "phase");
            GetArrayElement(
                phases,
                toIndex,
                "phase");

            Undo.RecordObject(
                pipelineObject.targetObject,
                "Move Game Flow Phase");
            phases.MoveArrayElement(
                fromIndex,
                toIndex);
            pipelineObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(
                pipelineObject.targetObject);
        }

        public static DefaultAsset FindDefaultStepFolder(
            GameFlowPipelineConfig pipeline)
        {
            string pipelinePath =
                AssetDatabase.GetAssetPath(pipeline);
            if (string.IsNullOrEmpty(pipelinePath))
            {
                return null;
            }

            string pipelineFolder =
                Path.GetDirectoryName(pipelinePath)
                    ?.Replace('\\', '/');

            if (string.IsNullOrEmpty(pipelineFolder))
            {
                return null;
            }

            string stepsFolder =
                pipelineFolder + "/Steps";
            string selectedFolder =
                AssetDatabase.IsValidFolder(stepsFolder)
                    ? stepsFolder
                    : pipelineFolder;

            return AssetDatabase.LoadAssetAtPath<
                DefaultAsset>(selectedFolder);
        }

        private static void ApplyPreset(
            GameFlowStep step,
            GameFlowFailurePreset preset,
            float progressWeight)
        {
            SerializedObject stepObject =
                new SerializedObject(step);

            SerializedProperty failureMode =
                stepObject.FindProperty("failureMode");
            SerializedProperty maxRetryCount =
                stepObject.FindProperty("maxRetryCount");
            SerializedProperty retryDelaySeconds =
                stepObject.FindProperty("retryDelaySeconds");
            SerializedProperty weight =
                stepObject.FindProperty("progressWeight");

            switch (preset)
            {
                case GameFlowFailurePreset.Required:
                    failureMode.enumValueIndex =
                        (int)GameFlowFailureMode.Abort;
                    maxRetryCount.intValue = 0;
                    retryDelaySeconds.floatValue = 0f;
                    break;

                case GameFlowFailurePreset.RequiredWithRetry:
                    failureMode.enumValueIndex =
                        (int)GameFlowFailureMode.RetryThenAbort;
                    maxRetryCount.intValue = 2;
                    retryDelaySeconds.floatValue = 1f;
                    break;

                case GameFlowFailurePreset.Optional:
                    failureMode.enumValueIndex =
                        (int)GameFlowFailureMode.Continue;
                    maxRetryCount.intValue = 0;
                    retryDelaySeconds.floatValue = 0f;
                    break;

                case GameFlowFailurePreset.OptionalWithRetry:
                    failureMode.enumValueIndex =
                        (int)GameFlowFailureMode.RetryThenContinue;
                    maxRetryCount.intValue = 1;
                    retryDelaySeconds.floatValue = 0.5f;
                    break;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(preset),
                        preset,
                        null);
            }

            weight.floatValue =
                progressWeight;
            stepObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SerializedProperty GetPhases(
            SerializedObject pipelineObject)
        {
            if (pipelineObject == null)
            {
                throw new ArgumentNullException(
                    nameof(pipelineObject));
            }

            pipelineObject.Update();
            SerializedProperty phases =
                pipelineObject.FindProperty("phases");
            if (phases == null)
            {
                throw new InvalidOperationException(
                    "GameFlowPipelineConfig does not expose a serialized phases array.");
            }

            return phases;
        }

        private static void ValidateParallelPlacement(
            SerializedProperty phase,
            SerializedProperty steps,
            GameFlowStep step,
            int excludedIndex)
        {
            GameFlowExecutionMode executionMode =
                (GameFlowExecutionMode)
                phase.FindPropertyRelative(
                        "executionMode")
                    .enumValueIndex;
            if (executionMode !=
                GameFlowExecutionMode.Parallel)
            {
                return;
            }

            for (int index = 0;
                 index < steps.arraySize;
                 index++)
            {
                if (index == excludedIndex)
                {
                    continue;
                }

                if (steps.GetArrayElementAtIndex(index)
                        .objectReferenceValue == step)
                {
                    throw new InvalidOperationException(
                        $"Parallel phase already contains step asset " +
                        $"'{step.name}'. Clone it before inserting another configuration.");
                }
            }
        }

        private static SerializedProperty GetSteps(
            SerializedObject pipelineObject,
            int phaseIndex)
        {
            SerializedProperty phases =
                GetPhases(pipelineObject);
            SerializedProperty phase =
                GetArrayElement(
                    phases,
                    phaseIndex,
                    "phase");
            SerializedProperty steps =
                phase.FindPropertyRelative("steps");

            if (steps == null)
            {
                throw new InvalidOperationException(
                    $"Phase at index {phaseIndex} has no serialized steps array.");
            }

            return steps;
        }

        private static SerializedProperty GetArrayElement(
            SerializedProperty array,
            int index,
            string label)
        {
            if (array == null ||
                !array.isArray ||
                index < 0 ||
                index >= array.arraySize)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(index),
                    $"The selected {label} index is invalid.");
            }

            return array.GetArrayElementAtIndex(index);
        }

        private static string GetUniquePhaseName(
            SerializedProperty phases,
            int newIndex)
        {
            const string baseName = "New Phase";
            string candidate = baseName;
            int suffix = 2;

            while (ContainsPhaseName(
                       phases,
                       newIndex,
                       candidate))
            {
                candidate =
                    $"{baseName} {suffix}";
                suffix++;
            }

            return candidate;
        }

        private static bool ContainsPhaseName(
            SerializedProperty phases,
            int excludedIndex,
            string candidate)
        {
            for (int index = 0;
                 index < phases.arraySize;
                 index++)
            {
                if (index == excludedIndex)
                {
                    continue;
                }

                string name =
                    phases.GetArrayElementAtIndex(index)
                        .FindPropertyRelative("name")
                        .stringValue;
                if (string.Equals(
                        name,
                        candidate,
                        StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static string GetFolderPath(
            DefaultAsset folder)
        {
            string path =
                AssetDatabase.GetAssetPath(folder);
            if (string.IsNullOrEmpty(path) ||
                !AssetDatabase.IsValidFolder(path))
            {
                throw new InvalidOperationException(
                    "Select a valid project folder for step assets.");
            }

            return path;
        }

        private static void ValidateStepType(
            Type type)
        {
            if (type == null ||
                type.IsAbstract ||
                type.IsGenericTypeDefinition ||
                !typeof(GameFlowStep)
                    .IsAssignableFrom(type))
            {
                throw new InvalidOperationException(
                    "Select a concrete GameFlowStep type.");
            }
        }

        private static void ValidateAssetName(
            string assetName)
        {
            if (string.IsNullOrWhiteSpace(assetName))
            {
                throw new InvalidOperationException(
                    "Step asset name is required.");
            }

            string trimmed =
                assetName.Trim();
            if (!string.Equals(
                    assetName,
                    trimmed,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Step asset name cannot contain leading or trailing whitespace.");
            }

            if (trimmed.IndexOfAny(
                    Path.GetInvalidFileNameChars()) >= 0 ||
                trimmed.IndexOf('/') >= 0 ||
                trimmed.IndexOf('\\') >= 0)
            {
                throw new InvalidOperationException(
                    "Step asset name contains invalid filename characters.");
            }
        }
    }
}
