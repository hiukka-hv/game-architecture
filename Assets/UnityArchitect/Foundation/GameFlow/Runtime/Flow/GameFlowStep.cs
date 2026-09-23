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

    public sealed class GameFlowContext
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ISharedServiceProvider _sharedServices;
        private readonly Action<float, string> _reportProgress;

        public GameFlowContext(
            IServiceProvider serviceProvider)
            : this(serviceProvider, null, null)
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
            _serviceProvider = serviceProvider
                ?? throw new ArgumentNullException(
                    nameof(serviceProvider));
            _sharedServices = sharedServices;
            _reportProgress = reportProgress;
        }

        public void ReportProgress(
            float progress,
            string message = null)
        {
            if (float.IsNaN(progress) ||
                float.IsInfinity(progress) ||
                progress < 0f ||
                progress > 1f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(progress),
                    "Progress must be finite and between zero and one.");
            }

            _reportProgress?.Invoke(progress, message);
        }

        internal GameFlowContext WithProgressReporter(
            Action<float, string> reportProgress)
        {
            return new GameFlowContext(
                _serviceProvider,
                _sharedServices,
                reportProgress);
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
                throw new InvalidOperationException(
                    "The shared service scope is not available.");
            }

            return _sharedServices.GetRequiredService<TService>();
        }
    }

    public abstract class GameFlowStep :
        ScriptableObject
    {
        [Header("Failure Policy")]
        [SerializeField]
        private GameFlowFailureMode failureMode =
            GameFlowFailureMode.Abort;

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

        [Header("Progress")]
        [Tooltip("Relative contribution of this step to overall startup progress. Zero excludes it.")]
        [Min(0f)]
        [SerializeField]
        private float progressWeight = 1f;

        internal GameFlowFailureMode FailureMode =>
            failureMode;

        internal int MaxRetryCount =>
            maxRetryCount;

        internal float RetryDelaySeconds =>
            retryDelaySeconds;

        internal float TimeoutSeconds =>
            timeoutSeconds;

        internal float ProgressWeight =>
            progressWeight;

        public virtual void Validate()
        {
        }

        internal void ValidateForPipeline()
        {
            if (!Enum.IsDefined(
                    typeof(GameFlowFailureMode),
                    failureMode))
            {
                throw new InvalidOperationException(
                    $"Game flow step '{name}' has unsupported failure " +
                    $"mode '{failureMode}'.");
            }

            if (maxRetryCount < 0)
            {
                throw new InvalidOperationException(
                    $"Game flow step '{name}' retry count cannot be negative.");
            }

            if (float.IsNaN(retryDelaySeconds) ||
                float.IsInfinity(retryDelaySeconds) ||
                retryDelaySeconds < 0f)
            {
                throw new InvalidOperationException(
                    $"Game flow step '{name}' retry delay must be finite " +
                    "and non-negative.");
            }

            if (float.IsNaN(timeoutSeconds) ||
                float.IsInfinity(timeoutSeconds) ||
                timeoutSeconds < 0f)
            {
                throw new InvalidOperationException(
                    $"Game flow step '{name}' timeout must be finite " +
                    "and non-negative.");
            }

            if (float.IsNaN(progressWeight) ||
                float.IsInfinity(progressWeight) ||
                progressWeight < 0f)
            {
                throw new InvalidOperationException(
                    $"Game flow step '{name}' progress weight must be " +
                    "finite and non-negative.");
            }

            bool retries =
                failureMode == GameFlowFailureMode.RetryThenAbort ||
                failureMode == GameFlowFailureMode.RetryThenContinue;

            if (retries && maxRetryCount == 0)
            {
                throw new InvalidOperationException(
                    $"Game flow step '{name}' uses a retry failure mode " +
                    "but has no retries configured.");
            }

            Validate();
        }

        public abstract UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default);

        protected TReference Require<TReference>(
            TReference reference,
            string fieldName)
            where TReference : UnityEngine.Object
        {
            if (reference == null)
            {
                throw new InvalidOperationException(
                    $"Game flow step '{name}' requires '{fieldName}'.");
            }

            return reference;
        }
    }
}
