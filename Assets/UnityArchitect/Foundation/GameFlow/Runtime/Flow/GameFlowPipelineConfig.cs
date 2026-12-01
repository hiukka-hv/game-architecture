using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.GameFlow
{
    public enum GameFlowExecutionMode
    {
        Sequential = 0,
        Parallel = 1
    }

    [Serializable]
    public sealed class GameFlowPhase
    {
        [SerializeField]
        private string name;

        [SerializeField]
        private GameFlowExecutionMode executionMode;

        [SerializeField]
        private GameFlowCondition condition;

        [SerializeField]
        private GameFlowPhaseScope scope;

        [SerializeField]
        private GameFlowStep[] steps = Array.Empty<GameFlowStep>();

        public string Name => name;
        public GameFlowExecutionMode ExecutionMode => executionMode;
        public GameFlowCondition Condition => condition;
        public GameFlowPhaseScope Scope => scope;
        public IReadOnlyList<GameFlowStep> Steps => steps == null ? null : Array.AsReadOnly((GameFlowStep[])steps.Clone());

        public void Validate(int phaseIndex)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new InvalidOperationException($"Game flow phase at index {phaseIndex} has no name.");
            }

            if (!Enum.IsDefined(typeof(GameFlowExecutionMode), executionMode))
            {
                throw new InvalidOperationException($"Game flow phase '{name}' has unsupported execution " + $"mode '{executionMode}'.");
            }

            if (steps == null || steps.Length == 0)
            {
                throw new InvalidOperationException($"Game flow phase '{name}' must contain at least one step.");
            }

            if (!ReferenceEquals(condition, null))
            {
                if (condition == null)
                {
                    throw new InvalidOperationException($"Game flow phase '{name}' contains a destroyed condition.");
                }

                condition.Validate();
            }

            if (!ReferenceEquals(scope, null))
            {
                if (scope == null)
                {
                    throw new InvalidOperationException($"Game flow phase '{name}' contains a destroyed scope.");
                }

                scope.Validate();
            }

            HashSet<GameFlowStep> uniqueParallelSteps =
                executionMode == GameFlowExecutionMode.Parallel ? new HashSet<GameFlowStep>() : null;

            for (int index = 0;
                 index < steps.Length;
                 index++)
            {
                GameFlowStep step = steps[index];

                if (step == null)
                {
                    throw new InvalidOperationException($"Game flow phase '{name}' contains a null step " + $"at index {index}.");
                }

                if (uniqueParallelSteps != null && !uniqueParallelSteps.Add(step))
                {
                    throw new InvalidOperationException(
                        $"Parallel game flow phase '{name}' contains step " +
                        $"'{step.name}' more than once.");
                }

                step.ValidateForPipeline();
            }
        }
    }

    [CreateAssetMenu(fileName = "GameFlowPipelineConfig", menuName = "Unity Architect/Game Flow/Pipeline Config")]
    public sealed class GameFlowPipelineConfig : ScriptableObject
    {
        [SerializeField]
        private GameFlowPhase[] phases = Array.Empty<GameFlowPhase>();

        public IReadOnlyList<GameFlowPhase> Phases => phases == null ? null : Array.AsReadOnly((GameFlowPhase[])phases.Clone());

        public void Validate()
        {
            if (phases == null || phases.Length == 0)
            {
                throw new InvalidOperationException("Game flow pipeline must contain at least one phase.");
            }

            for (int index = 0;
                 index < phases.Length;
                 index++)
            {
                GameFlowPhase phase = phases[index];

                if (phase == null)
                {
                    throw new InvalidOperationException($"Game flow pipeline contains a null phase at " + $"index {index}.");
                }

                phase.Validate(index);
            }
        }
    }
}
