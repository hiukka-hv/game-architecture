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
                    // Wall-clock time: one long frame (Editor domain reload, asset import) would otherwise add its
                    // whole unscaled delta and end the timeout while the step has barely run.
                    Task timeoutTask = UniTask.Delay(
                        runtimeStep.Timeout,
                        DelayType.Realtime,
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
                            DelayType.Realtime,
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
        }
    }
}
