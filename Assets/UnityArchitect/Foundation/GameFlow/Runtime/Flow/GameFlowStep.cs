using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.GameFlow
{
    public abstract class GameFlowStep : ScriptableObject
    {
        [Header("Failure Policy")]
        [SerializeField]
        private GameFlowFailureMode failureMode = GameFlowFailureMode.Abort;

        [Min(0)]
        [SerializeField]
        private int maxRetryCount;

        [Min(0f)]
        [SerializeField]
        private float retryDelaySeconds;

        [Tooltip("Maximum duration of one attempt in seconds. Zero disables the timeout.")]
        [Min(0f)]
        [SerializeField]
        private float timeoutSeconds;

        [Tooltip(
            "Records why this step may run without a timeout. The pipeline inspector warns when the timeout is zero and no reason is selected.")]
        [SerializeField]
        private GameFlowUntimedReason untimedReason;

        [Header("Progress")]
        [Tooltip("Relative contribution of this step to overall startup progress. Zero excludes it.")]
        [Min(0f)]
        [SerializeField]
        private float progressWeight = 1f;

        internal GameFlowFailureMode FailureMode => failureMode;

        internal int MaxRetryCount => maxRetryCount;

        internal float RetryDelaySeconds => retryDelaySeconds;

        internal float TimeoutSeconds => timeoutSeconds;

        internal float ProgressWeight => progressWeight;

        internal GameFlowUntimedReason UntimedReason => untimedReason;

        public virtual void Validate()
        {
        }

        internal void ValidateForPipeline()
        {
            if (!Enum.IsDefined(typeof(GameFlowFailureMode), failureMode))
            {
                throw new InvalidOperationException($"Game flow step '{name}' has unsupported failure " + $"mode '{failureMode}'.");
            }

            if (maxRetryCount < 0)
            {
                throw new InvalidOperationException($"Game flow step '{name}' retry count cannot be negative.");
            }

            ValidateDuration(retryDelaySeconds, "retry delay");
            ValidateDuration(timeoutSeconds, "timeout");

            if (!Enum.IsDefined(typeof(GameFlowUntimedReason), untimedReason))
            {
                throw new InvalidOperationException($"Game flow step '{name}' has unsupported untimed reason " + $"'{untimedReason}'.");
            }

            if (!float.IsFinite(progressWeight) || progressWeight < 0f)
            {
                throw new InvalidOperationException($"Game flow step '{name}' progress weight must be " + "finite and non-negative.");
            }

            bool retries = failureMode == GameFlowFailureMode.RetryThenAbort || failureMode == GameFlowFailureMode.RetryThenContinue;

            if (retries && maxRetryCount == 0)
            {
                throw new InvalidOperationException(
                    $"Game flow step '{name}' uses a retry failure mode " +
                    "but has no retries configured.");
            }

            if (retries && maxRetryCount == int.MaxValue)
            {
                throw new InvalidOperationException($"Game flow step '{name}' retry count exceeds the supported range.");
            }

            Validate();
        }

        internal TimeSpan ValidateDuration(float seconds, string fieldName)
        {
            if (!float.IsFinite(seconds) || seconds < 0f)
            {
                throw new InvalidOperationException($"Game flow step '{name}' {fieldName} must be finite and non-negative.");
            }

            TimeSpan duration;

            try
            {
                duration = TimeSpan.FromSeconds(seconds);
            }
            catch (OverflowException exception)
            {
                throw new InvalidOperationException(
                    $"Game flow step '{name}' {fieldName} exceeds the supported TimeSpan range.",
                    exception);
            }

            if (seconds > 0f && duration == TimeSpan.Zero)
            {
                throw new InvalidOperationException(
                    $"Game flow step '{name}' {fieldName} is too small to represent as a non-zero TimeSpan.");
            }

            return duration;
        }

        /// <summary>Runs one attempt of this step.</summary>
        /// <remarks>
        /// Honor <paramref name="cancellationToken"/>: an attempt that keeps running
        /// after its timeout plus the grace period is a terminal failure.
        /// The phase still awaits its cleanup; retry and continue are forbidden.
        /// The attempt owns its token and resources until it settles. Work
        /// that outlives the attempt must use its own lifetime.
        /// </remarks>
        public abstract UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default);

        protected TReference Require<TReference>(TReference reference, string fieldName) where TReference : UnityEngine.Object
        {
            if (reference == null)
            {
                throw new InvalidOperationException($"Game flow step '{name}' requires '{fieldName}'.");
            }

            return reference;
        }
    }
}
