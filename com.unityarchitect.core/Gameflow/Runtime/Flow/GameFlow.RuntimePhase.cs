using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.GameFlow
{
    internal sealed partial class GameFlow
    {
        private readonly struct RuntimeStep
        {
            public GameFlowStep Step { get; }
            public string Name { get; }
            public GameFlowFailureMode FailureMode { get; }
            public int MaximumAttempts { get; }
            public TimeSpan RetryDelay { get; }
            public float TimeoutSeconds { get; }
            public TimeSpan Timeout { get; }
            public int ProgressId { get; }

            public RuntimeStep(GameFlowStep step, string name, int progressId)
            {
                Step = step;
                Name = name;
                FailureMode = step.FailureMode;
                bool retries = FailureMode == GameFlowFailureMode.RetryThenAbort || FailureMode == GameFlowFailureMode.RetryThenContinue;
                MaximumAttempts = retries ? step.MaxRetryCount + 1 : 1;
                RetryDelay = step.ValidateDuration(step.RetryDelaySeconds, "retry delay");
                TimeoutSeconds = step.TimeoutSeconds;
                Timeout = step.ValidateDuration(TimeoutSeconds, "timeout");
                ProgressId = progressId;
            }
        }

        private sealed partial class RuntimePhase
        {
            private readonly string _name;
            private readonly GameFlowExecutionMode _executionMode;
            private readonly GameFlowCondition _condition;
            private readonly string _conditionName;
            private readonly GameFlowPhaseScope _scope;
            private readonly RuntimeStep[] _steps;
            private readonly IReadOnlyList<IGameFlowFailureHandler>
                _failureHandlers;

            public RuntimePhase(GameFlowPhase phase, IReadOnlyList<IGameFlowFailureHandler> failureHandlers, GameFlowProgress progress)
            {
                if (phase == null)
                {
                    throw new ArgumentNullException(nameof(phase));
                }

                _name = phase.Name;
                _executionMode = phase.ExecutionMode;
                _condition = phase.Condition;
                _conditionName = _condition != null ? _condition.name : null;
                _scope = phase.Scope;
                _failureHandlers = failureHandlers ?? throw new ArgumentNullException(nameof(failureHandlers));

                IReadOnlyList<GameFlowStep> configuredSteps = phase.Steps;

                _steps = new RuntimeStep[configuredSteps.Count];

                for (int index = 0; index < configuredSteps.Count; index++)
                {
                    GameFlowStep step = configuredSteps[index];
                    string stepName = step.name;
                    if (string.IsNullOrWhiteSpace(stepName))
                    {
                        stepName = step.GetType().Name;
                    }

                    int progressId = progress.Register(_name, stepName, step.ProgressWeight);
                    _steps[index] = new RuntimeStep(step, stepName, progressId);
                }
            }

            public async UniTask ExecuteAsync(
                GameFlowContext context,
                GameFlowDiagnostics diagnostics,
                GameFlowProgress progress,
                CancellationToken cancellationToken)
            {
                try
                {
                    await ExecuteCoreAsync(context, diagnostics, progress, cancellationToken);
                }
                catch (Exception exception) when (!(exception is OperationCanceledException) && !IsStepFailure(exception))
                {
                    // Step failures were already reported per attempt; a condition, scope or lost reference was not.
                    await TryNotifyPhaseFailureAsync(exception, cancellationToken);
                    throw;
                }
            }

            private static bool IsStepFailure(Exception exception)
            {
                for (Exception current = exception; current != null; current = current.InnerException)
                {
                    if (current is GameFlowStepException)
                    {
                        return true;
                    }
                }

                return false;
            }

            private async UniTask TryNotifyPhaseFailureAsync(Exception exception, CancellationToken cancellationToken)
            {
                try
                {
                    await NotifyFailureAsync(GameFlowFailure.ForPhase(_name, exception), cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    // Keep the original phase failure.
                }
            }

            private async UniTask ExecuteCoreAsync(
                GameFlowContext context,
                GameFlowDiagnostics diagnostics,
                GameFlowProgress progress,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!ReferenceEquals(_condition, null) && _condition == null)
                {
                    throw new InvalidOperationException($"Game flow phase '{_name}' contains a destroyed condition.");
                }

                if (_condition != null)
                {
                    bool shouldExecute;

                    try
                    {
                        shouldExecute = await _condition.EvaluateAsync(context, cancellationToken);
                    }
                    catch (OperationCanceledException)
                        when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        throw new InvalidOperationException(
                            $"Game flow condition '{_conditionName}' failed " +
                            $"while evaluating phase '{_name}'.",
                            exception);
                    }

                    cancellationToken.ThrowIfCancellationRequested();

                    if (!shouldExecute)
                    {
                        for (int index = 0; index < _steps.Length; index++)
                        {
                            progress.Skip(_steps[index].ProgressId);
                        }

                        return;
                    }
                }

                if (!ReferenceEquals(_scope, null) && _scope == null)
                {
                    throw new InvalidOperationException($"Game flow phase '{_name}' contains a destroyed scope.");
                }

                if (_scope == null)
                {
                    await ExecuteStepsAsync(context, diagnostics, progress, cancellationToken);

                    return;
                }

                await _scope.ExecuteAsync(token => ExecuteStepsAsync(context, diagnostics, progress, token), context, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
            }

            private UniTask ExecuteStepsAsync(
                GameFlowContext context,
                GameFlowDiagnostics diagnostics,
                GameFlowProgress progress,
                CancellationToken cancellationToken)
            {
                switch (_executionMode)
                {
                    case GameFlowExecutionMode.Sequential:
                        return ExecuteSequentialAsync(context, diagnostics, progress, cancellationToken);

                    case GameFlowExecutionMode.Parallel:
                        return ExecuteParallelAsync(context, diagnostics, progress, cancellationToken);

                    default:
                        throw new InvalidOperationException(
                            $"Game flow phase '{_name}' has unsupported " +
                            $"execution mode '{_executionMode}'.");
                }
            }

            private async UniTask ExecuteSequentialAsync(
                GameFlowContext context,
                GameFlowDiagnostics diagnostics,
                GameFlowProgress progress,
                CancellationToken cancellationToken)
            {
                for (int index = 0; index < _steps.Length; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    Task pendingCleanup = null;
                    try
                    {
                        await ExecuteStepAsync(
                            _steps[index],
                            context,
                            diagnostics,
                            progress,
                            cancellationToken,
                            cleanup => pendingCleanup = cleanup);
                    }
                    finally
                    {
                        if (pendingCleanup != null)
                        {
                            await pendingCleanup;
                            cancellationToken.ThrowIfCancellationRequested();
                        }
                    }
                }
            }

            private async UniTask ExecuteParallelAsync(
                GameFlowContext context,
                GameFlowDiagnostics diagnostics,
                GameFlowProgress progress,
                CancellationToken cancellationToken)
            {
                using (CancellationTokenSource phaseSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    Exception[] failures = new Exception[_steps.Length];
                    UniTask[] tasks = new UniTask[_steps.Length];

                    for (int index = 0; index < _steps.Length; index++)
                    {
                        int stepIndex = index;
                        tasks[index] = ExecuteParallelStepAsync(stepIndex, failures, phaseSource, context, diagnostics, progress);
                    }

                    await UniTask.WhenAll(tasks);

                    cancellationToken.ThrowIfCancellationRequested();

                    Exception cancellation = null;
                    for (int index = 0; index < failures.Length; index++)
                    {
                        Exception failure = failures[index];
                        if (failure == null)
                        {
                            continue;
                        }

                        if (!(failure is OperationCanceledException))
                        {
                            throw failure;
                        }

                        cancellation ??= failure;
                    }

                    if (cancellation != null)
                    {
                        throw cancellation;
                    }
                }
            }

            private async UniTask ExecuteParallelStepAsync(
                int stepIndex,
                Exception[] failures,
                CancellationTokenSource phaseSource,
                GameFlowContext context,
                GameFlowDiagnostics diagnostics,
                GameFlowProgress progress)
            {
                Task pendingCleanup = null;
                try
                {
                    await ExecuteStepAsync(
                        _steps[stepIndex], context, diagnostics, progress, phaseSource.Token,
                        cleanup => pendingCleanup = cleanup, failure => failures[stepIndex] = failure);
                }
                catch (Exception exception)
                {
                    if (!(exception is OperationCanceledException) || failures[stepIndex] == null)
                    {
                        failures[stepIndex] = exception;
                    }

                    if (!phaseSource.IsCancellationRequested)
                    {
                        CancelParallelPeers(phaseSource, _steps[stepIndex].Name);
                    }
                }
                finally
                {
                    if (pendingCleanup != null)
                    {
                        await pendingCleanup;
                    }
                }
            }

            private static void CancelParallelPeers(CancellationTokenSource phaseSource, string failedStepName)
            {
                try
                {
                    phaseSource.Cancel();
                }
                catch (Exception exception)
                {
                    UnityEngine.Debug.LogException(
                        new InvalidOperationException(
                            "Game flow parallel cancellation callbacks failed " +
                            $"after step '{failedStepName}' failed. The " +
                            "original step failure remains active.",
                            exception));
                }
            }
        }
    }
}
