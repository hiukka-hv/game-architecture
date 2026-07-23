using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.Scheduling;

namespace Game.Debugging
{
    internal sealed class RuntimeServicesDebugPageProvider :
        IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly List<IScheduledTask> _scheduledTasks =
            new List<IScheduledTask>();
        private int _scheduledCallbacks;
        private int _retryAttempts;
        private string _retryResult = "Not executed";

        public string Id => "runtime-services";
        public string DisplayName => "Services";
        public int Order => 7;

        public RuntimeServicesDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Scheduler")
                .Value(
                    "All Scheduled Tasks",
                    () => _services.Get<IScheduler>().ScheduledCount.ToString())
                .Value("Probe Callbacks", () => _scheduledCallbacks.ToString())
                .Value("Owned Active Tasks", CountOwnedScheduledTasks)
                .Button(
                    "Schedule Unscaled +1s",
                    token => ScheduleOnceAsync(ScheduleTimeMode.Unscaled))
                .Button(
                    "Schedule Scaled +1s",
                    token => ScheduleOnceAsync(ScheduleTimeMode.Scaled))
                .Button("Start 1s Repeating Probe", ScheduleRepeatingAsync)
                .Button("Cancel Probe Tasks", CancelOwnedTasksAsync, true)
                .Header("Network and Retry")
                .Value(
                    "Connection",
                    () => _services.Get<INetworkStatus>().ConnectionType.ToString())
                .Value(
                    "Reachable",
                    () => _services.Get<INetworkStatus>().IsReachable.ToString())
                .Value("Retry Attempts", () => _retryAttempts.ToString())
                .Value("Retry Result", () => _retryResult)
                .Button("Retry Probe (Succeeds on 3rd)", RunRetryProbeAsync)
                .Build();
        }

        private Task ScheduleOnceAsync(ScheduleTimeMode mode)
        {
            IScheduledTask task = _services.Get<IScheduler>().Schedule(
                TimeSpan.FromSeconds(1),
                () => _scheduledCallbacks++,
                mode);
            _scheduledTasks.Add(task);
            return Task.CompletedTask;
        }

        private Task ScheduleRepeatingAsync(CancellationToken token)
        {
            IScheduledTask task = _services.Get<IScheduler>().ScheduleRepeating(
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(1),
                () => _scheduledCallbacks++,
                ScheduleTimeMode.Unscaled);
            _scheduledTasks.Add(task);
            return Task.CompletedTask;
        }

        private Task CancelOwnedTasksAsync(CancellationToken token)
        {
            for (int index = 0; index < _scheduledTasks.Count; index++)
            {
                _scheduledTasks[index]?.Dispose();
            }

            _scheduledTasks.Clear();
            return Task.CompletedTask;
        }

        private string CountOwnedScheduledTasks()
        {
            int count = 0;

            for (int index = _scheduledTasks.Count - 1; index >= 0; index--)
            {
                if (_scheduledTasks[index] != null &&
                    _scheduledTasks[index].IsActive)
                {
                    count++;
                }
            }

            return count.ToString();
        }

        private async Task RunRetryProbeAsync(CancellationToken token)
        {
            _retryAttempts = 0;
            _retryResult = "Running";

            await _services.Get<IRetryExecutor>().ExecuteAsync(
                cancellationToken =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    _retryAttempts++;

                    if (_retryAttempts < 3)
                    {
                        throw new InvalidOperationException(
                            $"Expected probe failure #{_retryAttempts}.");
                    }

                    return Task.CompletedTask;
                },
                new RetryOptions(
                    3,
                    TimeSpan.FromMilliseconds(150),
                    2,
                    TimeSpan.FromSeconds(1),
                    jitterFactor: 0.15d,
                    shouldRetry: (exception, attempt) =>
                        exception is InvalidOperationException),
                token);

            _retryResult = "Succeeded";
        }

    }

}
