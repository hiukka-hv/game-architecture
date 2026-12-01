using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.GameFlow
{
    public sealed class GameFlowFailure
    {
        public string PhaseName { get; }
        public GameFlowStep Step { get; }
        internal string StepName { get; }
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
            : this(phaseName, step, null, exception, attempt, maximumAttempts, willRetry, willContinue)
        {
        }

        internal GameFlowFailure(string phaseName, GameFlowStep step, string stepName, Exception exception, int attempt, int maximumAttempts, bool willRetry, bool willContinue)
        {
            if (string.IsNullOrWhiteSpace(phaseName))
            {
                throw new ArgumentException("Phase name cannot be empty.", nameof(phaseName));
            }

            if (attempt <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(attempt), "Attempt must be positive.");
            }

            if (maximumAttempts <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumAttempts), "Maximum attempts must be positive.");
            }

            if (attempt > maximumAttempts)
            {
                throw new ArgumentOutOfRangeException(nameof(attempt), "Attempt cannot exceed maximum attempts.");
            }

            if (willRetry && willContinue)
            {
                throw new ArgumentException("A failure cannot retry and continue at the same time.", nameof(willContinue));
            }

            if (willRetry && attempt == maximumAttempts)
            {
                throw new ArgumentException("The final attempt cannot be retried.", nameof(willRetry));
            }

            PhaseName = phaseName;
            if (ReferenceEquals(step, null) || (stepName == null && step == null))
            {
                throw new ArgumentNullException(nameof(step));
            }

            Step = step;
            StepName = stepName ?? step.name;
            Exception = exception ?? throw new ArgumentNullException(nameof(exception));
            Attempt = attempt;
            MaximumAttempts = maximumAttempts;
            WillRetry = willRetry;
            WillContinue = willContinue;
        }
    }

    public interface IGameFlowFailureHandler
    {
        UniTask HandleAsync(GameFlowFailure failure, CancellationToken cancellationToken = default);
    }

    public sealed class GameFlowStepException : Exception
    {
        public string PhaseName { get; }
        public string StepName { get; }

        public GameFlowStepException(
            string phaseName,
            string stepName,
            Exception innerException)
            : base(BuildMessage(phaseName, stepName), RequireInnerException(innerException))
        {
            PhaseName = phaseName;
            StepName = stepName;
        }

        private static string BuildMessage(string phaseName, string stepName)
        {
            if (string.IsNullOrWhiteSpace(phaseName))
            {
                throw new ArgumentException("Phase name cannot be empty.", nameof(phaseName));
            }

            if (string.IsNullOrWhiteSpace(stepName))
            {
                throw new ArgumentException("Step name cannot be empty.", nameof(stepName));
            }

            return $"Game flow step '{stepName}' failed in phase " + $"'{phaseName}'.";
        }

        private static Exception RequireInnerException(Exception innerException)
        {
            return innerException ?? throw new ArgumentNullException(nameof(innerException));
        }
    }

    /// <summary>A step attempt exceeded its configured timeout.</summary>
    /// <remarks>
    /// After the timeout the attempt is cancelled and given a short grace period
    /// to stop. When it stops in time, <see cref="AttemptAbandoned"/> is false and
    /// the step's failure policy applies normally, including retries. When it
    /// does not, the attempt is abandoned for pipeline execution: it is never
    /// retried or continued. Its late outcome is observed without replacing
    /// the timeout failure. The phase still owns cleanup until the attempt stops.
    /// </remarks>
    public sealed class GameFlowStepTimeoutException : TimeoutException
    {
        public string StepName { get; }
        public float TimeoutSeconds { get; }

        /// <summary>True when the attempt remained active at the grace boundary and required retained cleanup.</summary>
        public bool AttemptAbandoned { get; }

        public GameFlowStepTimeoutException(
            string stepName,
            float timeoutSeconds,
            Exception innerException)
            : this(stepName, timeoutSeconds, innerException, false)
        {
        }

        public GameFlowStepTimeoutException(
            string stepName,
            float timeoutSeconds,
            Exception innerException,
            bool attemptAbandoned)
            : base(BuildMessage(stepName, timeoutSeconds, attemptAbandoned), RequireInnerException(innerException))
        {
            StepName = stepName;
            TimeoutSeconds = timeoutSeconds;
            AttemptAbandoned = attemptAbandoned;
        }

        private static string BuildMessage(string stepName, float timeoutSeconds, bool attemptAbandoned)
        {
            if (string.IsNullOrWhiteSpace(stepName))
            {
                throw new ArgumentException("Step name cannot be empty.", nameof(stepName));
            }

            if (float.IsNaN(timeoutSeconds) || float.IsInfinity(timeoutSeconds) || timeoutSeconds <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(timeoutSeconds), "Timeout must be finite and positive.");
            }

            string message = $"Game flow step '{stepName}' exceeded its " + $"{timeoutSeconds:0.###}-second timeout.";

            return attemptAbandoned ? message + " It did not stop after cancellation and was " + "abandoned without retry." : message;
        }

        private static Exception RequireInnerException(Exception innerException)
        {
            return innerException ?? throw new ArgumentNullException(nameof(innerException));
        }
    }

    public interface IGameFlow
    {
        bool IsCompleted { get; }

        UniTask RunAsync(CancellationToken cancellationToken = default);
    }
}
