using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.Resource;

namespace UnityArchitect.Platforms.Unity.Resource
{
    public sealed class UnityResourceModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(ResourceModule),
                typeof(UnityMainThreadModule)
            };

        public IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        public void ConfigureServices(
            ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<UnityResourceDiagnostics>();

            services.AddSingleton<IUnityResourceDiagnostics>(
                serviceProvider =>
                    serviceProvider.GetRequiredService<
                        UnityResourceDiagnostics>());

            services.AddSingleton<
                IResourceLoader,
                UnityAddressableResourceLoader>();

            services.AddSingleton<
                IUnityResourceService,
                UnityResourceService>();
        }
    }
}
