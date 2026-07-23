using System;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Logging;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Platforms.Unity.Timing;
using UnityArchitect.Systems.Events;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Pooling;
using UnityArchitect.Systems.Resource;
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
        private LogConfig logConfig;

        protected override void ValidateFeature()
        {
            Require(logConfig, nameof(logConfig));
        }

        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Services.AddSingleton(logConfig);

            builder.Modules.Add(
                new UnityMainThreadModule());

            builder.Modules.Add(
                new UnityLoggingModule(logConfig));

            builder.Modules.Add(
                new UnityLifecycleModule(context));

            builder.Modules.Add(
                new EventModule());

            builder.Modules.Add(
                new TimeModule());

            builder.Modules.Add(
                new UnityTimeModule());

            builder.Modules.Add(
                new PoolingModule());

            builder.Modules.Add(
                new ResourceModule());

            builder.Modules.Add(
                new UnityResourceModule());

            builder.Services.AddSingletonToCollection<
                IApplicationCompositionValidator,
                CoreInfrastructureCompositionValidator>();
        }
    }

    internal sealed class CoreInfrastructureCompositionValidator :
        IApplicationCompositionValidator
    {
        public CoreInfrastructureCompositionValidator(
            IResourceService resourceService,
            IUnityResourceService unityResourceService,
            IMainThreadDispatcher mainThreadDispatcher,
            ILogger logger,
            IUnityLifecycle lifecycle,
            IEventBus eventBus,
            IClock clock,
            IGameClock gameClock,
            IObjectPoolFactory objectPoolFactory)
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

            _ = logger
                ?? throw new ArgumentNullException(
                    nameof(logger));

            _ = lifecycle
                ?? throw new ArgumentNullException(
                    nameof(lifecycle));

            _ = eventBus
                ?? throw new ArgumentNullException(
                    nameof(eventBus));

            _ = clock
                ?? throw new ArgumentNullException(
                    nameof(clock));

            _ = gameClock
                ?? throw new ArgumentNullException(
                    nameof(gameClock));

            _ = objectPoolFactory
                ?? throw new ArgumentNullException(
                    nameof(objectPoolFactory));

        }

        public void Validate()
        {
        }
    }
}
