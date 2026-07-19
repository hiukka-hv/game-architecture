using System;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Systems.FeatureFlags
{
    public static class FeatureFlagServiceCollectionExtensions
    {
        public static ServiceCollection AddFeatureFlags(
            this ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<IFeatureFlagService, FeatureFlagService>();
            return services;
        }
    }
}
