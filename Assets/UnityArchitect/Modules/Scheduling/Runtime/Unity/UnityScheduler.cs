using System;
using System.Collections.Generic;
using System.Threading;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Scheduling;
using UnityArchitect.Systems.Time;

namespace UnityArchitect.Platforms.Unity.Timing
{
    internal sealed class UnityScheduler : IScheduler, IDisposable
    {
        private readonly object _gate = new object();
        private readonly IUnityLifecycle _lifecycle;
        private readonly ILogService _log;
        private readonly IGameClock _clock;
        private readonly int _maxCallbacksPerUpdate;
        private readonly List<ScheduledEntry> _scaledEntries =
            new List<ScheduledEntry>();
        private readonly List<ScheduledEntry> _unscaledEntries =
            new List<ScheduledEntry>();
        private readonly List<ScheduledEntry> _dueEntries =
            new List<ScheduledEntry>(8);

        private double _scaledTime;
        private double _unscaledTime;
        private long _cancellationVersion;
        private bool _collectUnscaledFirst;
        private bool _disposed;

        public int ScheduledCount
        {
            get
            {
                lock (_gate)
                {
                    return _scaledEntries.Count + _unscaledEntries.Count;
                }
            }
        }

        public UnityScheduler(
            IUnityLifecycle lifecycle,
            ILogService logging,
            IGameClock clock,
            SchedulerOptions options)
        {
            _lifecycle = lifecycle
                ?? throw new ArgumentNullException(nameof(lifecycle));
            _log = logging
                ?.ForSource("Scheduling")
                ?? throw new ArgumentNullException(nameof(logging));
            _clock = clock
                ?? throw new ArgumentNullException(nameof(clock));

            SchedulerOptions resolvedOptions = options
                ?? throw new ArgumentNullException(nameof(options));
            _maxCallbacksPerUpdate =
                resolvedOptions.MaxCallbacksPerUpdate;
            _lifecycle.Updated += Tick;
        }

        public IScheduledTask Schedule(
            TimeSpan delay,
            Action action,
            ScheduleTimeMode timeMode = ScheduleTimeMode.Unscaled)
        {
            return Add(
                delay,
                TimeSpan.Zero,
                action,
                timeMode,
                ScheduledCallbackFailurePolicy.CancelTask);
        }

        public IScheduledTask ScheduleRepeating(
            TimeSpan initialDelay,
            TimeSpan interval,
            Action action,
            ScheduleTimeMode timeMode = ScheduleTimeMode.Unscaled,
            ScheduledCallbackFailurePolicy failurePolicy =
                ScheduledCallbackFailurePolicy.CancelTask)
        {
            if (interval <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(interval),
                    "Repeat interval must be positive.");
            }

