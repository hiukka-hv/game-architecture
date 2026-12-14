using System;
using System.Collections.Generic;
using Game.ApplicationRouting;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Logging;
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
                    provider.GetRequiredService<ISharedServiceProvider>()));
            services.AddSingletonToCollection<IApplicationShutdownHandler>(
                provider => provider.GetRequiredService<OptionalServicesStartup>());
        }
    }
}
