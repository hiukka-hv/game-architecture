using System;

namespace UnityArchitect.Systems.Scheduling
{
    public sealed class SchedulerOptions
    {
        public const int DefaultMaxCallbacksPerUpdate = 64;

        public static SchedulerOptions Default { get; } =
            new SchedulerOptions(DefaultMaxCallbacksPerUpdate);

        public int MaxCallbacksPerUpdate { get; }

        public SchedulerOptions(int maxCallbacksPerUpdate = DefaultMaxCallbacksPerUpdate)
        {
            if (maxCallbacksPerUpdate <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxCallbacksPerUpdate),
                    "The callback budget must be greater than zero.");
            }

            MaxCallbacksPerUpdate = maxCallbacksPerUpdate;
        }
    }
}
