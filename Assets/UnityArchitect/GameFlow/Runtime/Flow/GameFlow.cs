using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.GameFlow
{
    internal sealed class GameFlow :
        IGameFlow,
        IDisposable
    {
        private readonly IReadOnlyList<RuntimePhase> _phases;
        private readonly GameFlowContext _context;
        private readonly CancellationTokenSource _shutdownSource;

        private int _nextPhaseIndex;
        private int _isRunning;
        private int _disposed;

        public GameFlow(
            GameFlowPipelineConfig pipelineConfig,
            IServiceProvider serviceProvider)
        {
            if (pipelineConfig == null)
            {
                throw new ArgumentNullException(
                    nameof(pipelineConfig));
            }

            _context =
                new GameFlowContext(
                    serviceProvider);

            _phases = BuildPhases(pipelineConfig);
            _shutdownSource =
                new CancellationTokenSource();
        }

        public async UniTask RunAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (_nextPhaseIndex >= _phases.Count)
            {
                return;
            }

            if (Interlocked.CompareExchange(
                    ref _isRunning,
                    1,
                    0) != 0)
            {
                throw new InvalidOperationException(
                    "Game flow is already running.");
            }

            try
            {
                using (CancellationTokenSource operationSource =
                       CancellationTokenSource.CreateLinkedTokenSource(
                           cancellationToken,
                           _shutdownSource.Token))
                {
                    await RunRemainingPhasesAsync(
                        operationSource.Token);
                }
            }
            finally
            {
                Volatile.Write(
                    ref _isRunning,
                    0);
            }
        }

        private async UniTask RunRemainingPhasesAsync(
            CancellationToken cancellationToken)
        {
            while (_nextPhaseIndex < _phases.Count)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ThrowIfDisposed();

                await _phases[_nextPhaseIndex]
                    .ExecuteAsync(
                        _context,
                        cancellationToken);

                _nextPhaseIndex++;
            }
        }

        private static IReadOnlyList<RuntimePhase> BuildPhases(
            GameFlowPipelineConfig pipelineConfig)
        {
            pipelineConfig.Validate();

            IReadOnlyList<GameFlowPhase> configuredPhases =
                pipelineConfig.Phases;

            RuntimePhase[] phases =
                new RuntimePhase[configuredPhases.Count];

            for (int index = 0;
                 index < configuredPhases.Count;
                 index++)
            {
                phases[index] =
                    new RuntimePhase(configuredPhases[index]);
            }

            return phases;
        }

        private void ThrowIfDisposed()
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                throw new ObjectDisposedException(
                    nameof(GameFlow));
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(
                    ref _disposed,
                    1) != 0)
            {
                return;
            }

            _shutdownSource.Cancel();
            _shutdownSource.Dispose();
        }

        private sealed class RuntimePhase
        {
            private readonly string _name;
            private readonly GameFlowExecutionMode _executionMode;
            private readonly GameFlowPhaseScope _scope;
            private readonly GameFlowStep[] _steps;

            private int _nextStepIndex;

            public RuntimePhase(
                GameFlowPhase phase)
            {
                if (phase == null)
                {
                    throw new ArgumentNullException(nameof(phase));
                }

                _name = phase.Name;
                _executionMode = phase.ExecutionMode;
                _scope = phase.Scope;

                IReadOnlyList<GameFlowStep> configuredSteps =
                    phase.Steps;

                _steps =
                    new GameFlowStep[configuredSteps.Count];

                for (int index = 0;
                     index < configuredSteps.Count;
                     index++)
                {
                    _steps[index] = configuredSteps[index];
                }
            }

            public UniTask ExecuteAsync(
                GameFlowContext context,
                CancellationToken cancellationToken)
            {
                return _scope == null
                    ? ExecuteStepsAsync(
                        context,
                        cancellationToken)
                    : _scope.ExecuteAsync(
                        token => ExecuteStepsAsync(context, token),
                        context,
                        cancellationToken);
            }

            private UniTask ExecuteStepsAsync(
                GameFlowContext context,
                CancellationToken cancellationToken)
            {
                switch (_executionMode)
                {
                    case GameFlowExecutionMode.Sequential:
                        return ExecuteSequentialAsync(
                            context,
                            cancellationToken);

                    case GameFlowExecutionMode.Parallel:
                        return ExecuteParallelAsync(
                            context,
                            cancellationToken);

                    default:
                        throw new InvalidOperationException(
                            $"Game flow phase '{_name}' has unsupported " +
                            $"execution mode '{_executionMode}'.");
                }
            }

            private async UniTask ExecuteSequentialAsync(
                GameFlowContext context,
                CancellationToken cancellationToken)
            {
                while (_nextStepIndex < _steps.Length)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    await _steps[_nextStepIndex]
                        .ExecuteAsync(
                            context,
                            cancellationToken);

                    _nextStepIndex++;
                }
            }

            private async UniTask ExecuteParallelAsync(
                GameFlowContext context,
                CancellationToken cancellationToken)
            {
                UniTask[] tasks =
                    new UniTask[_steps.Length];

                for (int index = 0;
                     index < _steps.Length;
                     index++)
                {
                    tasks[index] =
                        _steps[index].ExecuteAsync(
                            context,
                            cancellationToken);
                }

                await UniTask.WhenAll(tasks);
            }
        }
    }
}
