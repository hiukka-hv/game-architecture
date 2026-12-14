using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using static UnityArchitect.Core.Async.TaskCancellation;
using UnityEngine.Purchasing;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Threading;
using static UnityArchitect.Core.Async.SafeEventInvoker;

namespace UnityArchitect.Platforms.Unity.IAP
{
    internal sealed partial class UnityIAPStore : IIAPStore
    {
        private static CancellationTokenSource CreateTimeoutSource(
            CancellationToken cancellationToken,
            TimeSpan timeout)
        {
            CancellationTokenSource source =
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            source.CancelAfter(timeout);
            return source;
        }

        private async Task<T> WaitForCallbackAsync<T>(
            Task<T> task,
            CancellationToken cancellationToken,
            string operation)
        {
            using (CancellationTokenSource timeout =
                   CreateTimeoutSource(
                       cancellationToken,
                       _callbackTimeout))
            {
                try
                {
                    return await WaitForCallerAsync(task, timeout.Token)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    if (!cancellationToken.IsCancellationRequested && !task.IsCanceled)
                    {
                        throw new TimeoutException(
                            $"Unity IAP {operation} exceeded " +
                            $"{_callbackTimeout.TotalSeconds:0.##} seconds.");
                    }

                    throw;
                }
            }
        }

        private async Task WaitForCallbackAsync(Task task, CancellationToken cancellationToken, string operation)
        {
            await WaitForCallbackAsync(WrapTask(task), cancellationToken, operation)
                .ConfigureAwait(false);
        }

        private static async Task<bool> WrapTask(Task task)
        {
            await task.ConfigureAwait(false);
            return true;
        }

        private static TimeSpan RequireTimeout(TimeSpan value, string parameterName)
        {
            if (value < TimeSpan.FromSeconds(1d) ||
                value > TimeSpan.FromMinutes(5d))
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    "Unity IAP timeouts must be between 1 and 300 seconds.");
            }

            return value;
        }

        private void HandleCallbackFailure(string context, Exception exception)
        {
            string detail = exception?.Message;
            MarkDegraded(string.IsNullOrWhiteSpace(detail) ? context : context + ": " + detail);
        }

        private static void RequireProducts(IReadOnlyList<IAPProductDefinition> products)
        {
            if (products == null || products.Count == 0)
            {
                throw new ArgumentException("Unity IAP requires at least one product.", nameof(products));
            }
        }

        private void MarkDegraded(string message)
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _degraded = true;
                _lastError = message ?? string.Empty;
            }

            InvokeSafely(Disconnected, message ?? string.Empty);
        }
    }
}
