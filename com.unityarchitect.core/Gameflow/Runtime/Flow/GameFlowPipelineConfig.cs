using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.GameFlow
{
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
