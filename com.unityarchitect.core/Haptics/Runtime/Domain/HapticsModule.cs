using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Systems.Haptics
{
    /// <summary>Registers the haptics service in the application module collection.</summary>
    public sealed class HapticsModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies = Array.Empty<Type>();

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<HapticsService>(provider => new HapticsService(provider.GetRequiredService<IHapticsProvider>(), provider.GetRequiredService<HapticsOptions>()));

            services.AddSingleton<IHapticsService>(provider => provider.GetRequiredService<HapticsService>());
        }
    }
}
