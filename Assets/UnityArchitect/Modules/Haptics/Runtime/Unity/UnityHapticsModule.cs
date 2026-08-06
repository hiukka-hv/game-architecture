using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Haptics
{
    public sealed class UnityHapticsModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(HapticsModule),
                typeof(UnityMainThreadModule)
            };

        private readonly HapticsConfig _config;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityHapticsModule(HapticsConfig config)
        {
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _config.Validate();

            HapticsOptions options = _config.CreateOptions();
            services.AddSingleton(_config);
            services.AddSingleton(options);
            services.AddSingleton<UnityHapticsProvider>(
                provider => new UnityHapticsProvider(
                    provider.GetRequiredService<IMainThreadDispatcher>(),
                    options));
            services.AddSingleton<IHapticsProvider>(
                provider => provider.GetRequiredService<
                    UnityHapticsProvider>());

            new HapticsModule().ConfigureServices(services);
        }
    }
}
