using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.GameFlow
{
    public sealed class GameFlowFailure
    {
        public string PhaseName { get; }
        public GameFlowStep Step { get; }
        public Exception Exception { get; }
        public int Attempt { get; }
        public int MaximumAttempts { get; }
        public bool WillRetry { get; }
        public bool WillContinue { get; }

        public GameFlowFailure(
            string phaseName,
            GameFlowStep step,
            Exception exception,
            int attempt,
            int maximumAttempts,
            bool willRetry,
            bool willContinue)
        {
            PhaseName = phaseName
                ?? throw new ArgumentNullException(nameof(phaseName));
            Step = step != null
                ? step
                : throw new ArgumentNullException(nameof(step));
            Exception = exception
                ?? throw new ArgumentNullException(nameof(exception));
            Attempt = attempt;
            MaximumAttempts = maximumAttempts;
            WillRetry = willRetry;
            WillContinue = willContinue;
        }
    }

    public interface IGameFlowFailureHandler
    {
        UniTask HandleAsync(
            GameFlowFailure failure,
            CancellationToken cancellationToken = default);
    }

    public sealed class GameFlowStepException : Exception
    {
        public string PhaseName { get; }
        public string StepName { get; }

        public GameFlowStepException(
            string phaseName,
            string stepName,
            Exception innerException)
            : base(
                $"Game flow step '{stepName}' failed in phase " +
                $"'{phaseName}'.",
                innerException)
        {
            PhaseName = phaseName;
            StepName = stepName;
        }
    }

    public sealed class GameFlowStepTimeoutException : TimeoutException
    {
        public string StepName { get; }
        public float TimeoutSeconds { get; }

        public GameFlowStepTimeoutException(
            string stepName,
            float timeoutSeconds,
            Exception innerException)
            : base(
                $"Game flow step '{stepName}' exceeded its " +
                $"{timeoutSeconds:0.###}-second timeout.",
                innerException)
        {
            StepName = stepName;
            TimeoutSeconds = timeoutSeconds;
        }
    }

    public interface IGameFlow
    {
        bool IsCompleted { get; }

        UniTask RunAsync(
            CancellationToken cancellationToken = default);
    }
}
