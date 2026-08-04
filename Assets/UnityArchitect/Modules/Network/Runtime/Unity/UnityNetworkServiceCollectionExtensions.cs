using System;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Network;

namespace UnityArchitect.Platforms.Unity.Network
{
    public static class UnityNetworkServiceCollectionExtensions
    {
        public static ServiceCollection AddUnityNetworkStatus(
            this ServiceCollection services)
        {
            return services.AddUnityNetworkStatus(
                UnityNetworkStatusOptions.Default);
        }

        public static ServiceCollection AddUnityNetworkStatus(
            this ServiceCollection services,
            UnityNetworkStatusOptions options)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            options.GetPollIntervalSeconds();

            services.AddSingleton<UnityNetworkStatus>(
                provider => new UnityNetworkStatus(
                    provider.GetRequiredService<IUnityLifecycle>(),
                    options));
            services.AddSingleton<INetworkStatus>(
                provider => provider.GetRequiredService<UnityNetworkStatus>());
            return services;
        }
    }
}
