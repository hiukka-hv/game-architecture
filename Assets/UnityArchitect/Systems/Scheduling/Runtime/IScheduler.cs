using System;

namespace UnityArchitect.Systems.Scheduling
{
    public enum ScheduleTimeMode
    {
        Scaled,
        Unscaled
    }

    public interface IScheduledTask : IDisposable
    {
        bool IsActive { get; }
    }

    public interface IScheduler
    {
        int ScheduledCount { get; }

        IScheduledTask Schedule(
            TimeSpan delay,
            Action action,
            ScheduleTimeMode timeMode = ScheduleTimeMode.Unscaled);

        IScheduledTask ScheduleRepeating(
            TimeSpan initialDelay,
            TimeSpan interval,
            Action action,
            ScheduleTimeMode timeMode = ScheduleTimeMode.Unscaled);

        void CancelAll();
    }
}
