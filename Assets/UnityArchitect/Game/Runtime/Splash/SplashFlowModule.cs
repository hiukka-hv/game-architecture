using System;
using System.Collections.Generic;
using Game.Flow;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace Game.Splash
{
    public sealed class SplashFlowModule :
        IModule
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

            SplashFlow flow =
                new SplashFlow();

            services.AddSingleton<ISplashFlow>(
                flow);

            services.AddSingleton<ISplashFlowHost>(
                flow);
        }
    }
}