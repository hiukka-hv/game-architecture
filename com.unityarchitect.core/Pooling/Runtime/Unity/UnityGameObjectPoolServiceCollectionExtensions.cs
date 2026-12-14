using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Pooling
{
    public static class UnityGameObjectPoolServiceCollectionExtensions
    {
        public static ServiceCollection AddUnityGameObjectPooling(this ServiceCollection services, Transform root)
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
                    root,
                    provider.GetService<IUnityLifecycle>(),
                    provider.GetService<ILogService>()));
            services.AddSingleton<IUnityGameObjectPoolService>(
                provider => provider.GetRequiredService<UnityGameObjectPoolService>());
            return services;
        }

        public static ServiceCollection AddSceneScopedUnityGameObjectPooling(
            this ServiceCollection services,
            Transform root)
        {
            services.AddUnityGameObjectPooling(root);
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                provider =>
                    provider.GetRequiredService<UnityGameObjectPoolService>());
            return services;
        }
    }
}
