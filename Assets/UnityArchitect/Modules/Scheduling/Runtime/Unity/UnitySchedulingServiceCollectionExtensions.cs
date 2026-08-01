using System;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Scheduling;

namespace UnityArchitect.Platforms.Unity.Timing
{
    public static class UnitySchedulingServiceCollectionExtensions
    {
        public static ServiceCollection AddUnityScheduling(
            this ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<UnityScheduler>(
                provider => new UnityScheduler(
                    provider.GetRequiredService<IUnityLifecycle>(),
                    provider.GetRequiredService<ILogger>()));
            services.AddSingleton<IScheduler>(
                provider => provider.GetRequiredService<UnityScheduler>());
            return services;
        }
    }
}
