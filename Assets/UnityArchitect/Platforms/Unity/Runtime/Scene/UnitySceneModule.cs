using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.Platforms.Unity.Scene
{
    public sealed class UnitySceneModule : IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        public IReadOnlyList<Type> Dependencies =>
            EmptyDependencies;

        public void ConfigureServices(
            ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<
                ISceneLoader,
                UnityAddressableSceneLoader>();
        }
    }
}