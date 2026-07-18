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

        public GameFlowContext(
            IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider
                ?? throw new ArgumentNullException(
                    nameof(serviceProvider));

            _sharedServices =
                serviceProvider.GetService<
                    ISharedServiceProvider>();
        }

        public TService GetRequiredService<TService>()
            where TService : class
        {
            TService sharedService =
                _sharedServices?.GetService(
                    typeof(TService)) as TService;

            return sharedService ??
                   _serviceProvider
                       .GetRequiredService<TService>();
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

        internal GameFlowFailureMode FailureMode =>
            failureMode;

        internal int MaxRetryCount =>
            maxRetryCount;

        internal float RetryDelaySeconds =>
            retryDelaySeconds;

        internal float TimeoutSeconds =>
            timeoutSeconds;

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
