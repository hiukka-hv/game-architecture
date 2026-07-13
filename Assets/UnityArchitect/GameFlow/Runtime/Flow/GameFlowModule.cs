using System;
using System.Collections.Generic;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.GameFlow
{
    public sealed class GameFlowModule :
        IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            Array.Empty<Type>();

        public IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        public void ConfigureServices(
            ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<
                IGameFlow,
                GameFlow>();

            services.AddSingletonToCollection<
                IApplicationCompositionValidator,
                GameFlowCompositionValidator>();
        }
    }

    internal sealed class GameFlowCompositionValidator :
        IApplicationCompositionValidator
    {
        private readonly GameFlowPipelineConfig _pipelineConfig;

        public GameFlowCompositionValidator(
            GameFlowPipelineConfig pipelineConfig)
        {
            _pipelineConfig = pipelineConfig
                ?? throw new ArgumentNullException(nameof(pipelineConfig));
        }

        public void Validate()
        {
            _pipelineConfig.Validate();
        }
    }
}
