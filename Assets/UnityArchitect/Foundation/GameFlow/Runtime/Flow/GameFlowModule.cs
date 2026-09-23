using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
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

            services.AddSingleton<GameFlowDiagnostics>();
            services.AddSingleton<IGameFlowDiagnostics>(
                provider => provider.GetRequiredService<
                    GameFlowDiagnostics>());

            services.AddSingleton<GameFlowProgress>();
            services.AddSingleton<IGameFlowProgress>(
                provider => provider.GetRequiredService<
                    GameFlowProgress>());

            services.AddSingleton<IGameFlow>(
                provider => new GameFlow(
                    provider.GetRequiredService<GameFlowPipelineConfig>(),
                    provider,
                    provider.GetService<ISharedServiceProvider>(),
                    provider.GetRequiredService<GameFlowDiagnostics>(),
                    provider.GetRequiredService<GameFlowProgress>()));

            services.AddSingletonToCollection<
                IGameFlowFailureHandler,
                GameFlowFailureLogger>();

            services.AddSingletonToCollection<
                IApplicationCompositionValidator,
                GameFlowCompositionValidator>();
        }
    }

    internal sealed class GameFlowFailureLogger :
        IGameFlowFailureHandler
    {
        public UniTask HandleAsync(
            GameFlowFailure failure,
            System.Threading.CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string action = failure.WillRetry
                ? "retry"
                : failure.WillContinue
                    ? "continue"
                    : "abort";

            Debug.LogWarning(
                $"Game flow phase '{failure.PhaseName}', step " +
                $"'{failure.Step.name}' failed on attempt " +
                $"{failure.Attempt}/{failure.MaximumAttempts}; " +
                $"action: {action}.\n{failure.Exception}");

            return UniTask.CompletedTask;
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
