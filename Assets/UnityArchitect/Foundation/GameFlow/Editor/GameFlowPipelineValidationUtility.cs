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
        public GameFlowValidationMessage(
            GameFlowValidationSeverity severity,
            string message)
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
            float totalProgressWeight,
            int phaseCount,
            int stepCount,
            IReadOnlyDictionary<
                GameFlowStep,
                GameFlowStepValidationSnapshot> stepSnapshots)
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

        public float TotalProgressWeight { get; }
        public int PhaseCount { get; }
        public int StepCount { get; }

        public IReadOnlyDictionary<
            GameFlowStep,
            GameFlowStepValidationSnapshot> StepSnapshots
        {
            get;
        }

        public bool TryGetStepSnapshot(
            GameFlowStep step,
            out GameFlowStepValidationSnapshot snapshot)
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
                    if (Messages[index].Severity ==
                        GameFlowValidationSeverity.Error)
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
        public GameFlowStepValidationSnapshot(
            float progressWeight,
            string failureLabel,
            bool isSavedAsset)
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
        public static GameFlowPipelineValidationReport Analyze(
            GameFlowPipelineConfig pipeline)
        {
            if (pipeline == null)
            {
                throw new ArgumentNullException(nameof(pipeline));
            }

            List<GameFlowValidationMessage> messages =
                new List<GameFlowValidationMessage>();

            try
            {
                pipeline.Validate();
            }
            catch (Exception exception)
            {
                messages.Add(
                    new GameFlowValidationMessage(
                        GameFlowValidationSeverity.Error,
                        exception.Message));
            }

            Dictionary<GameFlowStep, List<string>> usages =
                new Dictionary<GameFlowStep, List<string>>();
            Dictionary<GameFlowStep, GameFlowStepValidationSnapshot>
                stepSnapshots =
                    new Dictionary<
                        GameFlowStep,
                        GameFlowStepValidationSnapshot>();
            HashSet<string> phaseNames =
                new HashSet<string>(
                    StringComparer.Ordinal);

            float totalWeight = 0f;
            int stepCount = 0;

            IReadOnlyList<GameFlowPhase> phases =
                pipeline.Phases;
            if (phases == null)
            {
                messages.Add(
                    new GameFlowValidationMessage(
                        GameFlowValidationSeverity.Error,
                        "Pipeline phases collection is null."));

                return new GameFlowPipelineValidationReport(
                    messages,
                    0f,
                    0,
                    0,
                    stepSnapshots);
            }

            for (int phaseIndex = 0;
                 phaseIndex < phases.Count;
                 phaseIndex++)
            {
                GameFlowPhase phase =
                    phases[phaseIndex];
                if (phase == null)
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(
                        phase.Name) &&
                    !phaseNames.Add(phase.Name))
                {
                    messages.Add(
                        new GameFlowValidationMessage(
                            GameFlowValidationSeverity.Warning,
                            $"Phase name '{phase.Name}' is reused. Unique names " +
                            "make progress and failure diagnostics unambiguous."));
                }

                ValidateSavedAsset(
                    phase.Condition,
                    $"Condition in phase '{phase.Name}'",
                    messages);
                ValidateSavedAsset(
                    phase.Scope,
                    $"Scope in phase '{phase.Name}'",
                    messages);

                IReadOnlyList<GameFlowStep> steps =
                    phase.Steps;
                if (steps == null)
                {
                    continue;
                }

                for (int stepIndex = 0;
                     stepIndex < steps.Count;
                     stepIndex++)
                {
                    GameFlowStep step =
                        steps[stepIndex];
                    if (step == null)
                    {
                        continue;
                    }

                    stepCount++;

                    if (!stepSnapshots.TryGetValue(
                            step,
                            out GameFlowStepValidationSnapshot snapshot))
                    {
                        snapshot = ReadStepSnapshot(step);
                        stepSnapshots.Add(step, snapshot);
                        AddUntimedWaitWarning(step, messages);
                    }

                    float weight = snapshot.ProgressWeight;
                    if (float.IsNaN(weight) ||
                        float.IsInfinity(weight) ||
                        weight < 0f)
                    {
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

                    if (!usages.TryGetValue(
                            step,
                            out List<string> locations))
                    {
                        locations = new List<string>();
                        usages.Add(step, locations);
                    }

                    locations.Add(
                        $"{phase.Name}[{stepIndex}]");
                }
            }

            foreach (KeyValuePair<
                         GameFlowStep,
                         List<string>> usage in usages)
            {
                GameFlowStepValidationSnapshot snapshot =
                    stepSnapshots[usage.Key];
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

            if (stepCount > 0 &&
                totalWeight <= 0f)
            {
                messages.Add(
                    new GameFlowValidationMessage(
                        GameFlowValidationSeverity.Warning,
                        "Every step has zero progress weight. Runtime progress " +
                        "will complete without a weighted loading operation."));
            }
            else if (float.IsInfinity(totalWeight))
            {
                messages.Add(
                    new GameFlowValidationMessage(
                        GameFlowValidationSeverity.Error,
                        "Total progress weight overflowed. Reduce individual " +
                        "step weights."));
            }

            if (messages.Count == 0)
            {
                messages.Add(
                    new GameFlowValidationMessage(
                        GameFlowValidationSeverity.Info,
                        "Pipeline structure and step assets are valid."));
            }

            foreach (GameFlowStepValidationSnapshot snapshot
                     in stepSnapshots.Values)
            {
                float percentage = totalWeight > 0f
                    ? snapshot.ProgressWeight / totalWeight * 100f
                    : 0f;
                snapshot.ProgressLabel = $"{percentage:0.#}%";
                snapshot.SummaryLabel = snapshot.ProgressLabel + " · " +
                                        snapshot.FailureLabel;
                snapshot.UsageTooltip = snapshot.UsageCount > 1
                    ? $"Step asset is reused {snapshot.UsageCount} times."
                    : string.Empty;
            }

            return new GameFlowPipelineValidationReport(
                messages,
                totalWeight,
                phases.Count,
                stepCount,
                stepSnapshots);
        }

        // Application Flow standard: every wait on IO, a provider or the network
        // is bounded by a timeout or records why it is not.
        private static void AddUntimedWaitWarning(
            GameFlowStep step,
            List<GameFlowValidationMessage> messages)
        {
            SerializedObject stepObject = new SerializedObject(step);
            SerializedProperty timeout =
                stepObject.FindProperty("timeoutSeconds");
            SerializedProperty reason =
                stepObject.FindProperty("untimedReason");

            if (timeout == null ||
                reason == null ||
                timeout.floatValue > 0f ||
                reason.enumValueIndex != (int)GameFlowUntimedReason.None)
            {
                return;
            }

            messages.Add(
                new GameFlowValidationMessage(
                    GameFlowValidationSeverity.Warning,
                    $"Step '{step.name}' has no timeout and no untimed reason. " +
                    "Set a timeout, or choose why it may run without one."));
        }

        private static GameFlowStepValidationSnapshot ReadStepSnapshot(
            GameFlowStep step)
        {
            SerializedObject stepObject = new SerializedObject(step);
            SerializedProperty weight =
                stepObject.FindProperty("progressWeight");
            SerializedProperty mode =
                stepObject.FindProperty("failureMode");

            float progressWeight = weight == null
                ? 0f
                : weight.floatValue;
            string failureLabel = mode == null
                ? "Custom"
                : GetFailureLabel(
                    (GameFlowFailureMode)mode.enumValueIndex);

            return new GameFlowStepValidationSnapshot(
                progressWeight,
                failureLabel,
                AssetDatabase.Contains(step));
        }

        private static string GetFailureLabel(
            GameFlowFailureMode failureMode)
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

        private static void ValidateSavedAsset(
            UnityEngine.Object asset,
            string label,
            ICollection<GameFlowValidationMessage> messages)
        {
            if (asset == null ||
                AssetDatabase.Contains(asset))
            {
                return;
            }

            messages.Add(
                new GameFlowValidationMessage(
                    GameFlowValidationSeverity.Error,
                    $"{label} is not a saved project asset."));
        }

        public static float GetProgressWeight(
            GameFlowStep step)
        {
            if (step == null)
            {
                return 0f;
            }

            SerializedObject stepObject =
                new SerializedObject(step);
            SerializedProperty weight =
                stepObject.FindProperty("progressWeight");

            return weight == null
                ? 0f
                : weight.floatValue;
        }

        public static string GetFailureSummary(
            GameFlowStep step)
        {
            if (step == null)
            {
                return "Missing";
            }

            SerializedObject stepObject =
                new SerializedObject(step);
            SerializedProperty mode =
                stepObject.FindProperty("failureMode");
            SerializedProperty retries =
                stepObject.FindProperty("maxRetryCount");
            SerializedProperty timeout =
                stepObject.FindProperty("timeoutSeconds");

            if (mode == null ||
                retries == null ||
                timeout == null)
            {
                return step.GetType().Name;
            }

            GameFlowFailureMode failureMode =
                (GameFlowFailureMode)mode.enumValueIndex;

            string summary =
                ObjectNames.NicifyVariableName(
                    failureMode.ToString());

            if (retries.intValue > 0)
            {
                summary +=
                    $" · {retries.intValue} retry";
                if (retries.intValue > 1)
                {
                    summary += "s";
                }
            }

            if (timeout.floatValue > 0f)
            {
                summary +=
                    $" · {timeout.floatValue:0.##}s";
            }
            else
            {
                SerializedProperty reason =
                    stepObject.FindProperty("untimedReason");
                GameFlowUntimedReason untimedReason = reason == null
                    ? GameFlowUntimedReason.None
                    : (GameFlowUntimedReason)reason.enumValueIndex;
                summary += untimedReason == GameFlowUntimedReason.None
                    ? " · no timeout"
                    : " · untimed: " + ObjectNames.NicifyVariableName(
                        untimedReason.ToString());
            }

            return summary;
        }

        public static MessageType ToMessageType(
            GameFlowValidationSeverity severity)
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
