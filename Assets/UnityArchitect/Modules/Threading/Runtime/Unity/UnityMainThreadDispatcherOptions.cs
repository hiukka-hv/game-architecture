using System;

namespace UnityArchitect.Platforms.Unity.Threading
{
    /// <summary>
    /// Defines backpressure and per-frame work limits for Unity main-thread
    /// dispatch.
    /// </summary>
    public sealed class UnityMainThreadDispatcherOptions
    {
        public const int DefaultMaximumPendingOperations = 1024;
        public const int DefaultMaximumOperationsPerUpdate = 64;
        public const double DefaultMaximumMillisecondsPerUpdate = 1d;

        public static UnityMainThreadDispatcherOptions Default { get; } =
            new UnityMainThreadDispatcherOptions();

        public int MaximumPendingOperations { get; }

        public int MaximumOperationsPerUpdate { get; }

        public double MaximumMillisecondsPerUpdate { get; }

        public UnityMainThreadDispatcherOptions(
            int maximumPendingOperations =
                DefaultMaximumPendingOperations,
            int maximumOperationsPerUpdate =
                DefaultMaximumOperationsPerUpdate,
            double maximumMillisecondsPerUpdate =
                DefaultMaximumMillisecondsPerUpdate)
        {
            if (maximumPendingOperations <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumPendingOperations),
                    "Maximum pending operations must be greater than zero.");
            }

            if (maximumOperationsPerUpdate <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumOperationsPerUpdate),
                    "Maximum operations per update must be greater than zero.");
            }

            if (double.IsNaN(maximumMillisecondsPerUpdate) ||
                double.IsInfinity(maximumMillisecondsPerUpdate) ||
                maximumMillisecondsPerUpdate <= 0d ||
                maximumMillisecondsPerUpdate > 1000d)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maximumMillisecondsPerUpdate),
                    "The per-update budget must be finite, greater than zero, " +
                    "and no more than 1000 milliseconds.");
            }

            MaximumPendingOperations = maximumPendingOperations;
            MaximumOperationsPerUpdate = maximumOperationsPerUpdate;
            MaximumMillisecondsPerUpdate =
                maximumMillisecondsPerUpdate;
        }
    }
}
