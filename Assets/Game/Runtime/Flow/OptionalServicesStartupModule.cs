using System;
using System.Collections.Generic;
using Game.ApplicationRouting;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Logging;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;

namespace Game.Flow
{
    internal sealed class OptionalServicesStartupModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(ApplicationRoutingModule),
                typeof(UnityLoggingModule)
            };

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<OptionalServicesStartup>(
                provider => new OptionalServicesStartup(
                    provider.GetRequiredService<ILogService>(),
                    provider.GetService(typeof(IAnalyticsService)) as
                        IAnalyticsService,
                    provider.GetService(typeof(IAdvertisingService)) as
                        IAdvertisingService,
                    provider.GetService(typeof(IIAPService)) as IIAPService));
            services.AddSingletonToCollection<IApplicationShutdownHandler>(
                provider => provider.GetRequiredService<OptionalServicesStartup>());
            services.AddSingletonToCollection<IApplicationCompositionValidator>(
                provider => new OptionalServicesStartupCompositionValidator(
                    provider.GetRequiredService<OptionalServicesStartup>()));
        }

        private sealed class OptionalServicesStartupCompositionValidator :
            IApplicationCompositionValidator
        {
            internal OptionalServicesStartupCompositionValidator(
                OptionalServicesStartup startup)
            {
                _ = startup ?? throw new ArgumentNullException(nameof(startup));
            }

            public void Validate()
            {
            }
        }
    }
}
