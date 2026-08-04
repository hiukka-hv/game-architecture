using System;
using System.Collections.Generic;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Threading;

namespace UnityArchitect.Platforms.Unity.Pooling
{
    public sealed class UnityGameObjectPoolModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(UnityResourceModule),
                typeof(UnityMainThreadModule)
            };

        private readonly UnityApplicationContext _context;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityGameObjectPoolModule(UnityApplicationContext context)
        {
            _context = context
                ?? throw new ArgumentNullException(nameof(context));
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddUnityGameObjectPooling(_context.Host.transform);
            services.AddSingletonToCollection<IApplicationShutdownHandler>(
                provider => provider.GetRequiredService<UnityGameObjectPoolService>());
        }
    }
}
