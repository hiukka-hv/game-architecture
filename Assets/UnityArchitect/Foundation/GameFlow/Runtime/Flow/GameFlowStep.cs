using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.GameFlow
{
    public enum GameFlowFailureMode
    {
        Abort = 0,
        Continue = 1,
        RetryThenAbort = 2,
        RetryThenContinue = 3
    }

    /// <summary>Why a step may run without a timeout.</summary>
    /// <remarks>
    /// The application flow standard requires every wait on IO, a provider or the
    /// network to be bounded by a timeout or to record why it is not. The pipeline
    /// inspector warns about a step whose timeout is zero and whose reason is
    /// <see cref="None"/>. The value is documentation only and does not change
    /// runtime behavior.
    /// </remarks>
    public enum GameFlowUntimedReason
    {
        None = 0,
        CompletesImmediately = 1,
        LocalOperation = 2,
        WaitsForPlayer = 3,
        BoundedInternally = 4
    }

    public sealed class GameFlowContext
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ISharedServiceProvider _sharedServices;
        private readonly Action<float, string> _reportProgress;

        public GameFlowContext(IServiceProvider serviceProvider) : this(serviceProvider, null, null)
        {
        }

        public GameFlowContext(
            IServiceProvider serviceProvider,
            ISharedServiceProvider sharedServices)
            : this(serviceProvider, sharedServices, null)
        {
        }

        private GameFlowContext(
            IServiceProvider serviceProvider,
            ISharedServiceProvider sharedServices,
            Action<float, string> reportProgress)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _sharedServices = sharedServices;
            _reportProgress = reportProgress;
        }

        /// <summary>Reports progress for the active attempt; valid reports after its reporting boundary are ignored.</summary>
        /// <remarks>Retained cleanup may still use services, but cannot update a closed attempt's progress.</remarks>
        public void ReportProgress(float progress, string message = null)
        {
            if (float.IsNaN(progress) || float.IsInfinity(progress) || progress < 0f || progress > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(progress), "Progress must be finite and between zero and one.");
            }

            _reportProgress?.Invoke(progress, message);
        }

        internal GameFlowContext WithProgressReporter(Action<float, string> reportProgress)
        {
            return new GameFlowContext(_serviceProvider, _sharedServices, reportProgress);
        }

        public TService GetRequiredService<TService>()
            where TService : class
        {
            return _serviceProvider.GetRequiredService<TService>();
        }

        public TService GetRequiredSharedService<TService>()
            where TService : class
        {
            if (_sharedServices == null)
            {
                throw new InvalidOperationException("The shared service scope is not available.");
            }

            return _sharedServices.GetRequiredService<TService>();
        }
    }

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

        [Tooltip("Records why this step may run without a timeout. The pipeline inspector warns when the timeout is zero and no reason is selected.")]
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

            if (float.IsNaN(progressWeight) || float.IsInfinity(progressWeight) || progressWeight < 0f)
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
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f)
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
                throw new InvalidOperationException($"Game flow step '{name}' {fieldName} exceeds the supported TimeSpan range.", exception);
            }

            if (seconds > 0f && duration == TimeSpan.Zero)
            {
                throw new InvalidOperationException($"Game flow step '{name}' {fieldName} is too small to represent as a non-zero TimeSpan.");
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
