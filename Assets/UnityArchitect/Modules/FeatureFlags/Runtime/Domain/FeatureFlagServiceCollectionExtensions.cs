using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Systems.FeatureFlags
{
    public static class FeatureFlagServiceCollectionExtensions
    {
        public static ServiceCollection AddFeatureFlags(
            this ServiceCollection services,
            IReadOnlyDictionary<string, bool> defaults = null)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (defaults == null)
            {
                services.AddSingleton<
                    IFeatureFlagService,
                    FeatureFlagService>();
            }
            else
            {
                services.AddSingleton<IFeatureFlagService>(
                    new FeatureFlagService(defaults));
            }

            return services;
        }
    }
}
