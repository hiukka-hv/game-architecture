using System;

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

        internal GameFlowFailure(
            string phaseName,
            GameFlowStep step,
            string stepName,
            Exception exception,
            int attempt,
            int maximumAttempts,
            bool willRetry,
            bool willContinue)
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
            if (ReferenceEquals(step, null))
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
}
