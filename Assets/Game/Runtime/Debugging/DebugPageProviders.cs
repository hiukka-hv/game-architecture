using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Bootstrap;
using Game.Settings;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Core.Modules;
using UnityArchitect.GameFlow;
using UnityArchitect.GameFlow.Scene;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Events;
using UnityArchitect.Systems.FeatureFlags;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.Pooling;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Scheduling;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.Time;
using UnityArchitect.Systems.Threading;

namespace Game.Debugging
{
    internal sealed class DebugServiceAccessor
    {
        private readonly IServiceProvider _services;
        private readonly ISharedServiceProvider _sharedServices;

        public DebugServiceAccessor(IServiceProvider services)
        {
            _services = services
                ?? throw new ArgumentNullException(nameof(services));
            _sharedServices =
                services.GetService<ISharedServiceProvider>();
        }

        public TService Get<TService>() where TService : class
        {
            return TryGet<TService>()
                   ?? throw new InvalidOperationException(
                       $"Service '{typeof(TService).Name}' is not available.");
        }

        public TService TryGet<TService>() where TService : class
        {
            return _sharedServices?.GetService(typeof(TService)) as TService
                   ?? _services.GetService<TService>();
        }
    }

    internal sealed class ServiceHealthDebugPageProvider :
        IDebugPageProvider
    {
        private readonly ServiceProbe[] _probes;

        public string Id => "service-health";
        public string DisplayName => "Health";
        public int Order => 1;

        public ServiceHealthDebugPageProvider(IServiceProvider services)
        {
            DebugServiceAccessor accessor =
                new DebugServiceAccessor(services);

            _probes = new[]
            {
                Probe<IEventBus>("Core", "Event Bus", accessor),
                Probe<IClock>("Core", "Clock", accessor),
                Probe<IGameClock>("Core", "Game Clock", accessor),
                Probe<IObjectPoolFactory>("Core", "Object Pool Factory", accessor),
                Probe<IResourceService>("Core", "Resource Service", accessor),
                Probe<IUnityResourceService>("Core", "Unity Resources", accessor),
                Probe<IMainThreadDispatcher>("Core", "Main Thread", accessor),
                Probe<UnityArchitect.Systems.Logging.ILogger>(
                    "Core",
                    "Logger",
                    accessor),
                Probe<IUnityLifecycle>("Core", "Unity Lifecycle", accessor),
                Probe<IModuleCatalog>("Core", "Module Catalog", accessor),

                Probe<ISaveService>("Persistent", "Save", accessor),
                Probe<IVersionedSaveService>("Persistent", "Versioned Save", accessor),
                Probe<GameSettings>("Persistent", "Settings", accessor),
                Probe<IGameSettingsPersistence>("Persistent", "Settings Persistence", accessor),
                Probe<IFeatureFlagService>("Persistent", "Feature Flags", accessor),
                Probe<IScheduler>("Persistent", "Scheduler", accessor),
                Probe<INetworkStatus>("Persistent", "Network Status", accessor),
                Probe<IRetryExecutor>("Persistent", "Retry Executor", accessor),
                Probe<ILocalizationService>("Persistent", "Localization", accessor),
                Probe<IUnityGameObjectPoolService>("Persistent", "GameObject Pool", accessor),
                Probe<IAudioService>("Persistent", "Audio", accessor),

                Probe<ISceneService>("Presentation", "Scene Service", accessor),
                Probe<ITransitionService>("Presentation", "Transition", accessor),
                Probe<IInputService>("Presentation", "Input", accessor)
            };
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder =
                new DebugPageBuilder(Id, DisplayName)
                    .Header("Overall")
                    .Value("Status", GetOverallStatus)
                    .Value("Ready / Total", GetReadyCount);

            string category = null;
            for (int index = 0; index < _probes.Length; index++)
            {
                ServiceProbe probe = _probes[index];
                if (!string.Equals(
                        category,
                        probe.Category,
                        StringComparison.Ordinal))
                {
                    category = probe.Category;
                    builder.Header(category);
                }

                ServiceProbe captured = probe;
                builder.Value(captured.DisplayName, captured.GetStatus);
            }

            return builder.Build();
        }

        private string GetOverallStatus()
        {
            for (int index = 0; index < _probes.Length; index++)
            {
                if (!_probes[index].IsAvailable())
                {
                    return "DEGRADED";
                }
            }

            return "READY";
        }

        private string GetReadyCount()
        {
            int ready = 0;
            for (int index = 0; index < _probes.Length; index++)
            {
                if (_probes[index].IsAvailable())
                {
                    ready++;
                }
            }

            return $"{ready} / {_probes.Length}";
        }

        private static ServiceProbe Probe<TService>(
            string category,
            string displayName,
            DebugServiceAccessor accessor)
            where TService : class
        {
            return new ServiceProbe(
                category,
                displayName,
                typeof(TService),
                () => accessor.TryGet<TService>() != null);
        }

        private sealed class ServiceProbe
        {
            private readonly Type _serviceType;
            private readonly Func<bool> _isAvailable;

            public string Category { get; }
            public string DisplayName { get; }

            public ServiceProbe(
                string category,
                string displayName,
                Type serviceType,
                Func<bool> isAvailable)
            {
                Category = category;
                DisplayName = displayName;
                _serviceType = serviceType;
                _isAvailable = isAvailable;
            }

            public bool IsAvailable()
            {
                try
                {
                    return _isAvailable();
                }
                catch
                {
                    return false;
                }
            }

            public string GetStatus()
            {
                try
                {
                    return _isAvailable()
                        ? $"READY · {_serviceType.Name}"
                        : $"MISSING · {_serviceType.Name}";
                }
                catch (Exception exception)
                {
                    return $"ERROR · {exception.GetType().Name}: {exception.Message}";
                }
            }
        }
    }

