using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.FeatureFlags;
using UnityArchitect.Systems.Localization;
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
        private string _flagKey = "debug.feature";
        private string _localizationKey = "debug.greeting";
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
                .Header("Feature Flags")
                .TextField(
                    "Key",
                    () => _flagKey,
                    value => _flagKey = value.Trim(),
                    "debug.feature")
                .Value("State", GetFeatureFlagState)
                .Button("Register Default OFF", token => RegisterFlagAsync(false))
                .Button("Register Default ON", token => RegisterFlagAsync(true))
                .Button("Apply Remote OFF", token => ApplyRemoteFlagAsync(false))
                .Button("Apply Remote ON", token => ApplyRemoteFlagAsync(true))
                .Button("Clear Remote Value", ClearRemoteFlagAsync)
                .Button("Toggle Override", ToggleFlagOverrideAsync)
                .Button("Clear Override", ClearFlagOverrideAsync)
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
                .Header("Localization")
                .Value(
                    "Current Locale",
                    () => _services.TryGet<ILocalizationService>()?.CurrentLocale
                          ?? "Unavailable")
                .Value("Available Locales", GetAvailableLocales)
                .TextField(
                    "Localization Key",
                    () => _localizationKey,
                    value => _localizationKey = value.Trim(),
                    "debug.greeting")
                .Value("Localized Value", GetLocalizedValue)
                .Button("Next Locale", SelectNextLocaleAsync)
                .Build();
        }

        private string GetFeatureFlagState()
        {
            if (string.IsNullOrWhiteSpace(_flagKey))
            {
                return "Key is empty";
            }

            IFeatureFlagService flags = _services.Get<IFeatureFlagService>();

            if (!flags.TryGet(_flagKey, out FeatureFlagSnapshot snapshot))
            {
                return "Unregistered";
            }

            string overrideValue = snapshot.OverrideValue.HasValue
                ? snapshot.OverrideValue.Value.ToString()
                : "None";
            string remoteValue = snapshot.RemoteValue.HasValue
                ? snapshot.RemoteValue.Value.ToString()
                : "None";
            return $"Effective={snapshot.IsEnabled}, Default={snapshot.DefaultValue}, Remote={remoteValue}, Override={overrideValue}";
        }

        private Task RegisterFlagAsync(bool value)
        {
            _services.Get<IFeatureFlagService>()
                .RegisterDefault(RequireFlagKey(), value);
            return Task.CompletedTask;
        }

        private Task ToggleFlagOverrideAsync(CancellationToken token)
        {
            string key = RequireFlagKey();
            IFeatureFlagService flags = _services.Get<IFeatureFlagService>();
            flags.SetOverride(key, !flags.IsEnabled(key));
            return Task.CompletedTask;
        }

        private Task ApplyRemoteFlagAsync(bool value)
        {
            _services.Get<IFeatureFlagService>().ApplyRemote(
                new Dictionary<string, bool>
                {
                    { RequireFlagKey(), value }
                },
                false);
            return Task.CompletedTask;
        }

        private Task ClearRemoteFlagAsync(CancellationToken token)
        {
            _services.Get<IFeatureFlagService>()
                .SetRemote(RequireFlagKey(), null);
            return Task.CompletedTask;
        }

        private Task ClearFlagOverrideAsync(CancellationToken token)
        {
            _services.Get<IFeatureFlagService>()
                .SetOverride(RequireFlagKey(), null);
            return Task.CompletedTask;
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

        private string GetAvailableLocales()
        {
            ILocalizationService localization =
                _services.TryGet<ILocalizationService>();
            return localization == null
                ? "Unavailable"
                : string.Join(", ", localization.AvailableLocales);
        }

        private string GetLocalizedValue()
        {
            ILocalizationService localization =
                _services.TryGet<ILocalizationService>();

            if (localization == null)
            {
                return "Unavailable";
            }

            return string.IsNullOrWhiteSpace(_localizationKey)
                ? "Key is empty"
                : localization.Get(_localizationKey);
        }

        private Task SelectNextLocaleAsync(CancellationToken token)
        {
            ILocalizationService localization =
                _services.Get<ILocalizationService>();
            int current = -1;

            for (int index = 0; index < localization.AvailableLocales.Count; index++)
            {
                if (string.Equals(
                        localization.AvailableLocales[index],
                        localization.CurrentLocale,
                        StringComparison.OrdinalIgnoreCase))
                {
                    current = index;
                    break;
                }
            }

            int next = (current + 1) % localization.AvailableLocales.Count;
            localization.SetLocale(localization.AvailableLocales[next]);
            return Task.CompletedTask;
        }

        private string RequireFlagKey()
        {
            if (string.IsNullOrWhiteSpace(_flagKey))
            {
                throw new InvalidOperationException("Feature flag key is empty.");
            }

            return _flagKey.Trim();
        }
    }

}
