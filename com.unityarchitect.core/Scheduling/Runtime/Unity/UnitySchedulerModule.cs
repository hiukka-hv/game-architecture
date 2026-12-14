using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Logging;
using UnityArchitect.Systems.Scheduling;

namespace UnityArchitect.Platforms.Unity.Timing
{
    public sealed class UnitySchedulerModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            Array.AsReadOnly(new[]
            {
                typeof(UnityLifecycleModule),
                typeof(UnityLoggingModule),
                typeof(UnityTimeModule)
            });

        private readonly SchedulerOptions _options;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnitySchedulerModule()
            : this(SchedulerOptions.Default)
        {
        }

        public UnitySchedulerModule(SchedulerOptions options)
        {
            _options = options
                ?? throw new ArgumentNullException(nameof(options));
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddUnityScheduling(_options);
        }
    }
}