    internal sealed class ModuleDebugPageProvider : IDebugPageProvider
    {
        private readonly IModuleCatalog _catalog;

        public string Id => "modules";
        public string DisplayName => "Modules";
        public int Order => 3;

        public ModuleDebugPageProvider(IServiceProvider services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _catalog = services.GetRequiredService<IModuleCatalog>();
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder =
                new DebugPageBuilder(Id, DisplayName)
                    .Header("Resolved Composition")
                    .Value("Module Count", () => _catalog.Modules.Count.ToString())
                    .Value("Dependency State", ValidateDependencies);

            for (int index = 0; index < _catalog.Modules.Count; index++)
            {
                ModuleRegistration registration = _catalog.Modules[index];
                ModuleRegistration captured = registration;
                builder.Value(
                    $"#{registration.Order + 1:00} {registration.ModuleType.Name}",
                    () => GetDependencySummary(captured));
            }

            return builder.Build();
        }

        private string ValidateDependencies()
        {
            for (int moduleIndex = 0;
                 moduleIndex < _catalog.Modules.Count;
                 moduleIndex++)
            {
                ModuleRegistration module = _catalog.Modules[moduleIndex];

                for (int dependencyIndex = 0;
                     dependencyIndex < module.Dependencies.Count;
                     dependencyIndex++)
                {
                    Type dependency = module.Dependencies[dependencyIndex];
                    if (!_catalog.Contains(dependency))
                    {
                        return $"MISSING · {module.ModuleType.Name} → {dependency.Name}";
                    }
                }
            }

            return "VALID";
        }

        private static string GetDependencySummary(
            ModuleRegistration registration)
        {
            if (registration.Dependencies.Count == 0)
            {
                return "No dependencies";
            }

            string[] names = new string[registration.Dependencies.Count];
            for (int index = 0;
                 index < registration.Dependencies.Count;
                 index++)
            {
                names[index] = registration.Dependencies[index].Name;
            }

            return "Depends on: " + string.Join(", ", names);
        }
    }

    // Read-only projection of the startup timeline for the runtime debug UI.
    public sealed class StartupDebugPageProvider : IDebugPageProvider
    {
        private const int VisibleStepCount = 10;
        private readonly IGameFlowDiagnostics _diagnostics;
        private readonly IGameFlowProgress _progress;

        public string Id => "startup";
        public string DisplayName => "Startup";
        public int Order => 2;

        public StartupDebugPageProvider(
            IGameFlowDiagnostics diagnostics,
            IGameFlowProgress progress)
        {
            _diagnostics = diagnostics
                ?? throw new ArgumentNullException(nameof(diagnostics));
            _progress = progress
                ?? throw new ArgumentNullException(nameof(progress));
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder =
                new DebugPageBuilder(Id, DisplayName)
                    .Header("Game Flow")
                    .Value("State", GetState)
                    .Value("Started UTC", GetStartedAt)
                    .Value("Total Duration", GetDuration)
                    .Value("Overall Progress", GetOverallProgress)
                    .Value("Current Operation", GetCurrentOperation)
                    .Value("Progress Message", GetProgressMessage)
                    .Value("Attempts", GetAttemptSummary)
                    .Value("Last Error", GetLastError)
                    .Header("Recent Step Attempts");

            for (int index = 0; index < VisibleStepCount; index++)
            {
                int recentIndex = index;
                builder.Value(
                    $"#{index + 1}",
                    () => GetRecentStep(recentIndex));
            }

            return builder.Build();
        }

        private string GetState()
        {
            return _diagnostics.GetSnapshot().State.ToString();
        }

        private string GetStartedAt()
        {
            DateTimeOffset? value =
                _diagnostics.GetSnapshot().StartedAtUtc;

            return value.HasValue
                ? value.Value.ToString("O")
                : "Not started";
        }

        private string GetDuration()
        {
            return $"{_diagnostics.GetSnapshot().Duration.TotalSeconds:0.000}s";
        }

        private string GetAttemptSummary()
        {
            GameFlowDiagnosticsSnapshot snapshot =
                _diagnostics.GetSnapshot();

            int succeeded = 0;
            int failed = 0;
            int cancelled = 0;

            for (int index = 0; index < snapshot.Steps.Count; index++)
            {
                switch (snapshot.Steps[index].State)
                {
                    case GameFlowStepState.Succeeded:
                        succeeded++;
                        break;
                    case GameFlowStepState.Failed:
                        failed++;
                        break;
                    case GameFlowStepState.Cancelled:
                        cancelled++;
                        break;
                }
            }

            return $"All={snapshot.Steps.Count}, OK={succeeded}, " +
                   $"Failed={failed}, Cancelled={cancelled}";
        }

