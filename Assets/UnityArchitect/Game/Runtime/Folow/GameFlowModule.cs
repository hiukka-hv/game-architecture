using System;
using System.Collections.Generic;
using Game.Loading;
using Game.Splash;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.Startup;

namespace Game.Flow
{
    public sealed class GameFlowModule :
        IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(SceneModule),
                typeof(StartupModule),
                typeof(SplashFlowModule),
                typeof(LoadingFlowModule),
                typeof(UnityTransitionModule),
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

            services.AddSingleton<
                IGameFlow,
                GameFlow>();
        }
    }
}
