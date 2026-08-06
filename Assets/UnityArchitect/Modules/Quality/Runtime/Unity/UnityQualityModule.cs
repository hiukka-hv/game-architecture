using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.Quality;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Quality
{
    public sealed class UnityQualityModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(QualityModule),
                typeof(UnityMainThreadModule)
            };

        private readonly QualityConfig _config;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityQualityModule(QualityConfig config)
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
            services.AddSingleton(_config);
            services.AddSingleton<UnityQualityProvider>(
                provider => new UnityQualityProvider(
                    provider.GetRequiredService<IMainThreadDispatcher>(),
                    _config));
            services.AddSingleton<IQualityProvider>(
                provider => provider.GetRequiredService<
                    UnityQualityProvider>());

            new QualityModule().ConfigureServices(services);
        }
    }
}
