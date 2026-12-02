using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.Platforms.Unity.Scene
{
    /// <summary>
    /// Registers scene loading for Unity from a <see cref="SceneCatalog"/>.
    /// </summary>
    public sealed class UnitySceneModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(SceneModule)
            };

        public IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<UnitySceneServiceRegistry>();

            services.AddSingleton<ISharedServiceProvider>(
                serviceProvider =>
                    serviceProvider.GetRequiredService<
                        UnitySceneServiceRegistry>());

            services.AddSingleton<ISceneLoader>(serviceProvider => new UnityAddressableSceneLoader( serviceProvider));
        }
    }
}
