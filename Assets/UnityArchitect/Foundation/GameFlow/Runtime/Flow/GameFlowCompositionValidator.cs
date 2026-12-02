using System;
using UnityArchitect.Core.Application;

namespace UnityArchitect.GameFlow
{
    internal sealed class GameFlowCompositionValidator : IApplicationCompositionValidator
    {
        private readonly GameFlowPipelineConfig _pipelineConfig;

        public GameFlowCompositionValidator(GameFlowPipelineConfig pipelineConfig)
        {
            _pipelineConfig = pipelineConfig ?? throw new ArgumentNullException(nameof(pipelineConfig));
        }

        public void Validate()
        {
            _pipelineConfig.Validate();
        }
    }
}
