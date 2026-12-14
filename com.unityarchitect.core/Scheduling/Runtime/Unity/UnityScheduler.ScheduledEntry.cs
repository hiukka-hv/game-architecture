using System;
using System.Threading;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Scheduling;
using UnityArchitect.Systems.Time;

namespace UnityArchitect.Platforms.Unity.Timing
{
    internal sealed partial class UnityScheduler : IScheduler, IDisposable
    {
        private sealed class ScheduledEntry : IScheduledTask
        {
            private UnityScheduler _owner;
            private Action _action;
            private int _active = 1;

            public ScheduleTimeMode TimeMode { get; }
            public double Interval { get; }
            public double NextRun { get; set; }
            public ScheduledCallbackFailurePolicy FailurePolicy { get; }
            public bool IsActive
            {
                get
                {
                    UnityScheduler owner = Volatile.Read(ref _owner);
                    return owner != null && owner.IsEntryActive(this);
                }
            }

            public bool IsLocallyActive =>
                Volatile.Read(ref _active) != 0;

            public ScheduledEntry(
                UnityScheduler owner,
                Action action,
                ScheduleTimeMode timeMode,
                double nextRun,
                double interval,
                ScheduledCallbackFailurePolicy failurePolicy)
            {
                _owner = owner;
                _action = action;
                TimeMode = timeMode;
                NextRun = nextRun;
                Interval = interval;
                FailurePolicy = failurePolicy;
            }

            public void Invoke()
            {
                Volatile.Read(ref _action)?.Invoke();
            }

            public void CompleteInvoke()
            {
                if (Interval <= 0d || !IsLocallyActive)
                {
                    Interlocked.Exchange(ref _action, null);
                }
            }

            public void HandleCallbackFailure()
            {
                if (Interval > 0d &&
                    FailurePolicy ==
                    ScheduledCallbackFailurePolicy.CancelTask)
                {
                    Dispose();
                }
            }

            public bool TryBeginInvoke()
            {
                if (Interval > 0d)
                {
                    return IsLocallyActive;
                }

                if (Interlocked.Exchange(ref _active, 0) == 0)
                {
                    return false;
                }

                Interlocked.Exchange(ref _owner, null);
                return true;
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _active, 0) == 0)
                {
                    return;
                }

                UnityScheduler owner =
                    Interlocked.Exchange(ref _owner, null);
                owner?.Cancel(this);
                Interlocked.Exchange(ref _action, null);
            }

            public void Deactivate()
            {
                Interlocked.Exchange(ref _active, 0);
                Interlocked.Exchange(ref _owner, null);
                Interlocked.Exchange(ref _action, null);
            }
        }
    }
}
