using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace Game.Loading
{
    public sealed class LoadingFlowModule :
        IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        private readonly LoadingConfig _config;

        public IReadOnlyList<Type> Dependencies =>
            EmptyDependencies;

        public LoadingFlowModule(
            LoadingConfig config)
        {
            _config = config
                ?? throw new ArgumentNullException(
                    nameof(config));
        }

        public void ConfigureServices(
            ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(
                    nameof(services));
            }

            services.AddSingleton<LoadingFlow>(
                serviceProvider =>
                    new LoadingFlow(_config));

            services.AddSingleton<ILoadingFlow>(
                serviceProvider =>
                    serviceProvider
                        .GetRequiredService<LoadingFlow>());

            services.AddSingleton<ILoadingFlowHost>(
                serviceProvider =>
                    serviceProvider
                        .GetRequiredService<LoadingFlow>());
        }
    }
}