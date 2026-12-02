using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.GameFlow
{
    internal sealed class GameFlowFailureLogger : IGameFlowFailureHandler
    {
        public UniTask HandleAsync(GameFlowFailure failure, System.Threading.CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string action = failure.WillRetry ? "retry" : failure.WillContinue ? "continue" : "abort";

            Debug.LogWarning(
                $"Game flow phase '{failure.PhaseName}', step " +
                $"'{failure.StepName}' failed on attempt " +
                $"{failure.Attempt}/{failure.MaximumAttempts}; " +
                $"action: {action}.\n{GameFlowDiagnosticError.Run(failure.Exception)}");

            return UniTask.CompletedTask;
        }
    }
}
