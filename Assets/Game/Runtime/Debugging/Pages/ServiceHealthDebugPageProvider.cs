using System;
using System.Collections.Generic;
using Game.Settings;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Advertising;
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
        IDebugPageProvider,
        IDebugPageGroupProvider
    {
        private readonly DebugServiceAccessor _accessor;
        private readonly ServiceProbe[] _probes;

        public string Id => "service-health";
        public string DisplayName => "Health";
        public int Order => 1;
        public DebugPageGroup Group => DebugPageGroup.Overview;

        public ServiceHealthDebugPageProvider(
            DebugServiceAccessor services)
        {
            _accessor = services
                ?? throw new ArgumentNullException(nameof(services));
            DebugServiceAccessor accessor = _accessor;

            _probes = new[]
            {
                ApplicationProbe<IClock>("Core", "Clock", accessor),
                ApplicationProbe<IGameClock>("Core", "Game Clock", accessor),
                ApplicationProbe<IObjectPoolFactory>(
                    "Core",
                    "Object Pool Factory",
                    accessor),
                ApplicationProbe<IResourceService>(
                    "Core",
                    "Resource Service",
                    accessor),
                ApplicationProbe<IUnityResourceService>(
                    "Core",
                    "Unity Resources",
                    accessor),
                ApplicationProbe<IMainThreadDispatcher>(
                    "Core",
                    "Main Thread",
                    accessor),
                ApplicationProbe<UnityArchitect.Systems.Logging.ILogService>(
                    "Core",
                    "Logger",
                    accessor),
                ApplicationProbe<IUnityLifecycle>(
                    "Core",
                    "Unity Lifecycle",
                    accessor),
                ApplicationProbe<IModuleCatalog>(
                    "Core",
                    "Module Catalog",
                    accessor),

                SharedProbe<ISaveService>("Persistent", "Save", accessor),
                SharedProbe<IVersionedSaveService>(
                    "Persistent",
                    "Versioned Save",
                    accessor),
                SharedProbe<GameSettings>(
                    "Persistent",
                    "Settings",
                    accessor),
                SharedProbe<IGameSettingsPersistence>(
                    "Persistent",
                    "Settings Persistence",
                    accessor),
                ApplicationProbe<IScheduler>(
                    "Persistent",
                    "Scheduler",
                    accessor),
                SharedProbe<INetworkStatus>(
                    "Persistent",
                    "Network Status",
                    accessor),
                ApplicationProbe<IRetryExecutor>(
                    "Persistent",
                    "Retry Executor",
                    accessor),
                ApplicationProbe<ILocalizationService>(
                    "Persistent",
                    "Localization",
                    accessor),
                ApplicationProbe<IUnityGameObjectPoolService>(
                    "Core",
                    "GameObject Pool",
                    accessor),
                SharedProbe<IAudioService>(
                    "Persistent",
                    "Audio",
                    accessor),
                SharedProbe<IAdvertisingService>(
                    "Persistent",
                    "Advertising",
                    accessor),

                ApplicationProbe<ISceneService>(
                    "Bootstrap",
                    "Scene Service",
                    accessor),
                ApplicationProbe<ITransitionService>(
                    "Bootstrap",
                    "Transition",
                    accessor)
            };
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Service Resolution")
                .Value("Registered services", GetOverallStatus)
                .Value("Meaning", () => "Resolved services, not operational readiness. See provider status below.")
                .Value("Core", () => GetCategoryStatus("Core"))
                .Value(
                    "Persistent",
                    () => GetCategoryStatus("Persistent"))
                .Value(
                    "Bootstrap",
                    () => GetCategoryStatus("Bootstrap"))
                .Value("Network", GetNetworkStatus)
                .Value("Advertising", GetAdvertisingStatus)
                .Build();
        }

        private string GetAdvertisingStatus()
        {
            try
            {
                IAdvertisingService service =
                    _accessor.TryGetShared<IAdvertisingService>();

                if (service == null)
                {
                    return "UNAVAILABLE";
                }

                AdvertisingServiceSnapshot snapshot = service.Current;
                string requestState =
                    snapshot.CanRequestAds
                        ? "REQUESTS ALLOWED"
                        : "REQUESTS BLOCKED";

                return $"{snapshot.State.ToString().ToUpperInvariant()} · " +
                       $"{snapshot.ConsentStatus.ToString().ToUpperInvariant()} · " +
                       requestState;
            }
            catch (Exception exception)
            {
                return $"ERROR · {exception.GetType().Name}";
            }
        }

        private string GetNetworkStatus()
        {
            try
            {
                INetworkStatus status =
                    _accessor.TryGetShared<INetworkStatus>();

                if (status == null)
                {
                    return "UNAVAILABLE";
                }

                string availability =
                    status.HasNetworkInterface
                        ? "INTERFACE AVAILABLE"
                        : "NO INTERFACE";

                return $"{availability} · {status.ConnectionType}";
            }
            catch (Exception exception)
            {
                return $"ERROR · {exception.GetType().Name}";
            }
        }

        private string GetOverallStatus()
        {
            int ready = 0;

            for (int index = 0; index < _probes.Length; index++)
            {
                if (_probes[index].Evaluate().IsReady)
                {
                    ready++;
                }
            }

            string state =
                ready == _probes.Length
                    ? "RESOLVED"
                    : "PARTIALLY RESOLVED";

            return $"{state} · {ready}/{_probes.Length}";
        }

        private string GetCategoryStatus(
            string category)
        {
            int ready = 0;
            int total = 0;
            List<string> failures = null;

            for (int index = 0; index < _probes.Length; index++)
            {
                ServiceProbe probe = _probes[index];
                if (!string.Equals(
                        probe.Category,
                        category,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                total++;

                ServiceProbeResult result =
                    probe.Evaluate();

                if (result.IsReady)
                {
                    ready++;
                    continue;
                }

                if (failures == null)
                {
                    failures = new List<string>();
                }

                failures.Add(
                    result.ErrorType == null
                        ? probe.DisplayName
                        : $"{probe.DisplayName} ({result.ErrorType})");
            }

            if (failures == null)
            {
                return $"RESOLVED · {ready}/{total}";
            }

            const int maximumVisibleFailures = 3;
            int visibleCount =
                Math.Min(
                    failures.Count,
                    maximumVisibleFailures);

            string summary = failures[0];

            for (int index = 1; index < visibleCount; index++)
            {
                summary += $", {failures[index]}";
            }

            if (failures.Count > visibleCount)
            {
                summary +=
                    $", +{failures.Count - visibleCount}";
            }

            return $"MISSING · {ready}/{total} · {summary}";
        }

        private static ServiceProbe ApplicationProbe<TService>(
            string category,
            string displayName,
            DebugServiceAccessor accessor)
            where TService : class
        {
            return new ServiceProbe(
                category,
                displayName,
                () => accessor.TryGetApplication<TService>() != null);
        }

        private static ServiceProbe SharedProbe<TService>(
            string category,
            string displayName,
            DebugServiceAccessor accessor)
            where TService : class
        {
            return new ServiceProbe(
                category,
                displayName,
                () => accessor.TryGetShared<TService>() != null);
        }

        private sealed class ServiceProbe
        {
            private readonly Func<bool> _isAvailable;

            public string Category { get; }
            public string DisplayName { get; }

            public ServiceProbe(
                string category,
                string displayName,
                Func<bool> isAvailable)
            {
                Category =
                    RequireText(category, nameof(category));
                DisplayName =
                    RequireText(displayName, nameof(displayName));
                _isAvailable = isAvailable
                    ?? throw new ArgumentNullException(
                        nameof(isAvailable));
            }

            public ServiceProbeResult Evaluate()
            {
                try
                {
                    return _isAvailable()
                        ? ServiceProbeResult.Ready
                        : ServiceProbeResult.Missing;
                }
                catch (Exception exception)
                {
                    return ServiceProbeResult.Error(
                        exception.GetType().Name);
                }
            }

            private static string RequireText(
                string value,
                string parameterName)
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    throw new ArgumentException(
                        "Value cannot be empty.",
                        parameterName);
                }

                return value.Trim();
            }
        }

        private readonly struct ServiceProbeResult
        {
            public static readonly ServiceProbeResult Ready =
                new ServiceProbeResult(true, null);

            public static readonly ServiceProbeResult Missing =
                new ServiceProbeResult(false, null);

            public bool IsReady { get; }
            public string ErrorType { get; }

            private ServiceProbeResult(
                bool isReady,
                string errorType)
            {
                IsReady = isReady;
                ErrorType = errorType;
            }

            public static ServiceProbeResult Error(
                string errorType)
            {
                return new ServiceProbeResult(
                    false,
                    string.IsNullOrWhiteSpace(errorType)
                        ? "UnknownError"
                        : errorType.Trim());
            }
        }
    }
}