        private string GetOverallProgress()
        {
            return $"{_progress.GetSnapshot().OverallProgress * 100f:0.0}%";
        }

        private string GetCurrentOperation()
        {
            GameFlowProgressSnapshot snapshot = _progress.GetSnapshot();

            return string.IsNullOrWhiteSpace(snapshot.CurrentOperation)
                ? "None"
                : snapshot.CurrentOperation;
        }

        private string GetProgressMessage()
        {
            string message = _progress.GetSnapshot().CurrentMessage;

            return string.IsNullOrWhiteSpace(message)
                ? "None"
                : message;
        }

        private string GetLastError()
        {
            GameFlowDiagnosticsSnapshot snapshot =
                _diagnostics.GetSnapshot();

            if (!string.IsNullOrWhiteSpace(snapshot.Error))
            {
                return FirstLine(snapshot.Error);
            }

            for (int index = snapshot.Steps.Count - 1; index >= 0; index--)
            {
                if (!string.IsNullOrWhiteSpace(snapshot.Steps[index].Error))
                {
                    return snapshot.Steps[index].Error;
                }
            }

            return "None";
        }

        private string GetRecentStep(int recentIndex)
        {
            GameFlowDiagnosticsSnapshot snapshot =
                _diagnostics.GetSnapshot();

            int index = snapshot.Steps.Count - recentIndex - 1;
            if (index < 0)
            {
                return "—";
            }

            GameFlowStepDiagnostic step = snapshot.Steps[index];
            string attempt = step.MaximumAttempts > 1
                ? $" {step.Attempt}/{step.MaximumAttempts}"
                : string.Empty;
            string action = string.IsNullOrWhiteSpace(step.Action)
                ? string.Empty
                : $", {step.Action}";

            return $"{step.PhaseName} / {step.StepName}{attempt}: " +
                   $"{step.State}, {step.Duration.TotalMilliseconds:0}ms" +
                   action;
        }

        private static string FirstLine(string value)
        {
            int newLine = value.IndexOf('\n');
            return newLine < 0
                ? value
                : value.Substring(0, newLine).TrimEnd('\r');
        }
    }

    internal sealed class CoreServicesDebugPageProvider :
        IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly IObjectPool<PoolProbe> _pool;
        private readonly List<PoolProbe> _rented = new List<PoolProbe>();
        private IDisposable _eventSubscription;
        private int _publishedEvents;
        private int _receivedEvents;
        private int _createdObjects;
        private int _destroyedObjects;

        public string Id => "core-services";
        public string DisplayName => "Core";
        public int Order => 5;

