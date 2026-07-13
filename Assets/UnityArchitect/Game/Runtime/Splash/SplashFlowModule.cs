using System;
using System.Collections.Generic;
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

            services.AddSingleton<SplashFlow>(
                serviceProvider =>
                    new SplashFlow());

            services.AddSingleton<ISplashFlow>(
                serviceProvider =>
                    serviceProvider
                        .GetRequiredService<SplashFlow>());

            services.AddSingleton<ISplashFlowHost>(
                serviceProvider =>
                    serviceProvider
                        .GetRequiredService<SplashFlow>());
        }
    }
}
