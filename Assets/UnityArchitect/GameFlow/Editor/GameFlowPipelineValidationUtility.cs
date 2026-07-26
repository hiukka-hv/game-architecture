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
            int stepCount)
        {
            Messages = messages;
            TotalProgressWeight = totalProgressWeight;
            PhaseCount = phaseCount;
            StepCount = stepCount;
        }

        public IReadOnlyList<GameFlowValidationMessage> Messages
        {
            get;
        }

        public float TotalProgressWeight { get; }
        public int PhaseCount { get; }
        public int StepCount { get; }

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
                    0);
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

                    float weight =
                        GetProgressWeight(step);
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

                    if (!AssetDatabase.Contains(step))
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

            return new GameFlowPipelineValidationReport(
                messages,
                totalWeight,
                phases.Count,
                stepCount);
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
