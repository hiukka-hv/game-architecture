using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.GameFlow.Editor
{
    internal enum GameFlowValidationSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2
    }

    internal sealed class GameFlowValidationMessage
    {
        public GameFlowValidationMessage(GameFlowValidationSeverity severity, string message)
        {
            Severity = severity;
            Message = message;
        }

        public GameFlowValidationSeverity Severity { get; }
        public string Message { get; }
    }

    internal sealed class GameFlowPipelineValidationReport
    {
        public GameFlowPipelineValidationReport(
            IReadOnlyList<GameFlowValidationMessage> messages,
            double totalProgressWeight,
            int phaseCount,
            int stepCount,
            IReadOnlyDictionary<GameFlowStep, GameFlowStepValidationSnapshot> stepSnapshots)
        {
            Messages = messages;
            TotalProgressWeight = totalProgressWeight;
            PhaseCount = phaseCount;
            StepCount = stepCount;
            StepSnapshots = stepSnapshots;
        }

        public IReadOnlyList<GameFlowValidationMessage> Messages
        {
            get;
        }

        public double TotalProgressWeight { get; }
        public int PhaseCount { get; }
        public int StepCount { get; }

        public IReadOnlyDictionary<GameFlowStep, GameFlowStepValidationSnapshot> StepSnapshots
        {
            get;
        }

        public bool TryGetStepSnapshot(GameFlowStep step, out GameFlowStepValidationSnapshot snapshot)
        {
            if (step == null || StepSnapshots == null)
            {
                snapshot = null;
                return false;
            }

            return StepSnapshots.TryGetValue(step, out snapshot);
        }

        public bool HasErrors
        {
            get
            {
                for (int index = 0;
                     index < Messages.Count;
                     index++)
                {
                    if (Messages[index].Severity == GameFlowValidationSeverity.Error)
                    {
                        return true;
                    }
                }

                return false;
            }
        }
    }

    internal sealed class GameFlowStepValidationSnapshot
    {
        public GameFlowStepValidationSnapshot(float progressWeight, string failureLabel, bool isSavedAsset)
        {
            ProgressWeight = progressWeight;
            FailureLabel = failureLabel;
            IsSavedAsset = isSavedAsset;
            ProgressLabel = "0%";
            SummaryLabel = "0% · " + failureLabel;
            UsageTooltip = string.Empty;
        }

        public float ProgressWeight { get; }

        public string FailureLabel { get; }

        public bool IsSavedAsset { get; }

        public int UsageCount { get; internal set; }

        public string ProgressLabel { get; internal set; }

        public string SummaryLabel { get; internal set; }

        public string UsageTooltip { get; internal set; }
    }

    internal static class GameFlowPipelineValidationUtility
    {
        public static GameFlowPipelineValidationReport Analyze(GameFlowPipelineConfig pipeline)
        {
            if (pipeline == null)
            {
                throw new ArgumentNullException(nameof(pipeline));
            }

            List<GameFlowValidationMessage> messages = new List<GameFlowValidationMessage>();

            try
            {
                pipeline.Validate();
            }
            catch (Exception exception)
            {
                messages.Add(new GameFlowValidationMessage(GameFlowValidationSeverity.Error, exception.Message));
            }

            ValidateSerializedReferences(pipeline, messages);

            Dictionary<GameFlowStep, List<string>> usages = new Dictionary<GameFlowStep, List<string>>();
            Dictionary<GameFlowStep, GameFlowStepValidationSnapshot>
                stepSnapshots = new Dictionary<GameFlowStep, GameFlowStepValidationSnapshot>();
            HashSet<string> phaseNames = new HashSet<string>(StringComparer.Ordinal);

            double totalWeight = 0d;
            bool hasInvalidWeight = false;
            int stepCount = 0;

            IReadOnlyList<GameFlowPhase> phases = pipeline.Phases;
            if (phases == null)
            {
                messages.Add(new GameFlowValidationMessage(GameFlowValidationSeverity.Error, "Pipeline phases collection is null."));

                return new GameFlowPipelineValidationReport(messages, 0d, 0, 0, stepSnapshots);
            }

            for (int phaseIndex = 0;
                 phaseIndex < phases.Count;
                 phaseIndex++)
            {
                GameFlowPhase phase = phases[phaseIndex];
                if (phase == null)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(phase.Name) && !phaseNames.Add(phase.Name))
                {
                    messages.Add(
                        new GameFlowValidationMessage(
                            GameFlowValidationSeverity.Warning,
                            $"Phase name '{phase.Name}' is reused. Unique names " +
                            "make progress and failure diagnostics unambiguous."));
                }

                ValidateSavedAsset(phase.Condition, $"Condition in phase '{phase.Name}'", messages);
                ValidateSavedAsset(phase.Scope, $"Scope in phase '{phase.Name}'", messages);

                IReadOnlyList<GameFlowStep> steps = phase.Steps;
                if (steps == null)
                {
                    continue;
                }

                for (int stepIndex = 0;
                     stepIndex < steps.Count;
                     stepIndex++)
                {
                    GameFlowStep step = steps[stepIndex];
                    if (step == null)
                    {
                        continue;
                    }

                    stepCount++;

                    if (!stepSnapshots.TryGetValue(step, out GameFlowStepValidationSnapshot snapshot))
                    {
                        using (SerializedObject stepObject = new SerializedObject(step))
                        {
                            snapshot = ReadStepSnapshot(step, stepObject);
                            AddUntimedWaitWarning(step, stepObject, messages);
                        }

                        stepSnapshots.Add(step, snapshot);
                    }

                    float weight = snapshot.ProgressWeight;
                    if (float.IsNaN(weight) || float.IsInfinity(weight) || weight < 0f)
                    {
                        hasInvalidWeight = true;
                        messages.Add(
                            new GameFlowValidationMessage(
                                GameFlowValidationSeverity.Error,
                                $"Step '{step.name}' has an invalid progress weight."));
                    }
                    else
                    {
                        totalWeight += weight;
                    }

                    if (!snapshot.IsSavedAsset)
                    {
                        messages.Add(
                            new GameFlowValidationMessage(
                                GameFlowValidationSeverity.Error,
                                $"Step '{step.name}' in phase '{phase.Name}' " +
                                "is not a saved project asset."));
                    }

                    if (!usages.TryGetValue(step, out List<string> locations))
                    {
                        locations = new List<string>();
                        usages.Add(step, locations);
                    }

                    locations.Add($"{phase.Name}[{stepIndex}]");
                }
            }

            foreach (KeyValuePair<GameFlowStep, List<string>> usage in usages)
            {
                GameFlowStepValidationSnapshot snapshot = stepSnapshots[usage.Key];
                snapshot.UsageCount = usage.Value.Count;

                if (usage.Value.Count <= 1)
                {
                    continue;
                }

                messages.Add(
                    new GameFlowValidationMessage(
                        GameFlowValidationSeverity.Warning,
                        $"Step asset '{usage.Key.name}' is reused at " +
                        $"{string.Join(", ", usage.Value)}. Editing this asset " +
                        "changes every location; clone it when configurations " +
                        "must differ."));
            }

            if (stepCount > 0 && !hasInvalidWeight && totalWeight == 0d)
            {
                messages.Add(
                    new GameFlowValidationMessage(
                        GameFlowValidationSeverity.Warning,
                        "Every step has zero progress weight. Runtime progress " +
                        "will complete without a weighted loading operation."));
            }

            if (messages.Count == 0)
            {
                messages.Add(
                    new GameFlowValidationMessage(GameFlowValidationSeverity.Info, "Pipeline structure and step assets are valid."));
            }

            foreach (GameFlowStepValidationSnapshot snapshot
                     in stepSnapshots.Values)
            {
                double percentage = totalWeight > 0d ? snapshot.ProgressWeight / totalWeight * 100d : 0d;
                snapshot.ProgressLabel = $"{percentage:0.#}%";
                snapshot.SummaryLabel = snapshot.ProgressLabel + " · " + snapshot.FailureLabel;
                snapshot.UsageTooltip = snapshot.UsageCount > 1 ? $"Step asset is reused {snapshot.UsageCount} times." : string.Empty;
            }

            return new GameFlowPipelineValidationReport(messages, totalWeight, phases.Count, stepCount, stepSnapshots);
        }

        private static void ValidateSerializedReferences(GameFlowPipelineConfig pipeline, ICollection<GameFlowValidationMessage> messages)
        {
            using (SerializedObject pipelineObject = new SerializedObject(pipeline))
            {
                SerializedProperty phases = pipelineObject.FindProperty(GameFlowSerializedFields.Phases);
                if (phases == null || !phases.isArray)
                {
                    messages.Add(new GameFlowValidationMessage(GameFlowValidationSeverity.Error, "Pipeline serialized phases array is unavailable."));
                    return;
                }

                for (int phaseIndex = 0; phaseIndex < phases.arraySize; phaseIndex++)
                {
                    SerializedProperty phase = phases.GetArrayElementAtIndex(phaseIndex);
                    SerializedProperty name = phase.FindPropertyRelative(GameFlowSerializedFields.PhaseName);
                    string phaseLabel = $"Phase '{name?.stringValue}' [{phaseIndex}]";
                    ValidateSerializedReference(phase.FindPropertyRelative(GameFlowSerializedFields.Condition), phaseLabel, "condition", false, messages);
                    ValidateSerializedReference(phase.FindPropertyRelative(GameFlowSerializedFields.Scope), phaseLabel, "scope", false, messages);

                    SerializedProperty steps = phase.FindPropertyRelative(GameFlowSerializedFields.Steps);
                    if (steps == null || !steps.isArray)
                    {
                        continue;
                    }

                    for (int stepIndex = 0; stepIndex < steps.arraySize; stepIndex++)
                    {
                        SerializedProperty step = steps.GetArrayElementAtIndex(stepIndex);
                        ValidateSerializedReference(step, $"{phaseLabel}, step [{stepIndex}]", "step", true, messages);
                    }
                }
            }
        }

        private static void ValidateSerializedReference(SerializedProperty property, string location, string fieldName, bool required, ICollection<GameFlowValidationMessage> messages)
        {
            if (property == null || property.propertyType != SerializedPropertyType.ObjectReference)
            {
                return;
            }

            if (property.objectReferenceValue != null)
            {
                return;
            }

            if (property.objectReferenceInstanceIDValue != 0)
            {
                messages.Add(new GameFlowValidationMessage(GameFlowValidationSeverity.Error, $"{location}: missing serialized {fieldName} reference."));
            }
            else if (required)
            {
                messages.Add(new GameFlowValidationMessage(GameFlowValidationSeverity.Error, $"{location}: unassigned {fieldName} reference."));
            }
        }

        // Application Flow standard: every wait on IO, a provider or the network
        // is bounded by a timeout or records why it is not.
        private static void AddUntimedWaitWarning(GameFlowStep step, SerializedObject stepObject, List<GameFlowValidationMessage> messages)
        {
            SerializedProperty timeout = stepObject.FindProperty(GameFlowSerializedFields.TimeoutSeconds);
            SerializedProperty reason = stepObject.FindProperty(GameFlowSerializedFields.UntimedReason);

            if (timeout == null || reason == null || timeout.floatValue != 0f || reason.intValue != (int)GameFlowUntimedReason.None)
            {
                return;
            }

            messages.Add(
                new GameFlowValidationMessage(
                    GameFlowValidationSeverity.Warning,
                    $"Step '{step.name}' has no timeout and no untimed reason. " +
                    "Set a timeout, or choose why it may run without one."));
        }

        private static GameFlowStepValidationSnapshot ReadStepSnapshot(GameFlowStep step, SerializedObject stepObject)
        {
            SerializedProperty weight = stepObject.FindProperty(GameFlowSerializedFields.ProgressWeight);
            SerializedProperty mode = stepObject.FindProperty(GameFlowSerializedFields.FailureMode);

            float progressWeight = weight == null ? 0f : weight.floatValue;
            string failureLabel = mode == null ? "Custom" : GetFailureLabel((GameFlowFailureMode)mode.intValue);

            return new GameFlowStepValidationSnapshot(progressWeight, failureLabel, AssetDatabase.Contains(step));
        }

        private static string GetFailureLabel(GameFlowFailureMode failureMode)
        {
            switch (failureMode)
            {
                case GameFlowFailureMode.Abort:
                    return "Required";

                case GameFlowFailureMode.Continue:
                    return "Optional";

                case GameFlowFailureMode.RetryThenAbort:
                    return "Retry → Abort";

                case GameFlowFailureMode.RetryThenContinue:
                    return "Retry → Continue";

                default:
                    return "Unknown";
            }
        }

        private static void ValidateSavedAsset(UnityEngine.Object asset, string label, ICollection<GameFlowValidationMessage> messages)
        {
            if (asset == null || AssetDatabase.Contains(asset))
            {
                return;
            }

            messages.Add(new GameFlowValidationMessage(GameFlowValidationSeverity.Error, $"{label} is not a saved project asset."));
        }

        public static float GetProgressWeight(GameFlowStep step)
        {
            if (step == null)
            {
                return 0f;
            }

            using SerializedObject stepObject = new SerializedObject(step);
            SerializedProperty weight = stepObject.FindProperty(GameFlowSerializedFields.ProgressWeight);

            return weight == null ? 0f : weight.floatValue;
        }

        public static string GetFailureSummary(GameFlowStep step)
        {
            if (step == null)
            {
                return "Missing";
            }

            using SerializedObject stepObject = new SerializedObject(step);
            SerializedProperty mode = stepObject.FindProperty(GameFlowSerializedFields.FailureMode);
            SerializedProperty retries = stepObject.FindProperty(GameFlowSerializedFields.MaxRetryCount);
            SerializedProperty timeout = stepObject.FindProperty(GameFlowSerializedFields.TimeoutSeconds);

            if (mode == null || retries == null || timeout == null)
            {
                return step.GetType().Name;
            }

            GameFlowFailureMode failureMode = (GameFlowFailureMode)mode.intValue;

            string summary = Enum.IsDefined(typeof(GameFlowFailureMode), failureMode)
                ? ObjectNames.NicifyVariableName(failureMode.ToString())
                : "Unknown";

            bool usesRetries = failureMode == GameFlowFailureMode.RetryThenAbort || failureMode == GameFlowFailureMode.RetryThenContinue;
            if (usesRetries && retries.intValue > 0)
            {
                string retryLabel = retries.intValue == 1 ? "retry" : "retries";
                summary += $" · {retries.intValue} {retryLabel}";
            }

            if (float.IsNaN(timeout.floatValue) || float.IsInfinity(timeout.floatValue) || timeout.floatValue < 0f)
            {
                summary += " · invalid timeout";
            }
            else if (timeout.floatValue > 0f)
            {
                summary += $" · {timeout.floatValue:0.##}s";
            }
            else
            {
                SerializedProperty reason = stepObject.FindProperty(GameFlowSerializedFields.UntimedReason);
                GameFlowUntimedReason untimedReason = reason == null ? GameFlowUntimedReason.None : (GameFlowUntimedReason)reason.intValue;
                if (!Enum.IsDefined(typeof(GameFlowUntimedReason), untimedReason))
                {
                    summary += " · invalid untimed reason";
                }
                else
                {
                    summary += untimedReason == GameFlowUntimedReason.None
                        ? " · no timeout"
                        : " · untimed: " + ObjectNames.NicifyVariableName(untimedReason.ToString());
                }
            }

            return summary;
        }

        public static MessageType ToMessageType(GameFlowValidationSeverity severity)
        {
            switch (severity)
            {
                case GameFlowValidationSeverity.Error:
                    return MessageType.Error;

                case GameFlowValidationSeverity.Warning:
                    return MessageType.Warning;

                default:
                    return MessageType.Info;
            }
        }
    }
}
