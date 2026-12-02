using System;

namespace UnityArchitect.Systems.Scheduling
{
    /// <summary>
    /// Schedules callbacks onto the Unity update thread.
    /// </summary>
    public interface IScheduler
    {
        int ScheduledCount { get; }

        /// <summary>
        /// Runs an action once after the requested game-time delay.
        /// </summary>
        IScheduledTask Schedule(TimeSpan delay, Action action, ScheduleTimeMode timeMode = ScheduleTimeMode.Unscaled);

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
