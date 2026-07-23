using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Scheduling;

namespace Game.Debugging
{
    internal sealed class SchedulerDebugPageProvider :
        IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly List<IScheduledTask> _ownedTasks =
            new List<IScheduledTask>();
        private int _callbackCount;
        private int _errorProbeCount;
        private string _lastCallback = "None";

        public string Id => "scheduler";
        public string DisplayName => "Scheduler";
        public int Order => 24;

        public SchedulerDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("State")
                .Value(
                    "All Scheduled Tasks",
                    () => GetScheduler().ScheduledCount.ToString())
                .Value("Owned Active Tasks", GetOwnedActiveCount)
                .Value("Callbacks", () => _callbackCount.ToString())
                .Value("Error Probes", () => _errorProbeCount.ToString())
                .Value("Last Callback", () => _lastCallback)
                .Value("Time Scale", () => Time.timeScale.ToString("0.###"))
                .Header("One Shot")
                .Button(
                    "Unscaled After 1s",
                    token => ScheduleOnceAsync(
                        ScheduleTimeMode.Unscaled,
                        token))
                .Button(
                    "Scaled After 1s",
                    token => ScheduleOnceAsync(
                        ScheduleTimeMode.Scaled,
                        token))
                .Header("Repeating")
                .Button(
                    "Start Unscaled Every 1s",
                    token => ScheduleRepeatingAsync(
                        ScheduleTimeMode.Unscaled,
                        token))
                .Button(
                    "Start Scaled Every 1s",
                    token => ScheduleRepeatingAsync(
                        ScheduleTimeMode.Scaled,
                        token))
                .Header("Lifecycle")
                .Button("Schedule Error Probe", ScheduleErrorProbeAsync, true)
                .Button("Cancel Owned Tasks", CancelOwnedTasksAsync, true)
                .Build();
        }

        private Task ScheduleOnceAsync(
            ScheduleTimeMode mode,
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Track(
                GetScheduler().Schedule(
                    TimeSpan.FromSeconds(1),
                    () => RecordCallback($"One shot · {mode}"),
                    mode));
            return Task.CompletedTask;
        }

        private Task ScheduleRepeatingAsync(
            ScheduleTimeMode mode,
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Track(
                GetScheduler().ScheduleRepeating(
                    TimeSpan.FromSeconds(1),
                    TimeSpan.FromSeconds(1),
                    () => RecordCallback($"Repeating · {mode}"),
                    mode));
            return Task.CompletedTask;
        }

        private Task ScheduleErrorProbeAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Track(
                GetScheduler().Schedule(
                    TimeSpan.Zero,
                    () =>
                    {
                        _errorProbeCount++;
                        throw new InvalidOperationException(
                            "Expected Scheduler debug callback failure.");
                    }));
            return Task.CompletedTask;
        }

        private Task CancelOwnedTasksAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();

            for (int index = 0; index < _ownedTasks.Count; index++)
            {
                _ownedTasks[index]?.Dispose();
            }

            _ownedTasks.Clear();
            _lastCallback = "Owned tasks cancelled";
            return Task.CompletedTask;
        }

        private void Track(IScheduledTask task)
        {
            PruneInactiveTasks();
            _ownedTasks.Add(task);
        }

        private string GetOwnedActiveCount()
        {
            PruneInactiveTasks();
            return _ownedTasks.Count.ToString();
        }

        private void PruneInactiveTasks()
        {
            for (int index = _ownedTasks.Count - 1; index >= 0; index--)
            {
                if (_ownedTasks[index] == null ||
                    !_ownedTasks[index].IsActive)
                {
                    _ownedTasks.RemoveAt(index);
                }
            }
        }

        private void RecordCallback(string label)
        {
            _callbackCount++;
            _lastCallback = label;
        }

        private IScheduler GetScheduler()
        {
            return _services.Get<IScheduler>();
        }
    }
}
