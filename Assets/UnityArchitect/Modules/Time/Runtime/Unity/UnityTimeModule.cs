using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Time;

namespace UnityArchitect.Platforms.Unity.Timing
{
    public sealed class UnityTimeModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            Array.AsReadOnly(new[]
            {
                typeof(TimeModule),
                typeof(UnityLifecycleModule)
            });

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<UnityGameClock>(
                provider => new UnityGameClock(
                    provider.GetRequiredService<IUnityLifecycle>()));
            services.AddSingleton<IGameClock>(provider => provider.GetRequiredService<UnityGameClock>());
        }
    }
}