        public CoreServicesDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
            _pool = _services.Get<IObjectPoolFactory>().Create(
                () => new PoolProbe(++_createdObjects),
                onDestroy: item => _destroyedObjects++,
                initialCapacity: 2,
                maximumSize: 8);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Event Bus")
                .Value(
                    "All Subscribers",
                    () => _services.Get<IEventBus>().SubscriberCount.ToString())
                .Value("Published Probes", () => _publishedEvents.ToString())
                .Value("Received Probes", () => _receivedEvents.ToString())
                .Button("Subscribe Probe", SubscribeProbeAsync)
                .Button("Publish Probe", PublishProbeAsync)
                .Button("Unsubscribe Probe", UnsubscribeProbeAsync)
                .Header("Clock")
                .Value("UTC", () => _services.Get<IClock>().UtcNow.ToString("O"))
                .Value(
                    "Monotonic Elapsed",
                    () => $"{_services.Get<IClock>().Elapsed.TotalSeconds:0.000}s")
                .Value(
                    "Delta / Unscaled",
                    () =>
                        $"{_services.Get<IGameClock>().DeltaTime:0.0000} / " +
                        $"{_services.Get<IGameClock>().UnscaledDeltaTime:0.0000}")
                .Slider(
                    "Time Scale",
                    0f,
                    2f,
                    () => _services.Get<IGameClock>().TimeScale,
                    value => _services.Get<IGameClock>().SetTimeScale(value))
                .Button(
                    "Pause Game Time",
                    token =>
                    {
                        _services.Get<IGameClock>().Pause();
                        return Task.CompletedTask;
                    })
                .Button(
                    "Resume Game Time",
                    token =>
                    {
                        _services.Get<IGameClock>().Resume();
                        return Task.CompletedTask;
                    })
                .Header("Object Pool")
                .Value("Created / Destroyed", () => $"{_createdObjects} / {_destroyedObjects}")
                .Value("All", () => _pool.CountAll.ToString())
                .Value("Active", () => _pool.CountActive.ToString())
                .Value("Inactive", () => _pool.CountInactive.ToString())
                .Value(
                    "Last Rented Id",
                    () => _rented.Count > 0
                        ? _rented[_rented.Count - 1].Id.ToString()
                        : "None")
                .Button("Rent Object", RentObjectAsync)
                .Button("Return Last Object", ReturnObjectAsync)
                .Button("Clear Inactive Pool", ClearPoolAsync, true)
                .Build();
        }

        private Task SubscribeProbeAsync(CancellationToken token)
        {
            if (_eventSubscription == null)
            {
                _eventSubscription = _services.Get<IEventBus>()
                    .Subscribe<DebugProbeEvent>(message => _receivedEvents++);
            }

            return Task.CompletedTask;
        }

        private Task PublishProbeAsync(CancellationToken token)
        {
            int sequence = ++_publishedEvents;
            _services.Get<IEventBus>().Publish(new DebugProbeEvent(sequence));
            return Task.CompletedTask;
        }

        private Task UnsubscribeProbeAsync(CancellationToken token)
        {
            _eventSubscription?.Dispose();
            _eventSubscription = null;
            return Task.CompletedTask;
        }

        private Task RentObjectAsync(CancellationToken token)
        {
            _rented.Add(_pool.Rent());
            return Task.CompletedTask;
        }

        private Task ReturnObjectAsync(CancellationToken token)
        {
            if (_rented.Count == 0)
            {
                throw new InvalidOperationException("No rented object to return.");
            }

            int lastIndex = _rented.Count - 1;
            PoolProbe item = _rented[lastIndex];
            _rented.RemoveAt(lastIndex);
            _pool.Return(item);
            return Task.CompletedTask;
        }

        private Task ClearPoolAsync(CancellationToken token)
        {
            _pool.Clear();
            return Task.CompletedTask;
        }

        private sealed class PoolProbe
        {
            public int Id { get; }

            public PoolProbe(int id)
            {
                Id = id;
            }
        }

        private readonly struct DebugProbeEvent
        {
            public int Sequence { get; }

            public DebugProbeEvent(int sequence)
            {
                Sequence = sequence;
            }
        }
    }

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

    internal sealed class ApplicationDebugPageProvider :
        IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private bool _hasFocus = Application.isFocused;
        private bool _isPaused;

        public string Id => "application";
        public string DisplayName => "App";
        public int Order => 0;

        public ApplicationDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);

            IUnityLifecycle lifecycle = _services.TryGet<IUnityLifecycle>();

            if (lifecycle != null)
            {
                lifecycle.FocusChanged += hasFocus => _hasFocus = hasFocus;
                lifecycle.PauseChanged += isPaused => _isPaused = isPaused;
            }
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Application")
                .Value("Platform", () => Application.platform.ToString())
                .Value("Version", () => Application.version)
                .Value("Unity", () => Application.unityVersion)
                .Value("Development Build", () => Debug.isDebugBuild.ToString())
                .Value("Target FPS", () => Application.targetFrameRate.ToString())
                .Value("Focused", () => _hasFocus.ToString())
                .Value("Paused", () => _isPaused.ToString())
                .Value("Uptime", () => $"{Time.realtimeSinceStartupAsDouble:0.0}s")
                .Header("Device")
                .Value("Model", () => SystemInfo.deviceModel)
                .Value("OS", () => SystemInfo.operatingSystem)
                .Value("CPU", () => $"{SystemInfo.processorType} ({SystemInfo.processorCount})")
                .Value("RAM", () => $"{SystemInfo.systemMemorySize} MB")
                .Value("Graphics", () => SystemInfo.graphicsDeviceName)
                .Value("Resolution", () => $"{Screen.width} × {Screen.height} @ {Screen.dpi:0} dpi")
                .Header("Game Flow")
                .Value(
                    "Completed",
                    () => _services.TryGet<IGameFlow>()?.IsCompleted.ToString()
                          ?? "Unavailable")
                .Build();
        }
    }

    internal sealed class SceneDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly SceneCatalog _catalog;

        public string Id => "scene";
        public string DisplayName => "Scenes";
        public int Order => 10;

        public SceneDebugPageProvider(
            IServiceProvider services,
            SceneCatalog catalog)
        {
            _services = new DebugServiceAccessor(services);
            _catalog = catalog
                ?? throw new ArgumentNullException(nameof(catalog));
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder =
                new DebugPageBuilder(Id, DisplayName)
                    .Header("Scene Service");

            for (int index = 0;
                 index < _catalog.Scenes.Count;
                 index++)
            {
                GameScene scene = _catalog.Scenes[index];
                GameScene capturedScene = scene;

                builder
                    .Header($"{scene.Id} ({(scene.Persistent ? "Persistent" : "Transient")})")
                    .Value("Address", () => capturedScene.Address)
                    .Value("Loaded", () => SceneService().IsLoaded(capturedScene).ToString())
                    .Value("Initialized", () => SceneService().IsInitialized(capturedScene).ToString())
                    .Value("Entered", () => SceneService().IsEntered(capturedScene.Id).ToString())
                    .Button(
                        $"Load {scene.Id}",
                        token => SceneService().LoadAsync(
                            capturedScene,
                            cancellationToken: token))
                    .Button(
                        $"Prepare {scene.Id}",
                        token => SceneService().PrepareAsync(
                            capturedScene,
                            false,
                            token))
                    .Button(
                        $"Set {scene.Id} Active",
                        token => SceneService().SetAsActiveSceneAsync(
                            capturedScene,
                            token));

                if (!scene.Persistent)
                {
                    builder.Button(
                        $"Unload {scene.Id}",
                        token => SceneService().UnloadAsync(
                            capturedScene,
                            token),
                        true);
                }
            }

            return builder.Build();
        }

        private ISceneService SceneService()
        {
            return _services.Get<ISceneService>();
        }
    }

    internal sealed class SettingsDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;

        public string Id => "settings";
        public string DisplayName => "Settings";
        public int Order => 18;

        public SettingsDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Runtime Values")
                .Slider(
                    "Master Volume",
                    0f,
                    1f,
                    () => Settings().MasterVolume,
                    value => Settings().SetMasterVolume(value))
                .Slider(
                    "Music Volume",
                    0f,
                    1f,
                    () => Settings().MusicVolume,
                    value => Settings().SetMusicVolume(value))
                .Slider(
                    "Sound Volume",
                    0f,
                    1f,
                    () => Settings().SoundVolume,
                    value => Settings().SetSoundVolume(value))
                .Toggle(
                    "Vibration",
                    () => Settings().VibrationEnabled,
                    SetVibrationAsync)
                .Value("Language", () => Settings().LanguageCode)
                .Value("Available Languages", GetAvailableLanguages)
                .Button("Next Language", SelectNextLanguageAsync)
                .Button("Reset Runtime Defaults", ResetDefaultsAsync, true)
                .Header("Persistence")
                .Value("State", GetPersistenceState)
                .Value("Dirty / Writable", GetPersistenceFlags)
                .Value("Last Saved UTC", GetLastSavedAt)
                .Value("Last Error", GetLastError)
                .Button("Save Now", SaveNowAsync)
                .Button("Flush", FlushAsync)
                .Build();
        }

        private GameSettings Settings() =>
            _services.Get<GameSettings>();

        private IGameSettingsPersistence Persistence() =>
            _services.Get<IGameSettingsPersistence>();

        private Task SetVibrationAsync(
            bool enabled,
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Settings().SetVibrationEnabled(enabled);
            return Task.CompletedTask;
        }

        private string GetAvailableLanguages()
        {
            ILocalizationService localization =
                _services.TryGet<ILocalizationService>();
            return localization == null
                ? "Unavailable"
                : string.Join(", ", localization.AvailableLocales);
        }

        private Task SelectNextLanguageAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ILocalizationService localization =
                _services.Get<ILocalizationService>();
            if (localization.AvailableLocales.Count == 0)
            {
                throw new InvalidOperationException(
                    "No localization locales are registered.");
            }

            int current = -1;
            for (int index = 0;
                 index < localization.AvailableLocales.Count;
                 index++)
            {
                if (string.Equals(
                        localization.AvailableLocales[index],
                        Settings().LanguageCode,
                        StringComparison.OrdinalIgnoreCase))
                {
                    current = index;
                    break;
                }
            }

            string next = localization.AvailableLocales[
                (current + 1) % localization.AvailableLocales.Count];
            Settings().SetLanguageCode(next);
            return Task.CompletedTask;
        }

        private Task ResetDefaultsAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Settings().ApplyDefaults();
            return Task.CompletedTask;
        }

        private string GetPersistenceState()
        {
            IGameSettingsPersistence persistence = Persistence();
            return $"{persistence.State} / " +
                   $"{persistence.LastLoadStatus?.ToString() ?? "Not loaded"}";
        }

        private string GetPersistenceFlags()
        {
            IGameSettingsPersistence persistence = Persistence();
            return $"{persistence.IsDirty} / {persistence.CanWrite}";
        }

        private string GetLastSavedAt()
        {
            DateTimeOffset? value = Persistence().LastSavedAtUtc;
            return value.HasValue ? value.Value.ToString("O") : "Never";
        }

        private string GetLastError()
        {
            string error = Persistence().LastError;
            return string.IsNullOrWhiteSpace(error)
                ? "None"
                : error.Split('\n')[0].TrimEnd('\r');
        }

        private Task SaveNowAsync(CancellationToken token)
        {
            return Persistence().SaveNowAsync(token);
        }

        private Task FlushAsync(CancellationToken token)
        {
            return Persistence().FlushAsync(token);
        }
    }

    [Serializable]
    internal sealed class DebugSavePayload
    {
        public string Message;
        public long TimestampUtc;
        public int Sequence;
    }

    internal sealed class SaveDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private string _key = "debug_probe";
        private string _result = "Not executed";
        private int _sequence;
        private bool _migrationRegistered;

        public string Id => "save";
        public string DisplayName => "Save";
        public int Order => 20;

        public SaveDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Save Storage")
                .TextField("Key", () => _key, value => _key = NormalizeKey(value), "debug_probe")
                .Value("Result", () => _result)
                .Button("Exists", CheckExistsAsync)
                .Button("Write Test Payload", WriteAsync)
                .Button("Read Test Payload", ReadAsync)
                .Button("Write Schema 1 Payload", WriteVersionedAsync)
                .Button("Read/Migrate to Schema 1", ReadVersionedAsync)
                .Button("Delete Key", DeleteAsync, true)
                .Button("Delete All Saves", DeleteAllAsync, true)
                .Header("Settings Persistence")
                .Value("State", GetSettingsPersistenceState)
                .Value("Dirty / Writable", GetSettingsPersistenceFlags)
                .Value("Last Saved UTC", GetSettingsLastSaved)
                .Value("Last Error", GetSettingsPersistenceError)
                .Button("Save Settings Now", SaveSettingsNowAsync)
                .Button("Flush Settings", FlushSettingsAsync)
                .Build();
        }

        private async Task CheckExistsAsync(CancellationToken token)
        {
            bool exists = await SaveService().ExistsAsync(RequireKey(), token);
            _result = exists ? "Exists" : "Not found";
        }

        private async Task WriteAsync(CancellationToken token)
        {
            DebugSavePayload payload = new DebugSavePayload
            {
                Message = "Unity Architect debug payload",
                TimestampUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                Sequence = ++_sequence
            };

            await SaveService().SaveAsync(RequireKey(), payload, token);
            _result = $"Saved sequence {payload.Sequence}";
        }

        private async Task ReadAsync(CancellationToken token)
        {
            SaveLoadResult<DebugSavePayload> result =
                await SaveService().TryLoadAsync<DebugSavePayload>(
                    RequireKey(),
                    token);

            _result = result.Status == SaveLoadStatus.Succeeded
                ? $"Loaded #{result.Value.Sequence}: {result.Value.Message}"
                : FormatSaveFailure(result.Status.ToString(), result.Error);
        }

        private async Task WriteVersionedAsync(CancellationToken token)
        {
            EnsureDebugMigration();

            DebugSavePayload payload = new DebugSavePayload
            {
                Message = "Versioned debug payload",
                TimestampUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                Sequence = ++_sequence
            };

            await _services.Get<IVersionedSaveService>().SaveAsync(
                RequireKey(),
                payload,
                1,
                token);

            _result = $"Saved schema 1 sequence {payload.Sequence}";
        }

        private async Task ReadVersionedAsync(CancellationToken token)
        {
            EnsureDebugMigration();

            VersionedSaveLoadResult<DebugSavePayload> result =
                await _services.Get<IVersionedSaveService>()
                    .TryLoadAsync<DebugSavePayload>(
                        RequireKey(),
                        1,
                        token);

            _result = result.Status == VersionedSaveLoadStatus.Succeeded
                ? $"Loaded #{result.Value.Sequence}, stored schema " +
                  $"{result.StoredSchemaVersion}, migrated={result.WasMigrated}"
                : FormatSaveFailure(
                    $"{result.Status} (stored {result.StoredSchemaVersion})",
                    result.Error);
        }

        private async Task DeleteAsync(CancellationToken token)
        {
            await SaveService().DeleteAsync(RequireKey(), token);
            _result = "Deleted";
        }

        private async Task DeleteAllAsync(CancellationToken token)
        {
            await SaveService().DeleteAllAsync(token);
            _result = "All saves deleted";
        }

        private ISaveService SaveService() => _services.Get<ISaveService>();

        private string GetSettingsPersistenceState()
        {
            IGameSettingsPersistence persistence =
                _services.TryGet<IGameSettingsPersistence>();

            return persistence == null
                ? "Unavailable"
                : $"{persistence.State} / " +
                  $"{persistence.LastLoadStatus?.ToString() ?? "Not loaded"}";
        }

        private string GetSettingsPersistenceFlags()
        {
            IGameSettingsPersistence persistence =
                _services.TryGet<IGameSettingsPersistence>();

            return persistence == null
                ? "Unavailable"
                : $"{persistence.IsDirty} / {persistence.CanWrite}";
        }

        private string GetSettingsLastSaved()
        {
            DateTimeOffset? value = _services
                .TryGet<IGameSettingsPersistence>()?
                .LastSavedAtUtc;

            return value.HasValue
                ? value.Value.ToString("O")
                : "Never";
        }

        private string GetSettingsPersistenceError()
        {
            string error = _services
                .TryGet<IGameSettingsPersistence>()?
                .LastError;

            return string.IsNullOrWhiteSpace(error)
                ? "None"
                : error.Split('\n')[0].TrimEnd('\r');
        }

        private Task SaveSettingsNowAsync(CancellationToken token)
        {
            return _services.Get<IGameSettingsPersistence>()
                .SaveNowAsync(token);
        }

        private Task FlushSettingsAsync(CancellationToken token)
        {
            return _services.Get<IGameSettingsPersistence>()
                .FlushAsync(token);
        }

        private void EnsureDebugMigration()
        {
            if (_migrationRegistered)
            {
                return;
            }

            _services.Get<ISaveMigrationRegistry>()
                .Register<DebugSavePayload>(
                    0,
                    1,
                    value => value);

            _migrationRegistered = true;
        }

        private string RequireKey()
        {
            try
            {
                SaveKeyValidator.Validate(_key);
                return _key;
            }
            catch (ArgumentException exception)
            {
                throw new InvalidOperationException(
                    exception.Message,
                    exception);
            }
        }

        private static string FormatSaveFailure(
            string status,
            string error)
        {
            return string.IsNullOrWhiteSpace(error)
                ? status
                : status + ": " + error;
        }

        private static string NormalizeKey(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            char[] buffer = new char[value.Length];
            int count = 0;

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                if (char.IsLetterOrDigit(character) || character == '-' || character == '_')
                {
                    buffer[count++] = character;
                }
            }

            return new string(buffer, 0, count);
        }
    }

    internal sealed class AudioDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private string _audioKey = string.Empty;
        private float _playbackVolume = 1f;
        private float _fadeDuration = 0.25f;
        private bool _loopMusic = true;

        public string Id => "audio";
        public string DisplayName => "Audio";
        public int Order => 30;

        public AudioDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder =
                new DebugPageBuilder(Id, DisplayName)
                    .Header("Audio Service")
                    .Value("Available", () => (_services.TryGet<IAudioService>() != null).ToString())
                    .TextField(
                        "Addressable Key",
                        () => _audioKey,
                        value =>
                            _audioKey =
                                (value ?? string.Empty).Trim())
                    .Header("Playback Options")
                    .Slider(
                        "Playback Volume",
                        0f,
                        1f,
                        () => _playbackVolume,
                        value => _playbackVolume = value)
                    .Slider(
                        "Music Fade Seconds",
                        0f,
                        5f,
                        () => _fadeDuration,
                        value => _fadeDuration = value)
                    .Toggle(
                        "Loop Music",
                        () => _loopMusic,
                        (value, token) =>
                        {
                            _loopMusic = value;
                            return Task.CompletedTask;
                        })
                    .Header("Channel State");

            foreach (AudioChannel channel in Enum.GetValues(typeof(AudioChannel)))
            {
                AudioChannel capturedChannel = channel;
                builder
                    .Slider(
                        $"{channel} Volume",
                        0f,
                        1f,
                        () => AudioServiceOrNull()?.GetVolume(capturedChannel) ?? 0f,
                        value => AudioServiceOrNull()?.SetVolume(capturedChannel, value))
                    .Toggle(
                        $"{channel} Muted",
                        () => AudioServiceOrNull()?.IsMuted(capturedChannel) ?? false,
                        (value, token) =>
                        {
                            AudioService().SetMuted(capturedChannel, value);
                            return Task.CompletedTask;
                        });
            }

            return builder
                .Button(
                    "Play Music",
                    token => AudioService().PlayMusicAsync(
                        RequireAudioKey(),
                        new AudioPlayOptions(
                            _playbackVolume,
                            _fadeDuration,
                            _loopMusic),
                        token))
                .Button(
                    "Play SFX",
                    token => AudioService().PlaySfxAsync(
                        RequireAudioKey(),
                        new AudioPlayOptions(
                            _playbackVolume),
                        token))
                .Button(
                    "Stop Music",
                    token => AudioService().StopMusicAsync(
                        _fadeDuration,
                        token))
                .Build();
        }

        private IAudioService AudioService() => _services.Get<IAudioService>();
        private IAudioService AudioServiceOrNull() => _services.TryGet<IAudioService>();

        private string RequireAudioKey()
        {
            if (string.IsNullOrWhiteSpace(_audioKey))
            {
                throw new InvalidOperationException("Audio key is empty.");
            }

            return _audioKey.Trim();
        }
    }

    internal sealed class ResourceDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly List<IResourceHandle> _handles = new List<IResourceHandle>();
        private readonly List<GameObject> _instances = new List<GameObject>();
        private readonly List<GameObject> _pooledInstances =
            new List<GameObject>();
        private string _key = string.Empty;
        private string _result = "Not executed";

        public string Id => "resource";
        public string DisplayName => "Resources";
        public int Order => 40;

        public ResourceDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Addressables")
                .TextField("Key", () => _key, value => _key = value.Trim())
                .Value("Result", () => _result)
                .Value("Held Handles", () => _handles.Count.ToString())
                .Value("Instances", () => _instances.Count.ToString())
                .Value(
                    "Pool Service Instances",
                    () => _services.Get<IUnityGameObjectPoolService>()
                        .InstanceCount.ToString())
                .Value("Debug Rented Instances", () => _pooledInstances.Count.ToString())
                .Button("Load Object", LoadAsync)
                .Button("Instantiate Prefab", InstantiateAsync)
                .Button("Preload 2 Pooled Prefabs", PreloadPoolAsync)
                .Button("Rent Pooled Prefab", RentPooledAsync)
                .Button("Return Last Pooled Prefab", ReturnPooledAsync)
                .Button("Clear Inactive Pool", ClearInactivePoolAsync, true)
                .Button("Release Handles", ReleaseHandlesAsync, true)
                .Button("Release Instances", ReleaseInstancesAsync, true)
                .Build();
        }

        private async Task LoadAsync(CancellationToken token)
        {
            IResourceHandle<UnityEngine.Object> handle =
                await _services.Get<IResourceService>()
                    .LoadAsync<UnityEngine.Object>(RequireKey(), token);

            _handles.Add(handle);
            _result = $"Loaded {handle.Value?.name ?? handle.Key}";
        }

        private async Task InstantiateAsync(CancellationToken token)
        {
            GameObject instance =
                await _services.Get<IUnityResourceService>()
                    .InstantiateAsync(RequireKey(), cancellationToken: token);

            _instances.Add(instance);
            _result = $"Instantiated {instance.name}";
        }

        private Task ReleaseHandlesAsync(CancellationToken token)
        {
            for (int index = _handles.Count - 1; index >= 0; index--)
            {
                _handles[index]?.Release();
            }

            _handles.Clear();
            _result = "Handles released";
            return Task.CompletedTask;
        }

        private Task ReleaseInstancesAsync(CancellationToken token)
        {
            IUnityResourceService service = _services.Get<IUnityResourceService>();

            for (int index = _instances.Count - 1; index >= 0; index--)
            {
                if (_instances[index] != null)
                {
                    service.ReleaseInstance(_instances[index]);
                }
            }

            _instances.Clear();
            _result = "Instances released";
            return Task.CompletedTask;
        }

        private Task PreloadPoolAsync(CancellationToken token)
        {
            return _services.Get<IUnityGameObjectPoolService>()
                .PreloadAsync(RequireKey(), 2, 8, token);
        }

        private async Task RentPooledAsync(CancellationToken token)
        {
            GameObject instance = await _services
                .Get<IUnityGameObjectPoolService>()
                .RentAsync(RequireKey(), maximumRetained: 8, cancellationToken: token);
            _pooledInstances.Add(instance);
            _result = $"Rented pooled {instance.name}";
        }

        private async Task ReturnPooledAsync(CancellationToken token)
        {
            if (_pooledInstances.Count == 0)
            {
                throw new InvalidOperationException(
                    "No debug pooled instance is currently rented.");
            }

            int lastIndex = _pooledInstances.Count - 1;
            GameObject instance = _pooledInstances[lastIndex];
            _pooledInstances.RemoveAt(lastIndex);
            await _services.Get<IUnityGameObjectPoolService>()
                .ReturnAsync(instance, token);
            _result = "Returned pooled instance";
        }

        private Task ClearInactivePoolAsync(CancellationToken token)
        {
            return _services.Get<IUnityGameObjectPoolService>()
                .ClearInactiveAsync(RequireKey(), token);
        }

        private string RequireKey()
        {
            if (string.IsNullOrWhiteSpace(_key))
            {
                throw new InvalidOperationException("Resource key is empty.");
            }

            return _key.Trim();
        }
    }

    internal sealed class InputDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;

        public string Id => "input";
        public string DisplayName => "Input";
        public int Order => 50;

        public InputDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder = new DebugPageBuilder(Id, DisplayName)
                .Header("Input Service")
                .Value("Available", () => (_services.TryGet<IInputService>() != null).ToString())
                .Value("Map Count", () => (_services.TryGet<IInputService>()?.Maps.Count ?? 0).ToString())
                .Button(
                    "Disable All Maps",
                    token =>
                    {
                        _services.Get<IInputService>().DisableAll();
                        return Task.CompletedTask;
                    },
                    true);

            IInputService inputService = _services.TryGet<IInputService>();

            if (inputService != null)
            {
                for (int index = 0; index < inputService.Maps.Count; index++)
                {
                    IInputMap map = inputService.Maps[index];
                    IInputMap capturedMap = map;

                    builder
                        .Header(map.Id)
                        .Toggle(
                            "Enabled",
                            () => capturedMap.IsEnabled,
                            (value, token) =>
                            {
                                if (value) capturedMap.Enable();
                                else capturedMap.Disable();
                                return Task.CompletedTask;
                            })
                        .Value("Actions", () => capturedMap.Actions.Count.ToString());
                }
            }

            return builder.Build();
        }
    }

    internal sealed class LoggingDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;

        public string Id => "logging";
        public string DisplayName => "Logs";
        public int Order => 60;

        public LoggingDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder = new DebugPageBuilder(Id, DisplayName)
                .Header("Logging")
                .Value(
                    "ILogger Available",
                    () => (_services.TryGet<UnityArchitect.Systems.Logging.ILogger>() != null)
                        .ToString());

            foreach (LogLevel level in Enum.GetValues(typeof(LogLevel)))
            {
                LogLevel capturedLevel = level;
                builder.Button(
                    $"Emit {level}",
                    token =>
                    {
                        UnityArchitect.Systems.Logging.ILogger logger =
                            _services.TryGet<UnityArchitect.Systems.Logging.ILogger>();
                        string message = $"Debug Hub {capturedLevel} probe at {DateTime.Now:T}";

                        if (logger != null) logger.Log(capturedLevel, message);
                        else Debug.Log($"[{capturedLevel}] {message}");

                        return Task.CompletedTask;
                    });
            }

            return builder.Build();
        }
    }
}
