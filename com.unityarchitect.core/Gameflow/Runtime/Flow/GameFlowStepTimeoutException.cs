using System;
using System.Threading;

namespace UnityArchitect.GameFlow
{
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

        public GameFlowStepTimeoutException(string stepName, float timeoutSeconds, Exception innerException)
            : this(stepName, timeoutSeconds, innerException, false)
        {
        }

        public GameFlowStepTimeoutException(string stepName, float timeoutSeconds, Exception innerException, bool attemptAbandoned)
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

            if (!float.IsFinite(timeoutSeconds) || timeoutSeconds <= 0f)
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
}
