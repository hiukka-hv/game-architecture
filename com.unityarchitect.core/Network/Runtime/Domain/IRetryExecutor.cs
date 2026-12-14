using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Network
{
    /// <summary>
    /// Runs an operation and retries it with exponential backoff while the options classify the failure as
    /// transient. Cancellation is never retried.
    /// </summary>
    public interface IRetryExecutor
    {
        /// <summary>Runs the operation, retrying according to the options; rethrows the last failure.</summary>
        Task ExecuteAsync(
            Func<CancellationToken, Task> operation,
            RetryOptions options,
            CancellationToken cancellationToken = default);

        /// <summary>Runs the operation, retrying according to the options; rethrows the last failure.</summary>
        Task<T> ExecuteAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            RetryOptions options,
            CancellationToken cancellationToken = default);
    }
}
