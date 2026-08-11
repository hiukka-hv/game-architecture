using System;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Haptics;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Haptics
{
    public static class UnityHapticsServiceCollectionExtensions
    {
        public static ServiceCollection AddUnityHaptics(
            this ServiceCollection services,
            HapticsConfig config)
        {
            AddUnityHapticsProvider(services, config);
            new HapticsModule().ConfigureServices(services);
            return services;
        }

        internal static ServiceCollection AddUnityHapticsProvider(
            this ServiceCollection services,
            HapticsConfig config)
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

            HapticsOptions options = config.CreateOptions();
            services.AddSingleton(config);
            services.AddSingleton(options);
            services.AddSingleton<UnityHapticsProvider>(
                provider => new UnityHapticsProvider(
                    provider.GetRequiredService<IMainThreadDispatcher>(),
                    options));
            services.AddSingleton<IHapticsProvider>(
                provider => provider.GetRequiredService<
                    UnityHapticsProvider>());

            return services;
        }
    }
}
