using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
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

        private readonly Transform _root;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        /// <summary>Creates the module; pooled instances live under <paramref name="root"/> while inactive.</summary>
        public UnityGameObjectPoolModule(Transform root)
        {
            _root = root != null ? root : throw new ArgumentNullException(nameof(root));
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddUnityGameObjectPooling(_root);
            services.AddSingletonToCollection<IApplicationShutdownHandler>(
                provider => provider.GetRequiredService<UnityGameObjectPoolService>());
        }
    }
}
