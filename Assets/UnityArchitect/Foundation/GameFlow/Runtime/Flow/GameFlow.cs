using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.GameFlow
{
    /// <summary>Runs a configured pipeline once: phases in order, steps sequentially or in parallel.</summary>
    /// <remarks>
    /// When configured, a timeout bounds each step attempt. A timed-out attempt is cancelled
    /// and awaited for <see cref="AbandonGraceSeconds"/> so cooperative cleanup
    /// finishes before any retry. An attempt still running past grace is a
    /// terminal failure; the phase retains its task and cancellation source
    /// until execution settles, even when cleanup has no finite bound.
    /// Background work that outlives the attempt must use its own lifetime.
    /// </remarks>
    internal sealed class GameFlow : IGameFlow, IDisposable
    {
        internal const float AbandonGraceSeconds = 2f;

        private readonly IReadOnlyList<RuntimePhase> _phases;
        private readonly GameFlowContext _context;
        private readonly GameFlowDiagnostics _diagnostics;
        private readonly GameFlowProgress _progress;
        private readonly CancellationTokenSource _shutdownSource;
        private readonly object _lifecycleGate = new object();

        private bool _runStarted;
        private bool _runActive;
        private bool _disposed;
        private bool _shutdownCancellationIssued;
        private bool _shutdownDisposed;
        private int _isCompleted;

        public bool IsCompleted => Volatile.Read(ref _isCompleted) != 0;

        public GameFlow(
            GameFlowPipelineConfig pipelineConfig,
            IServiceProvider serviceProvider,
            ISharedServiceProvider sharedServices,
            GameFlowDiagnostics diagnostics,
            GameFlowProgress progress)
        {
            if (pipelineConfig == null)
            {
                throw new ArgumentNullException(nameof(pipelineConfig));
            }

            _context = new GameFlowContext(serviceProvider, sharedServices);
            _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));

            IReadOnlyList<IGameFlowFailureHandler> failureHandlers = serviceProvider.GetServices<IGameFlowFailureHandler>();

            _phases = BuildPhases(pipelineConfig, failureHandlers, _progress);
            _shutdownSource = new CancellationTokenSource();
        }

        public async UniTask RunAsync(CancellationToken cancellationToken = default)
        {
            CancellationTokenSource operationSource;

            lock (_lifecycleGate)
            {
                ThrowIfDisposedLocked();

                if (_runStarted)
                {
                    throw new InvalidOperationException("Game flow has already started and cannot be run again.");
                }

                _runStarted = true;
                _runActive = true;

                try
                {
                    operationSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdownSource.Token);
                }
                catch
                {
                    _runStarted = false;
                    _runActive = false;
                    throw;
                }
            }

            try
            {
                _diagnostics.BeginRun();
                _progress.BeginRun();

                await RunPhasesAsync(operationSource.Token);
                operationSource.Token.ThrowIfCancellationRequested();

                Volatile.Write(ref _isCompleted, 1);

                _diagnostics.CompleteRun(GameFlowRunState.Succeeded);
            }
            catch (OperationCanceledException exception)
            {
                if (cancellationToken.IsCancellationRequested && exception.CancellationToken != cancellationToken)
                {
                    OperationCanceledException callerCancellation =
                        new OperationCanceledException(GameFlowDiagnosticError.Message(exception), exception, cancellationToken);

                    _diagnostics.CompleteRun(GameFlowRunState.Cancelled, callerCancellation);
                    throw callerCancellation;
                }

                _diagnostics.CompleteRun(GameFlowRunState.Cancelled, exception);
                throw;
            }
            catch (Exception exception)
            {
                _diagnostics.CompleteRun(GameFlowRunState.Failed, exception);
                throw;
            }
            finally
            {
                operationSource.Dispose();
                CompleteRunLifecycle();
            }
        }

        private async UniTask RunPhasesAsync(CancellationToken cancellationToken)
        {
            for (int phaseIndex = 0; phaseIndex < _phases.Count; phaseIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                await _phases[phaseIndex].ExecuteAsync(_context, _diagnostics, _progress, cancellationToken);
            }
        }

        private static IReadOnlyList<RuntimePhase> BuildPhases(
            GameFlowPipelineConfig pipelineConfig,
            IReadOnlyList<IGameFlowFailureHandler> failureHandlers,
            GameFlowProgress progress)
        {
            pipelineConfig.Validate();

            IReadOnlyList<GameFlowPhase> configuredPhases = pipelineConfig.Phases;

            RuntimePhase[] phases = new RuntimePhase[configuredPhases.Count];

            for (int index = 0; index < configuredPhases.Count; index++)
            {
                phases[index] = new RuntimePhase(configuredPhases[index], failureHandlers, progress);
            }

            return phases;
        }

        private void ThrowIfDisposedLocked()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GameFlow));
            }
        }

        public void Dispose()
        {
            lock (_lifecycleGate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
            }

            Exception cancellationFailure = null;

            try
            {
                _shutdownSource.Cancel();
            }
            catch (Exception exception)
            {
                cancellationFailure = exception;
            }
            finally
            {
                bool disposeSource;

                lock (_lifecycleGate)
                {
                    _shutdownCancellationIssued = true;
                    disposeSource = !_runActive && !_shutdownDisposed;

                    if (disposeSource)
                    {
                        _shutdownDisposed = true;
                    }
                }

                if (disposeSource)
                {
                    _shutdownSource.Dispose();
                }
            }

            if (cancellationFailure != null)
            {
                throw new InvalidOperationException(
                    "Game flow cancellation callbacks failed during disposal. " +
                    "The flow remains disposed and cancellation remains active.",
                    cancellationFailure);
            }
        }

        private void CompleteRunLifecycle()
        {
            bool disposeSource;

            lock (_lifecycleGate)
            {
                _runActive = false;
                disposeSource = _disposed && _shutdownCancellationIssued && !_shutdownDisposed;

                if (disposeSource)
                {
                    _shutdownDisposed = true;
                }
            }

            if (disposeSource)
            {
                _shutdownSource.Dispose();
            }
        }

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

        private sealed class RuntimePhase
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
                        await ExecuteStepAsync(_steps[index], context, diagnostics, progress, cancellationToken, cleanup => pendingCleanup = cleanup);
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

            private async UniTask ExecuteStepAsync(
                RuntimeStep runtimeStep,
                GameFlowContext context,
                GameFlowDiagnostics diagnostics,
                GameFlowProgress progress,
                CancellationToken cancellationToken,
                Action<Task> retainCleanup,
                Action<GameFlowStepException> recordTerminalFailure = null)
            {
                GameFlowStep step = runtimeStep.Step;
                int progressId = runtimeStep.ProgressId;
                int maximumAttempts = runtimeStep.MaximumAttempts;
                bool retries = maximumAttempts > 1;
                Exception previousFailure = null;

                for (int attempt = 1; attempt <= maximumAttempts; attempt++)
                {
                    CheckStepCancellation(progress, progressId, previousFailure != null, cancellationToken);

                    EnsureStepAvailable(runtimeStep, progress, previousFailure);
                    progress.Begin(progressId, attempt);
                    EnsureStepAvailable(runtimeStep, progress, previousFailure);

                    CheckStepCancellation(progress, progressId, true, cancellationToken);

                    int attemptNumber = attempt;
                    GameFlowContext stepContext = context.WithProgressReporter((value, message) => progress.Report(progressId, attemptNumber, value, message));

                    long diagnosticSequence = diagnostics.BeginStep(_name, runtimeStep.Name, attempt, maximumAttempts);

                    try
                    {
                        try
                        {
                            await ExecuteAttemptAsync(runtimeStep, stepContext, cancellationToken, retainCleanup);
                        }
                        finally
                        {
                            progress.EndAttempt(progressId, attemptNumber);
                        }

                        if (step == null)
                        {
                            throw CreateDestroyedStepException(runtimeStep.Name);
                        }

                        diagnostics.CompleteStep(diagnosticSequence, GameFlowStepState.Succeeded, "complete");

                        progress.Complete(progressId);

                        return;
                    }
                    catch (OperationCanceledException exception)
                        when (cancellationToken.IsCancellationRequested)
                    {
                        diagnostics.CompleteStep(diagnosticSequence, GameFlowStepState.Cancelled, "cancel", exception);
                        progress.Cancel(progressId, GameFlowDiagnosticError.Message(exception));
                        throw;
                    }
                    catch (Exception exception)
                    {
                        // An abandoned attempt still owns dependencies until cleanup settles.
                        bool abandoned = exception is GameFlowStepTimeoutException timeout && timeout.AttemptAbandoned;

                        bool referenceLost = step == null;
                        bool willRetry = !referenceLost && retries && !abandoned && attempt < maximumAttempts;

                        bool willContinue =
                            !referenceLost &&
                            !abandoned &&
                            !willRetry &&
                            (runtimeStep.FailureMode == GameFlowFailureMode.Continue ||
                             runtimeStep.FailureMode == GameFlowFailureMode.RetryThenContinue);

                        diagnostics.CompleteStep(
                            diagnosticSequence,
                            GameFlowStepState.Failed,
                            willRetry
                                ? "retry"
                                : willContinue
                                    ? "continue"
                                    : "abort",
                            exception);

                        GameFlowStepException terminalFailure = null;
                        if (!willRetry && !willContinue)
                        {
                            terminalFailure = new GameFlowStepException(_name, runtimeStep.Name, exception);
                            // Preserve the terminal failure if peer cancellation interrupts notification.
                            recordTerminalFailure?.Invoke(terminalFailure);
                            progress.Fail(progressId, GameFlowDiagnosticError.Message(exception));
                        }

                        try
                        {
                            await NotifyFailureAsync(
                                new GameFlowFailure(
                                    _name,
                                    step,
                                    runtimeStep.Name,
                                    exception,
                                    attempt,
                                    maximumAttempts,
                                    willRetry,
                                    willContinue),
                                cancellationToken);

                            if (willRetry || willContinue)
                            {
                                EnsureStepAvailable(runtimeStep, progress, exception);
                            }

                            if (willRetry)
                            {
                                previousFailure = exception;
                                await DelayBeforeRetryAsync(runtimeStep.RetryDelay, cancellationToken);

                                continue;
                            }

                            if (willContinue)
                            {
                                cancellationToken.ThrowIfCancellationRequested();
                                progress.Skip(progressId);
                                EnsureStepAvailable(runtimeStep, progress, exception);
                                return;
                            }
                        }
                        catch (OperationCanceledException cancellation)
                            when ((willRetry || willContinue) && cancellationToken.IsCancellationRequested)
                        {
                            progress.Cancel(progressId, GameFlowDiagnosticError.Message(cancellation));
                            throw;
                        }

                        throw terminalFailure;
                    }
                }
            }

            private static void CheckStepCancellation(GameFlowProgress progress, int progressId, bool occurrenceStarted, CancellationToken cancellationToken)
            {
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
                catch (OperationCanceledException exception) when (occurrenceStarted)
                {
                    progress.Cancel(progressId, GameFlowDiagnosticError.Message(exception));
                    throw;
                }
            }

            private InvalidOperationException CreateDestroyedStepException(string stepName)
            {
                return new InvalidOperationException($"Game flow phase '{_name}' contains destroyed step '{stepName}'.");
            }

            private void EnsureStepAvailable(RuntimeStep runtimeStep, GameFlowProgress progress, Exception previousFailure)
            {
                if (runtimeStep.Step != null)
                {
                    return;
                }

                InvalidOperationException referenceFailure = CreateDestroyedStepException(runtimeStep.Name);
                progress.Fail(runtimeStep.ProgressId, referenceFailure.Message);
                if (previousFailure != null)
                {
                    throw new GameFlowStepException(_name, runtimeStep.Name, previousFailure);
                }

                throw referenceFailure;
            }

            private static async UniTask ExecuteAttemptAsync(
                RuntimeStep runtimeStep, GameFlowContext context, CancellationToken cancellationToken, Action<Task> retainCleanup)
            {
                GameFlowStep step = runtimeStep.Step;
                if (runtimeStep.Timeout == TimeSpan.Zero)
                {
                    await step.ExecuteAsync(context, cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();

                    return;
                }

                CancellationTokenSource attemptSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                try
                {
                    using CancellationTokenSource timeoutSource = new CancellationTokenSource();
                    Task attemptTask = step.ExecuteAsync(context, attemptSource.Token).AsTask();
                    Task timeoutTask = UniTask.Delay(
                        runtimeStep.Timeout,
                        DelayType.UnscaledDeltaTime,
                        PlayerLoopTiming.Update,
                        timeoutSource.Token).AsTask();

                    Task completedTask;
                    try
                    {
                        completedTask = await Task.WhenAny(attemptTask, timeoutTask);
                    }
                    finally
                    {
                        StopTimeoutDelay(timeoutSource, runtimeStep.Name);
                    }

                    if (completedTask == attemptTask)
                    {
                        await attemptTask;
                        attemptSource.Token.ThrowIfCancellationRequested();
                        return;
                    }

                    await timeoutTask;
                    Exception cancellationFailure = CancelTimedOutAttempt(attemptSource, runtimeStep.Name);

                    bool stopped = await WaitForStopAsync(attemptTask, runtimeStep.Name);
                    Exception attemptFailure = null;

                    if (stopped)
                    {
                        try
                        {
                            await attemptTask;
                        }
                        catch (Exception exception)
                        {
                            attemptFailure = exception;
                        }
                    }

                    Exception timeoutCause =
                        attemptFailure ??
                        cancellationFailure ??
                        new OperationCanceledException(
                            stopped
                                ? "The game flow step exceeded its timeout."
                                : "The game flow step ignored cancellation " +
                                  "after its timeout.",
                            attemptSource.Token);

                    GameFlowStepTimeoutException timeoutFailure = new GameFlowStepTimeoutException(
                        runtimeStep.Name, runtimeStep.TimeoutSeconds, timeoutCause, !stopped);

                    if (!stopped)
                    {
                        // Transfer cleanup ownership to the step wrapper before publishing failure.
                        retainCleanup(DrainAbandonedAttemptAsync(attemptTask, attemptSource, runtimeStep.Name));
                        attemptSource = null;
                        throw timeoutFailure;
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    throw timeoutFailure;
                }
                finally
                {
                    attemptSource?.Dispose();
                }
            }

            private static async UniTask<bool> WaitForStopAsync(Task attemptTask, string stepName)
            {
                if (attemptTask.IsCompleted)
                {
                    return true;
                }

                using (CancellationTokenSource graceSource = new CancellationTokenSource())
                {
                    Task graceTask = UniTask.Delay(
                            TimeSpan.FromSeconds(AbandonGraceSeconds),
                            DelayType.UnscaledDeltaTime,
                            PlayerLoopTiming.Update,
                            graceSource.Token)
                        .AsTask();

                    try
                    {
                        await Task.WhenAny(attemptTask, graceTask);
                        return attemptTask.IsCompleted;
                    }
                    finally
                    {
                        StopTimeoutDelay(graceSource, stepName);
                    }
                }
            }

            private static async Task DrainAbandonedAttemptAsync(Task attemptTask, CancellationTokenSource attemptSource, string stepName)
            {
                try
                {
                    UnityEngine.Debug.LogWarning(
                        $"Game flow step '{stepName}' ignored cancellation for {AbandonGraceSeconds:0.#} seconds after its timeout and " +
                        "was abandoned. The phase retains cleanup ownership until it stops.");

                    try
                    {
                        await attemptTask;
                    }
                    catch (OperationCanceledException)
                    {
                    }
                    catch (Exception exception)
                    {
                        UnityEngine.Debug.LogException(
                            new InvalidOperationException($"Abandoned game flow step '{stepName}' failed after its timeout.", exception));
                        return;
                    }

                    UnityEngine.Debug.LogWarning($"Abandoned game flow step '{stepName}' finished after its timeout.");
                }
                finally
                {
                    attemptSource.Dispose();
                }
            }

            private static Exception CancelTimedOutAttempt(CancellationTokenSource attemptSource, string stepName)
            {
                try
                {
                    attemptSource.Cancel();
                    return null;
                }
                catch (Exception exception)
                {
                    UnityEngine.Debug.LogException(
                        new InvalidOperationException(
                            "Game flow timeout cancellation callbacks failed " +
                            $"for step '{stepName}'. The timeout remains " +
                            "active and step cleanup is still awaited.",
                            exception));
                    return exception;
                }
            }

            private static void StopTimeoutDelay(CancellationTokenSource timeoutSource, string stepName)
            {
                try
                {
                    timeoutSource.Cancel();
                }
                catch (Exception exception)
                {
                    UnityEngine.Debug.LogException(
                        new InvalidOperationException("Game flow timeout timer cleanup failed for step '" + stepName + "'.", exception));
                }
            }

            private async UniTask NotifyFailureAsync(GameFlowFailure failure, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                for (int index = 0; index < _failureHandlers.Count; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    try
                    {
                        await _failureHandlers[index].HandleAsync(failure, cancellationToken);
                    }
                    catch (OperationCanceledException)
                        when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        UnityEngine.Debug.LogException(
                            new InvalidOperationException(
                                "Game flow failure handler '" +
                                _failureHandlers[index].GetType().FullName +
                                "' failed while handling step '" +
                                failure.StepName + "' in phase '" +
                                failure.PhaseName +
                                "'. The original step failure remains active.",
                                exception));
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                }
            }

            private static async UniTask DelayBeforeRetryAsync(TimeSpan delay, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (delay != TimeSpan.Zero)
                {
                    await UniTask.Delay(delay, DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, cancellationToken);
                }

                cancellationToken.ThrowIfCancellationRequested();
            }
        }
    }
}
