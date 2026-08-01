using System;
using System.Collections.Generic;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Systems.Scene
{
    public sealed class SceneModule : IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        private readonly SceneRegistry _registry;

        public IReadOnlyList<Type> Dependencies =>
            EmptyDependencies;

        public SceneModule(
            SceneRegistry registry)
        {
            _registry = registry
                ?? throw new ArgumentNullException(nameof(registry));
        }

        public void ConfigureServices(
            ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _registry.Seal();

            services.AddSingleton(_registry);
            services.AddSingleton<SceneService>();
            services.AddSingleton<ISceneService>(
                serviceProvider =>
                    serviceProvider.GetRequiredService<SceneService>());
            services.AddSingletonToCollection<
                IApplicationShutdownHandler>(
                    serviceProvider =>
                        serviceProvider.GetRequiredService<SceneService>());
        }
    }
}
