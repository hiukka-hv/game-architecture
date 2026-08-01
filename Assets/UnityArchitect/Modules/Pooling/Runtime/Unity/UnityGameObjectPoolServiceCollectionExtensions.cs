using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Resource
{
    public static class UnityGameObjectPoolServiceCollectionExtensions
    {
        public static ServiceCollection AddUnityGameObjectPooling(
            this ServiceCollection services,
            Transform root)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            services.AddSingleton<UnityGameObjectPoolService>(
                provider => new UnityGameObjectPoolService(
                    provider.GetRequiredService<IUnityResourceService>(),
                    provider.GetRequiredService<IMainThreadDispatcher>(),
                    root));
            services.AddSingleton<IUnityGameObjectPoolService>(
                provider => provider.GetRequiredService<UnityGameObjectPoolService>());
            return services;
        }
    }
}
