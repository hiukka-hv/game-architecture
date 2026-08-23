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
            if (string.IsNullOrWhiteSpace(phaseName))
            {
                throw new ArgumentException(
                    "Phase name cannot be empty.",
                    nameof(phaseName));
            }

            if (attempt <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(attempt),
                    "Attempt must be positive.");
            }

            if (maximumAttempts <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumAttempts),
                    "Maximum attempts must be positive.");
            }

            if (attempt > maximumAttempts)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(attempt),
                    "Attempt cannot exceed maximum attempts.");
            }

            if (willRetry && willContinue)
            {
                throw new ArgumentException(
                    "A failure cannot retry and continue at the same time.",
                    nameof(willContinue));
            }

            if (willRetry && attempt == maximumAttempts)
            {
                throw new ArgumentException(
                    "The final attempt cannot be retried.",
                    nameof(willRetry));
            }

            PhaseName = phaseName;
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
                BuildMessage(phaseName, stepName),
                RequireInnerException(innerException))
        {
            PhaseName = phaseName;
            StepName = stepName;
        }

        private static string BuildMessage(
            string phaseName,
            string stepName)
        {
            if (string.IsNullOrWhiteSpace(phaseName))
            {
                throw new ArgumentException(
                    "Phase name cannot be empty.",
                    nameof(phaseName));
            }

            if (string.IsNullOrWhiteSpace(stepName))
            {
                throw new ArgumentException(
                    "Step name cannot be empty.",
                    nameof(stepName));
            }

            return $"Game flow step '{stepName}' failed in phase " +
                   $"'{phaseName}'.";
        }

        private static Exception RequireInnerException(
            Exception innerException)
        {
            return innerException
                ?? throw new ArgumentNullException(
                    nameof(innerException));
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
                BuildMessage(stepName, timeoutSeconds),
                RequireInnerException(innerException))
        {
            StepName = stepName;
            TimeoutSeconds = timeoutSeconds;
        }

        private static string BuildMessage(
            string stepName,
            float timeoutSeconds)
        {
            if (string.IsNullOrWhiteSpace(stepName))
            {
                throw new ArgumentException(
                    "Step name cannot be empty.",
                    nameof(stepName));
            }

            if (float.IsNaN(timeoutSeconds) ||
                float.IsInfinity(timeoutSeconds) ||
                timeoutSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(timeoutSeconds),
                    "Timeout must be finite and positive.");
            }

            return $"Game flow step '{stepName}' exceeded its " +
                   $"{timeoutSeconds:0.###}-second timeout.";
        }

        private static Exception RequireInnerException(
            Exception innerException)
        {
            return innerException
                ?? throw new ArgumentNullException(
                    nameof(innerException));
        }
    }

    public interface IGameFlow
    {
        bool IsCompleted { get; }

        UniTask RunAsync(
            CancellationToken cancellationToken = default);
    }
}
