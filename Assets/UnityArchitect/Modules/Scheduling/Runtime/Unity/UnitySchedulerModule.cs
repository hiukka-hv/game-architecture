using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Logging;

namespace UnityArchitect.Platforms.Unity.Timing
{
    public sealed class UnitySchedulerModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(UnityLifecycleModule),
                typeof(UnityLoggingModule)
            };

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddUnityScheduling();
        }
    }
}
