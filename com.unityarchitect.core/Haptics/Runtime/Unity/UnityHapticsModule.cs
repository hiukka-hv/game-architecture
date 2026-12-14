using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.Haptics;

namespace UnityArchitect.Platforms.Unity.Haptics
{
    /// <summary>Registers the Unity haptics provider and its services.</summary>
    public sealed class UnityHapticsModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            Array.AsReadOnly(new[]
            {
                typeof(HapticsModule),
                typeof(UnityMainThreadModule)
            });

        private readonly HapticsConfig _config;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityHapticsModule(HapticsConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            _config = config;
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddUnityHapticsProvider(_config);
        }
    }
}
