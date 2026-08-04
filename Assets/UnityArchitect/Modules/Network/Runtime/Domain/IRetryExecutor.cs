using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Network
{
    public interface IRetryExecutor
    {
        Task ExecuteAsync(
            Func<CancellationToken, Task> operation,
            RetryOptions options,
            CancellationToken cancellationToken = default);

        Task<T> ExecuteAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            RetryOptions options,
            CancellationToken cancellationToken = default);
    }

    public readonly struct RetryOptions
    {
        private static readonly TimeSpan MaximumSupportedDelay =
            TimeSpan.FromMilliseconds(int.MaxValue - 1d);

        public static RetryOptions NoRetry =>
            new RetryOptions(1, TimeSpan.Zero);

        public int MaximumAttempts { get; }
        public TimeSpan InitialDelay { get; }
        public double BackoffMultiplier { get; }
        public TimeSpan MaximumDelay { get; }
        public double JitterFactor { get; }
        public Func<Exception, int, bool> ShouldRetry { get; }

        public RetryOptions(
            int maximumAttempts,
            TimeSpan initialDelay,
            double backoffMultiplier = 2d,
            TimeSpan? maximumDelay = null,
            double jitterFactor = 0d,
            Func<Exception, int, bool> shouldRetry = null)
        {
            if (maximumAttempts <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumAttempts));
            }

            if (initialDelay < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(initialDelay));
            }

            if (initialDelay > MaximumSupportedDelay)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(initialDelay),
                    "Retry delays must fit within Task.Delay limits.");
            }

            if (double.IsNaN(backoffMultiplier) ||
                double.IsInfinity(backoffMultiplier) ||
                backoffMultiplier < 1d)
            {
                throw new ArgumentOutOfRangeException(nameof(backoffMultiplier));
            }

            TimeSpan resolvedMaximum = maximumDelay ?? TimeSpan.FromSeconds(30);

            if (resolvedMaximum < initialDelay)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumDelay));
            }

            if (resolvedMaximum > MaximumSupportedDelay)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumDelay),
                    "Retry delays must fit within Task.Delay limits.");
            }

            if (double.IsNaN(jitterFactor) ||
                double.IsInfinity(jitterFactor) ||
                jitterFactor < 0d ||
                jitterFactor > 1d)
            {
                throw new ArgumentOutOfRangeException(nameof(jitterFactor));
            }

            if (maximumAttempts > 1 && shouldRetry == null)
            {
                throw new ArgumentNullException(
                    nameof(shouldRetry),
                    "A transient-error classifier is required when retrying.");
            }

            MaximumAttempts = maximumAttempts;
            InitialDelay = initialDelay;
            BackoffMultiplier = backoffMultiplier;
            MaximumDelay = resolvedMaximum;
            JitterFactor = jitterFactor;
            ShouldRetry = shouldRetry;
        }

        internal bool CanRetry(
            Exception exception,
            int attempt)
        {
            return attempt < MaximumAttempts &&
                   ShouldRetry != null &&
                   ShouldRetry(exception, attempt);
        }
    }
}
