using System;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Quality;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Quality
{
    public static class UnityQualityServiceCollectionExtensions
    {
        public static ServiceCollection AddUnityQuality(this ServiceCollection services, QualityConfig config)
        {
            AddUnityQualityProvider(services, config);
            new QualityModule().ConfigureServices(services);
            return services;
        }

        internal static ServiceCollection AddUnityQualityProvider(this ServiceCollection services, QualityConfig config)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            config.Validate();
            services.AddSingleton(config);
            services.AddSingleton<UnityQualityProvider>(
                provider => new UnityQualityProvider(
                    provider.GetRequiredService<IMainThreadDispatcher>(),
                    config,
                    provider.GetService(typeof(ILogService)) as ILogService));
            services.AddSingleton<IQualityProvider>(provider => provider.GetRequiredService< UnityQualityProvider>());

            return services;
        }
    }
}
