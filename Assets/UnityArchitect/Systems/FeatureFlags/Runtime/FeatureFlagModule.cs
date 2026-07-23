using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Systems.FeatureFlags
{
    public sealed class FeatureFlagModule : IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();
        private readonly IReadOnlyDictionary<string, bool> _defaults;

        public IReadOnlyList<Type> Dependencies => EmptyDependencies;

        public FeatureFlagModule()
            : this(null)
        {
        }

        public FeatureFlagModule(
            IReadOnlyDictionary<string, bool> defaults)
        {
            _defaults = defaults;
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddFeatureFlags(_defaults);
        }
    }
}
