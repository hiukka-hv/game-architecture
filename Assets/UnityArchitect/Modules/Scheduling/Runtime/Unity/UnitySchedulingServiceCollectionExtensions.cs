using System;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Scheduling;
using UnityArchitect.Systems.Time;

namespace UnityArchitect.Platforms.Unity.Timing
{
    public static class UnitySchedulingServiceCollectionExtensions
    {
        public static ServiceCollection AddUnityScheduling(
            this ServiceCollection services,
            SchedulerOptions options = null)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            SchedulerOptions resolvedOptions =
                options ?? SchedulerOptions.Default;

            services.AddSingleton<UnityScheduler>(
                provider => new UnityScheduler(
                    provider.GetRequiredService<IUnityLifecycle>(),
                    provider.GetRequiredService<ILogService>(),
                    provider.GetRequiredService<IGameClock>(),
                    resolvedOptions));
            services.AddSingleton<IScheduler>(
                provider => provider.GetRequiredService<UnityScheduler>());
            return services;
        }
    }
}
