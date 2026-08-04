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
            ScheduleTimeMode timeMode = ScheduleTimeMode.Unscaled);
    }
}
