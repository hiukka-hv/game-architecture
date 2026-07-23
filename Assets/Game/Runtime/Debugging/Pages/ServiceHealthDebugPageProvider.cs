using System;
using Game.Settings;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Events;
using UnityArchitect.Systems.FeatureFlags;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Localization;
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

}
