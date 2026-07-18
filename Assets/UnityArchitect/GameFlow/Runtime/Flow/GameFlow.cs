using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.GameFlow
{
    internal sealed class GameFlow :
        IGameFlow,
        IDisposable
    {
        private readonly IReadOnlyList<RuntimePhase> _phases;
        private readonly GameFlowContext _context;
        private readonly CancellationTokenSource _shutdownSource;

        private int _isRunning;
        private int _isCompleted;
        private int _disposed;

        public bool IsCompleted =>
            Volatile.Read(ref _isCompleted) != 0;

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

            IReadOnlyList<IGameFlowFailureHandler> failureHandlers =
                serviceProvider
                    .GetServices<IGameFlowFailureHandler>();

            _phases = BuildPhases(
                pipelineConfig,
                failureHandlers);
            _shutdownSource =
                new CancellationTokenSource();
        }

        public async UniTask RunAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (IsCompleted)
            {
                throw new InvalidOperationException(
                    "Game flow has already completed.");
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
                    await RunPhasesAsync(
                        operationSource.Token);
                }

                Volatile.Write(
                    ref _isCompleted,
                    1);
            }
            finally
            {
                Volatile.Write(
                    ref _isRunning,
                    0);
            }
        }

        private async UniTask RunPhasesAsync(
            CancellationToken cancellationToken)
        {
            for (int phaseIndex = 0;
                 phaseIndex < _phases.Count;
                 phaseIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ThrowIfDisposed();

                await _phases[phaseIndex]
                    .ExecuteAsync(
                        _context,
                        cancellationToken);
            }
        }

        private static IReadOnlyList<RuntimePhase> BuildPhases(
            GameFlowPipelineConfig pipelineConfig,
            IReadOnlyList<IGameFlowFailureHandler> failureHandlers)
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
                    new RuntimePhase(
                        configuredPhases[index],
                        failureHandlers);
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
            private readonly GameFlowCondition _condition;
            private readonly GameFlowPhaseScope _scope;
            private readonly GameFlowStep[] _steps;
            private readonly IReadOnlyList<IGameFlowFailureHandler>
                _failureHandlers;

            public RuntimePhase(
                GameFlowPhase phase,
                IReadOnlyList<IGameFlowFailureHandler> failureHandlers)
            {
                if (phase == null)
                {
                    throw new ArgumentNullException(nameof(phase));
                }

                _name = phase.Name;
                _executionMode = phase.ExecutionMode;
                _condition = phase.Condition;
                _scope = phase.Scope;
                _failureHandlers = failureHandlers
                    ?? throw new ArgumentNullException(
                        nameof(failureHandlers));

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

            public async UniTask ExecuteAsync(
                GameFlowContext context,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (_condition != null)
                {
                    bool shouldExecute;

                    try
                    {
                        shouldExecute =
                            await _condition.EvaluateAsync(
                                context,
                                cancellationToken);
                    }
                    catch (OperationCanceledException)
                        when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        throw new InvalidOperationException(
                            $"Game flow condition '{_condition.name}' failed " +
                            $"while evaluating phase '{_name}'.",
                            exception);
                    }

                    if (!shouldExecute)
                    {
                        return;
                    }
                }

                if (_scope == null)
                {
                    await ExecuteStepsAsync(
                        context,
                        cancellationToken);

                    return;
                }

                await _scope.ExecuteAsync(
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
                for (int index = 0;
                     index < _steps.Length;
                     index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    await ExecuteStepAsync(
                        _steps[index],
                        context,
                        cancellationToken);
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
                        ExecuteStepAsync(
                            _steps[index],
                            context,
                            cancellationToken);
                }

                await UniTask.WhenAll(tasks);
            }

            private async UniTask ExecuteStepAsync(
                GameFlowStep step,
                GameFlowContext context,
                CancellationToken cancellationToken)
            {
                bool retries =
                    step.FailureMode ==
                        GameFlowFailureMode.RetryThenAbort ||
                    step.FailureMode ==
                        GameFlowFailureMode.RetryThenContinue;

                int maximumAttempts =
                    retries
                        ? step.MaxRetryCount + 1
                        : 1;

                for (int attempt = 1;
                     attempt <= maximumAttempts;
                     attempt++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    try
                    {
                        await ExecuteAttemptAsync(
                            step,
                            context,
                            cancellationToken);

                        return;
                    }
                    catch (OperationCanceledException)
                        when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        bool willRetry =
                            retries &&
                            attempt < maximumAttempts;

                        bool willContinue =
                            !willRetry &&
                            (step.FailureMode ==
                                 GameFlowFailureMode.Continue ||
                             step.FailureMode ==
                                 GameFlowFailureMode.RetryThenContinue);

                        await NotifyFailureAsync(
                            new GameFlowFailure(
                                _name,
                                step,
                                exception,
                                attempt,
                                maximumAttempts,
                                willRetry,
                                willContinue),
                            cancellationToken);

                        if (willRetry)
                        {
                            await DelayBeforeRetryAsync(
                                step.RetryDelaySeconds,
                                cancellationToken);

                            continue;
                        }

                        if (willContinue)
                        {
                            return;
                        }

                        throw new GameFlowStepException(
                            _name,
                            step.name,
                            exception);
                    }
                }
            }

            private static async UniTask ExecuteAttemptAsync(
                GameFlowStep step,
                GameFlowContext context,
                CancellationToken cancellationToken)
            {
                float timeoutSeconds =
                    step.TimeoutSeconds;

                if (timeoutSeconds <= 0f)
                {
                    await step.ExecuteAsync(
                        context,
                        cancellationToken);

                    return;
                }

                using (CancellationTokenSource attemptSource =
                       CancellationTokenSource.CreateLinkedTokenSource(
                           cancellationToken))
                {
                    attemptSource.CancelAfter(
                        TimeSpan.FromSeconds(timeoutSeconds));

                    try
                    {
                        await step.ExecuteAsync(
                            context,
                            attemptSource.Token);
                    }
                    catch (OperationCanceledException exception)
                        when (!cancellationToken.IsCancellationRequested &&
                              attemptSource.IsCancellationRequested)
                    {
                        throw new GameFlowStepTimeoutException(
                            step.name,
                            timeoutSeconds,
                            exception);
                    }
                }
            }

            private async UniTask NotifyFailureAsync(
                GameFlowFailure failure,
                CancellationToken cancellationToken)
            {
                for (int index = 0;
                     index < _failureHandlers.Count;
                     index++)
                {
                    await _failureHandlers[index]
                        .HandleAsync(
                            failure,
                            cancellationToken);
                }
            }

            private static UniTask DelayBeforeRetryAsync(
                float delaySeconds,
                CancellationToken cancellationToken)
            {
                if (delaySeconds <= 0f)
                {
                    return UniTask.CompletedTask;
                }

                return UniTask.Delay(
                    TimeSpan.FromSeconds(delaySeconds),
                    DelayType.UnscaledDeltaTime,
                    PlayerLoopTiming.Update,
                    cancellationToken);
            }
        }
    }
}
