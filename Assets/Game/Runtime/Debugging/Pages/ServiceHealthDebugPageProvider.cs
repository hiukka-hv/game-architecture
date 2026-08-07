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
using UnityArchitect.Systems.Events;
using UnityArchitect.Systems.FeatureFlags;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Network;
using UnityArchitect.Systems.Pooling;
using UnityArchitect.Systems.Privacy;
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
        private readonly DebugServiceAccessor _accessor;
        private readonly ServiceProbe[] _probes;

        public string Id => "service-health";
        public string DisplayName => "Health";
        public int Order => 1;

        public ServiceHealthDebugPageProvider(IServiceProvider services)
        {
            _accessor =
                new DebugServiceAccessor(services);
            DebugServiceAccessor accessor = _accessor;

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
                Probe<IPrivacyConsentService>(
                    "Persistent",
                    "Privacy Consent",
                    accessor),

                Probe<ISceneService>("Bootstrap", "Scene Service", accessor),
                Probe<ITransitionService>("Bootstrap", "Transition", accessor)
            };
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Service Resolution")
                .Value("Overall", GetOverallStatus)
                .Value("Core", () => GetCategoryStatus("Core"))
                .Value(
                    "Persistent",
                    () => GetCategoryStatus("Persistent"))
                .Value(
                    "Bootstrap",
                    () => GetCategoryStatus("Bootstrap"))
                .Value("Network", GetNetworkStatus)
                .Value("Privacy", GetPrivacyStatus)
                .Build();
        }

        private string GetPrivacyStatus()
        {
            try
            {
                IPrivacyConsentService service =
                    _accessor.TryGet<IPrivacyConsentService>();

                if (service == null)
                {
                    return "UNAVAILABLE";
                }

                PrivacyConsentServiceSnapshot snapshot = service.Current;
                int collectable = 0;

                for (int index = 0; index < snapshot.Records.Count; index++)
                {
                    if (snapshot.Records[index].CanCollect)
                    {
                        collectable++;
                    }
                }

                return $"{snapshot.State.ToString().ToUpperInvariant()} · " +
                       $"{collectable}/{snapshot.Records.Count}";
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
                    _accessor.TryGet<INetworkStatus>();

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
                    ? "READY"
                    : "DEGRADED";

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
                return $"READY · {ready}/{total}";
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

            return $"DEGRADED · {ready}/{total} · {summary}";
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
                () => accessor.TryGet<TService>() != null);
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
