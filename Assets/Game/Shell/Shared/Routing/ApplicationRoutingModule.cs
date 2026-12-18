using System;
using System.Collections.Generic;
using Game.Loading;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Platforms.Unity.Timing;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.Time;
using UnityArchitect.Systems.UINavigation;

namespace Game.ApplicationRouting
{
    internal sealed class ApplicationRoutingModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(UnitySceneModule),
                typeof(UnityGameObjectPoolModule),
                typeof(InputModule),
                typeof(UnityTransitionModule),
                typeof(LoadingFlowModule),
                typeof(UnityTimeModule)
            };

        private readonly ApplicationRoutingConfig _config;

        internal ApplicationRoutingModule(ApplicationRoutingConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _config.Validate();
            services.AddSingleton(_config);
            services.AddSingleton<ApplicationRouteNavigator>(
                provider => new ApplicationRouteNavigator(
                    _config,
                    provider.GetRequiredService<ISceneService>(),
                    provider.GetRequiredService<ITransitionService>(),
                    provider.GetRequiredService<TransitionConfig>(),
                    provider.GetRequiredService<IInputService>(),
                    provider.GetRequiredService<ILoadingFlow>(),
                    provider.GetServices<IApplicationRouteContributor>(),
                    provider.GetRequiredService<ILogService>(),
                    provider.GetRequiredService<IGameClock>(),
                    provider.GetService<IUnityAssetMemory>(),
                    provider.GetServices<IApplicationRouteContentLoader>(),
                    provider.GetService<IUIPopupService>()));
            services.AddSingleton<IApplicationRouteNavigator>(
                provider => provider.GetRequiredService<ApplicationRouteNavigator>());
            services.AddSingleton<IApplicationRouteStartup>(
                provider => provider.GetRequiredService<ApplicationRouteNavigator>());
            services.AddSingleton<IApplicationRouteRestart>(
                provider => provider.GetRequiredService<ApplicationRouteNavigator>());

            services.AddSingletonToCollection<IUnityApplicationShutdownPreparation>(
                provider => provider.GetRequiredService<ApplicationRouteNavigator>());

            // Core shuts collections down in reverse registration order. Register
            // route ownership after the modules used by this Game's route leases.
            services.AddSingletonToCollection<IApplicationShutdownHandler>(
                provider => provider.GetRequiredService<ApplicationRouteNavigator>());
            services.AddSingletonToCollection<IApplicationCompositionValidator>(
                provider => new ApplicationRoutingCompositionValidator(
                    _config,
                    provider.GetRequiredService<IApplicationRouteNavigator>()));
        }

        private sealed class ApplicationRoutingCompositionValidator :
            IApplicationCompositionValidator
        {
            private readonly ApplicationRoutingConfig _config;

            internal ApplicationRoutingCompositionValidator(
                ApplicationRoutingConfig config,
                IApplicationRouteNavigator navigator)
            {
                _config = config ?? throw new ArgumentNullException(nameof(config));
                _ = navigator ?? throw new ArgumentNullException(nameof(navigator));
            }

            public void Validate()
            {
                _config.Validate();
            }
        }
    }
}
