using System;

namespace UnityArchitect.Systems.Scheduling
{
    public enum ScheduleTimeMode
    {
        /// <summary>
        /// Advances with the Unity time scale.
        /// </summary>
        Scaled,

        /// <summary>
        /// Ignores the Unity time scale but still requires Unity updates.
        /// </summary>
        Unscaled
    }

    public enum ScheduledCallbackFailurePolicy
    {
        /// <summary>
        /// Cancels a repeating task after its callback throws.
        /// </summary>
        CancelTask,

        /// <summary>
        /// Keeps a repeating task active after its callback throws.
        /// </summary>
        Continue
    }

    public sealed class SchedulerOptions
    {
        public const int DefaultMaxCallbacksPerUpdate = 64;

        public static SchedulerOptions Default { get; } =
            new SchedulerOptions(DefaultMaxCallbacksPerUpdate);

        public int MaxCallbacksPerUpdate { get; }

        public SchedulerOptions(
            int maxCallbacksPerUpdate = DefaultMaxCallbacksPerUpdate)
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

    /// <summary>
    /// Owns one scheduled callback. Dispose it to cancel pending work.
    /// Cancellation does not interrupt a callback that has already started.
    /// </summary>
    public interface IScheduledTask : IDisposable
    {
        bool IsActive { get; }
    }

    /// <summary>
    /// Schedules callbacks onto the Unity update thread.
    /// </summary>
    public interface IScheduler
    {
        int ScheduledCount { get; }

        /// <summary>
        /// Runs an action once after the requested game-time delay.
        /// </summary>
        IScheduledTask Schedule(
            TimeSpan delay,
            Action action,
            ScheduleTimeMode timeMode = ScheduleTimeMode.Unscaled);

        /// <summary>
        /// Runs at most once per Unity update. Missed intervals are coalesced
        /// instead of replayed in a burst.
        /// </summary>
        IScheduledTask ScheduleRepeating(
            TimeSpan initialDelay,
            TimeSpan interval,
            Action action,
            ScheduleTimeMode timeMode = ScheduleTimeMode.Unscaled,
            ScheduledCallbackFailurePolicy failurePolicy =
                ScheduledCallbackFailurePolicy.CancelTask);
    }
}
