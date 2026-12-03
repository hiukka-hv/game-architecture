using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.GameFlow
{
    internal sealed partial class GameFlow
    {
        private sealed partial class RuntimePhase
        {
            private async UniTask ExecuteStepAsync(
                RuntimeStep runtimeStep,
                GameFlowContext context,
                GameFlowDiagnostics diagnostics,
                GameFlowProgress progress,
                CancellationToken cancellationToken,
                Action<Task> retainCleanup,
                Action<GameFlowStepException> recordTerminalFailure = null)
            {
                int progressId = runtimeStep.ProgressId;
                Exception previousFailure = null;

                for (int attempt = 1; attempt <= runtimeStep.MaximumAttempts; attempt++)
                {
                    CheckStepCancellation(progress, progressId, previousFailure != null, cancellationToken);

                    EnsureStepAvailable(runtimeStep, progress, previousFailure);
                    progress.Begin(progressId, attempt);
                    EnsureStepAvailable(runtimeStep, progress, previousFailure);

                    CheckStepCancellation(progress, progressId, true, cancellationToken);

                    int attemptNumber = attempt;
                    GameFlowContext stepContext = context.WithProgressReporter(
                        (value, message) => progress.Report(progressId, attemptNumber, value, message));

                    long diagnosticSequence = diagnostics.BeginStep(_name, runtimeStep.Name, attempt, runtimeStep.MaximumAttempts);

                    try
                    {
                        await RunAttemptAsync(runtimeStep, stepContext, progress, attempt, cancellationToken, retainCleanup);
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
                        bool retry = await HandleFailureAsync(
                            runtimeStep,
                            attempt,
                            exception,
                            diagnosticSequence,
                            diagnostics,
                            progress,
                            cancellationToken,
                            recordTerminalFailure);

                        if (!retry)
                        {
                            return;
                        }

                        previousFailure = exception;
                    }
                }
            }

            private async UniTask RunAttemptAsync(
                RuntimeStep runtimeStep,
                GameFlowContext stepContext,
                GameFlowProgress progress,
                int attempt,
                CancellationToken cancellationToken,
                Action<Task> retainCleanup)
            {
                try
                {
                    await ExecuteAttemptAsync(runtimeStep, stepContext, cancellationToken, retainCleanup);
                }
                finally
                {
                    progress.EndAttempt(runtimeStep.ProgressId, attempt);
                }

                if (runtimeStep.Step == null)
                {
                    throw CreateDestroyedStepException(runtimeStep.Name);
                }
            }

            // Returns true when the step should run again; false when the failure is tolerated. Throws when it is terminal.
            private async UniTask<bool> HandleFailureAsync(
                RuntimeStep runtimeStep,
                int attempt,
                Exception exception,
                long diagnosticSequence,
                GameFlowDiagnostics diagnostics,
                GameFlowProgress progress,
                CancellationToken cancellationToken,
                Action<GameFlowStepException> recordTerminalFailure)
            {
                GameFlowStep step = runtimeStep.Step;
                int progressId = runtimeStep.ProgressId;
                int maximumAttempts = runtimeStep.MaximumAttempts;

                // An abandoned attempt still owns dependencies until cleanup settles.
                bool abandoned = exception is GameFlowStepTimeoutException timeout && timeout.AttemptAbandoned;

                bool referenceLost = step == null;
                bool willRetry = !referenceLost && maximumAttempts > 1 && !abandoned && attempt < maximumAttempts;

                bool willContinue =
                    !referenceLost &&
                    !abandoned &&
                    !willRetry &&
                    (runtimeStep.FailureMode == GameFlowFailureMode.Continue ||
                     runtimeStep.FailureMode == GameFlowFailureMode.RetryThenContinue);

                diagnostics.CompleteStep(
                    diagnosticSequence,
                    GameFlowStepState.Failed,
                    willRetry ? "retry" : willContinue ? "continue" : "abort",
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
                        new GameFlowFailure(_name, step, runtimeStep.Name, exception, attempt, maximumAttempts, willRetry, willContinue),
                        cancellationToken);

                    if (willRetry || willContinue)
                    {
                        EnsureStepAvailable(runtimeStep, progress, exception);
                    }

                    if (willRetry)
                    {
                        await DelayBeforeRetryAsync(runtimeStep.RetryDelay, cancellationToken);
                        return true;
                    }

                    if (willContinue)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        progress.Skip(progressId);
                        EnsureStepAvailable(runtimeStep, progress, exception);
                        return false;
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

            private static void CheckStepCancellation(
                GameFlowProgress progress,
                int progressId,
                bool occurrenceStarted,
                CancellationToken cancellationToken)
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
