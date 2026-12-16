using System;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Logging;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Platforms.Unity.Timing;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Pooling;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Scheduling;
using UnityArchitect.Systems.Threading;
using UnityArchitect.Systems.Time;

namespace Game.Bootstrap
{
    [UnityEngine.AddComponentMenu(
        "Unity Architect/Features/Core Infrastructure")]
    [UnityEngine.DisallowMultipleComponent]
    public sealed class CoreInfrastructureFeatureInstaller :
        GameFeatureInstaller
    {
        [UnityEngine.SerializeField]
        [UnityEngine.Min(1)]
        [UnityEngine.Tooltip("Application dispatcher queue capacity. Applied at startup.")]
        private int maximumPendingOperations =
            UnityMainThreadDispatcherOptions.DefaultMaximumPendingOperations;

        [UnityEngine.SerializeField]
        [UnityEngine.Min(1)]
        [UnityEngine.Tooltip("Maximum queued operations per Update. Applied at startup.")]
        private int maximumOperationsPerUpdate =
            UnityMainThreadDispatcherOptions.DefaultMaximumOperationsPerUpdate;

        [UnityEngine.SerializeField]
        [UnityEngine.Tooltip("Cooperative dispatcher budget in milliseconds, greater than 0 and at most 1000.")]
        private double maximumMillisecondsPerUpdate =
            UnityMainThreadDispatcherOptions.DefaultMaximumMillisecondsPerUpdate;

        [UnityEngine.SerializeField]
        [UnityEngine.Min(1)]
        [UnityEngine.Tooltip("Application scheduler callbacks per Update; does not configure scene-scoped schedulers.")]
        private int maxCallbacksPerUpdate = SchedulerOptions.DefaultMaxCallbacksPerUpdate;

        private LogConfig _logConfig;
        private bool _applyReleaseMinimum = true;

        internal void ConfigureLogConfig(LogConfig config, bool applyReleaseMinimum = true)
        {
            _logConfig = config;
            _applyReleaseMinimum = applyReleaseMinimum;
        }

        protected override void ValidateFeature()
        {
            _ = CreateDispatcherOptions();
            _ = new SchedulerOptions(maxCallbacksPerUpdate);
        }

        private UnityMainThreadDispatcherOptions CreateDispatcherOptions()
        {
            return new UnityMainThreadDispatcherOptions(
                maximumPendingOperations,
                maximumOperationsPerUpdate,
                maximumMillisecondsPerUpdate);
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            if (_logConfig != null)
            {
                builder.Services.AddSingleton(_logConfig);
            }

            builder.Modules.Add(
                new UnityMainThreadModule(CreateDispatcherOptions()));

            builder.Modules.Add(
                new UnityLoggingModule(_logConfig, _applyReleaseMinimum));

            builder.Modules.Add(
                new UnityLifecycleModule(context.Host, context.IsValidation));

            builder.Modules.Add(
                new TimeModule());

            builder.Modules.Add(
                new UnityTimeModule());

            builder.Modules.Add(
                new UnitySchedulerModule(new SchedulerOptions(maxCallbacksPerUpdate)));

            builder.Modules.Add(
                new PoolingModule());

            builder.Modules.Add(
                new ResourceModule());

            builder.Modules.Add(
                new UnityResourceModule());

            builder.Modules.Add(
                new UnityGameObjectPoolModule(context.Host.transform));

            builder.Services.AddSingletonToCollection<
                IApplicationCompositionValidator,
                CoreInfrastructureCompositionValidator>();
        }
    }

    internal sealed class CoreInfrastructureCompositionValidator :
        IApplicationCompositionValidator
    {
        // Resolving every core service here fails composition on a missing
        // registration and creates the services on the main thread during
        // application construction, before any startup step uses them.
        public CoreInfrastructureCompositionValidator(
            IResourceService resourceService,
            IUnityResourceService unityResourceService,
            IMainThreadDispatcher mainThreadDispatcher,
            ILogService logging,
            IUnityLifecycle lifecycle,
            IClock clock,
            IGameClock gameClock,
            IObjectPoolFactory objectPoolFactory,
            IScheduler scheduler,
            IUnityGameObjectPoolService unityGameObjectPoolService)
        {
            _ = resourceService
                ?? throw new ArgumentNullException(
                    nameof(resourceService));

            _ = unityResourceService
                ?? throw new ArgumentNullException(
                    nameof(unityResourceService));

            _ = mainThreadDispatcher
                ?? throw new ArgumentNullException(
                    nameof(mainThreadDispatcher));

            _ = logging
                ?? throw new ArgumentNullException(
                    nameof(logging));

            _ = lifecycle
                ?? throw new ArgumentNullException(
                    nameof(lifecycle));

            _ = clock
                ?? throw new ArgumentNullException(
                    nameof(clock));

            _ = gameClock
                ?? throw new ArgumentNullException(
                    nameof(gameClock));

            _ = objectPoolFactory
                ?? throw new ArgumentNullException(
                    nameof(objectPoolFactory));

            _ = scheduler
                ?? throw new ArgumentNullException(nameof(scheduler));

            _ = unityGameObjectPoolService
                ?? throw new ArgumentNullException(
                    nameof(unityGameObjectPoolService));

        }

        public void Validate()
        {
        }
    }
}
