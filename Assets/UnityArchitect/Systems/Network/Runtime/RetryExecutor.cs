using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Network
{
    internal sealed class RetryExecutor : IRetryExecutor
    {
        private static readonly object RandomGate = new object();
        private static readonly Random Random = new Random();

        public Task ExecuteAsync(
            Func<CancellationToken, Task> operation,
            RetryOptions options,
            CancellationToken cancellationToken = default)
        {
            if (operation == null)
            {
                throw new ArgumentNullException(nameof(operation));
            }

            return ExecuteAsync<object>(
                async token =>
                {
                    await operation(token);
                    return null;
                },
                options,
                cancellationToken);
        }

        public async Task<T> ExecuteAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            RetryOptions options,
            CancellationToken cancellationToken = default)
        {
            if (operation == null)
            {
                throw new ArgumentNullException(nameof(operation));
            }

            if (options.MaximumAttempts <= 0)
            {
                throw new ArgumentException(
                    "Retry options must be initialized.",
                    nameof(options));
            }

            TimeSpan delay = options.InitialDelay;

            for (int attempt = 1; ; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    return await operation(cancellationToken);
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    bool canRetry =
                        attempt < options.MaximumAttempts &&
                        options.CanRetry(exception, attempt);

                    if (!canRetry)
                    {
                        throw;
                    }

                    TimeSpan actualDelay =
                        ApplyJitter(
                            delay,
                            options.JitterFactor,
                            options.MaximumDelay);

                    if (actualDelay > TimeSpan.Zero)
                    {
                        await Task.Delay(actualDelay, cancellationToken);
                    }

                    double nextMilliseconds = Math.Min(
                        options.MaximumDelay.TotalMilliseconds,
                        delay.TotalMilliseconds * options.BackoffMultiplier);
                    delay = TimeSpan.FromMilliseconds(nextMilliseconds);
                }
            }
        }

        private static TimeSpan ApplyJitter(
            TimeSpan delay,
            double jitterFactor,
            TimeSpan maximumDelay)
        {
            if (delay <= TimeSpan.Zero || jitterFactor <= 0d)
            {
                return delay;
            }

            double sample;

            lock (RandomGate)
            {
                sample = Random.NextDouble();
            }

            double multiplier =
                1d - jitterFactor +
                sample * jitterFactor * 2d;

            double milliseconds = Math.Max(
                0d,
                delay.TotalMilliseconds * multiplier);
            return TimeSpan.FromMilliseconds(
                Math.Min(
                    maximumDelay.TotalMilliseconds,
                    milliseconds));
        }
    }
}