            if (!Enum.IsDefined(
                    typeof(ScheduledCallbackFailurePolicy),
                    failurePolicy))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(failurePolicy));
            }

            return Add(
                initialDelay,
                interval,
                action,
                timeMode,
                failurePolicy);
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _cancellationVersion++;
                DeactivateAll(_scaledEntries);
                DeactivateAll(_unscaledEntries);
            }

            _lifecycle.Updated -= Tick;
        }

        private IScheduledTask Add(
            TimeSpan delay,
            TimeSpan interval,
            Action action,
            ScheduleTimeMode timeMode,
            ScheduledCallbackFailurePolicy failurePolicy)
        {
            if (delay < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(delay));
            }

            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            if (!Enum.IsDefined(typeof(ScheduleTimeMode), timeMode))
            {
                throw new ArgumentOutOfRangeException(nameof(timeMode));
            }

            lock (_gate)
            {
                ThrowIfDisposed();
                double now = timeMode == ScheduleTimeMode.Scaled
                    ? _scaledTime
                    : _unscaledTime;
                ScheduledEntry entry = new ScheduledEntry(
                    this,
                    action,
                    timeMode,
                    now + delay.TotalSeconds,
                    interval.TotalSeconds,
                    failurePolicy,
                    _cancellationVersion);
                InsertSorted(GetQueue(timeMode), entry);
                return entry;
            }
        }

        private void Tick()
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _scaledTime += _clock.DeltaTime;
                _unscaledTime += _clock.UnscaledDeltaTime;

                int remainingBudget = _maxCallbacksPerUpdate;
                if (_collectUnscaledFirst)
                {
                    remainingBudget -= CollectDue(
                        _unscaledEntries,
                        _unscaledTime,
                        _dueEntries,
                        remainingBudget);
                    CollectDue(
                        _scaledEntries,
                        _scaledTime,
                        _dueEntries,
                        remainingBudget);
                }
                else
                {
                    remainingBudget -= CollectDue(
                        _scaledEntries,
                        _scaledTime,
                        _dueEntries,
                        remainingBudget);
                    CollectDue(
                        _unscaledEntries,
                        _unscaledTime,
                        _dueEntries,
                        remainingBudget);
                }

                _collectUnscaledFirst = !_collectUnscaledFirst;
            }

            if (_dueEntries.Count == 0)
            {
                return;
            }

            try
            {
                for (int index = 0;
                     index < _dueEntries.Count;
                     index++)
                {
                    ScheduledEntry entry = _dueEntries[index];

                    if (!TryBeginInvoke(entry))
                    {
                        continue;
                    }

                    try
                    {
                        entry.Invoke();
                    }
                    catch (Exception exception)
                    {
                        LogCallbackFailure(exception);
                        entry.HandleCallbackFailure();
                    }
                    finally
                    {
                        entry.CompleteInvoke();
                    }
                }
            }
            finally
            {
                _dueEntries.Clear();
            }
        }

        private void LogCallbackFailure(Exception exception)
        {
            try
            {
                _log.Error(
                    "A scheduled callback failed.",
                    exception);
            }
            catch (Exception loggingException)
            {
                UnityEngine.Debug.LogException(exception);
                UnityEngine.Debug.LogException(loggingException);
            }
        }

        private void Cancel(ScheduledEntry entry)
        {
            lock (_gate)
            {
                GetQueue(entry.TimeMode).Remove(entry);
            }
        }

        private bool TryBeginInvoke(ScheduledEntry entry)
        {
            lock (_gate)
            {
                if (_disposed ||
                    entry.CancellationVersion != _cancellationVersion)
                {
                    entry.Deactivate();
                    return false;
                }

                return entry.TryBeginInvoke();
            }
        }

        private bool IsEntryActive(ScheduledEntry entry)
        {
            lock (_gate)
            {
                return !_disposed &&
                       entry.CancellationVersion == _cancellationVersion &&
                       entry.IsLocallyActive;
            }
        }

        private List<ScheduledEntry> GetQueue(ScheduleTimeMode timeMode)
        {
            return timeMode == ScheduleTimeMode.Scaled
                ? _scaledEntries
                : _unscaledEntries;
        }

        private static void DeactivateAll(
            List<ScheduledEntry> entries)
        {
            for (int index = 0; index < entries.Count; index++)
            {
                entries[index].Deactivate();
            }

            entries.Clear();
        }

        private static int CollectDue(
            List<ScheduledEntry> queue,
            double now,
            List<ScheduledEntry> due,
            int budget)
        {
            int collected = 0;
            while (queue.Count > 0 && collected < budget)
            {
                int lastIndex = queue.Count - 1;
                ScheduledEntry entry = queue[lastIndex];

                if (entry.NextRun > now)
                {
                    break;
                }

                queue.RemoveAt(lastIndex);

                due.Add(entry);
                collected++;

                if (entry.Interval > 0d && entry.IsActive)
                {
                    entry.NextRun = now + entry.Interval;
                    InsertSorted(queue, entry);
                }
            }

            return collected;
        }

        private static void InsertSorted(
            List<ScheduledEntry> queue,
            ScheduledEntry entry)
        {
            int low = 0;
            int high = queue.Count;

            while (low < high)
            {
                int middle = low + (high - low) / 2;

                if (queue[middle].NextRun > entry.NextRun)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            queue.Insert(low, entry);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(UnityScheduler));
            }
        }

        private sealed class ScheduledEntry : IScheduledTask
        {
            private UnityScheduler _owner;
            private Action _action;
            private int _active = 1;

            public ScheduleTimeMode TimeMode { get; }
            public double Interval { get; }
            public double NextRun { get; set; }
            public ScheduledCallbackFailurePolicy FailurePolicy { get; }
            public long CancellationVersion { get; }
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
                ScheduledCallbackFailurePolicy failurePolicy,
                long cancellationVersion)
            {
                _owner = owner;
                _action = action;
                TimeMode = timeMode;
                NextRun = nextRun;
                Interval = interval;
                FailurePolicy = failurePolicy;
                CancellationVersion = cancellationVersion;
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
