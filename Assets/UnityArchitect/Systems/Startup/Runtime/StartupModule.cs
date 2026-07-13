using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Systems.Startup
{
    public sealed class StartupModule :
        IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        private readonly Func<
            IServiceProvider,
            StartupTaskCollection>
            _coreTasksFactory;

        private readonly Func<
            IServiceProvider,
            StartupTaskCollection>
            _gameTasksFactory;

        public IReadOnlyList<Type> Dependencies =>
            EmptyDependencies;

        public StartupModule(
            Func<IServiceProvider, StartupTaskCollection>
                coreTasksFactory,
            Func<IServiceProvider, StartupTaskCollection>
                gameTasksFactory)
        {
            _coreTasksFactory = coreTasksFactory
                ?? throw new ArgumentNullException(
                    nameof(coreTasksFactory));

            _gameTasksFactory = gameTasksFactory
                ?? throw new ArgumentNullException(
                    nameof(gameTasksFactory));
        }

        public void ConfigureServices(
            ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(
                    nameof(services));
            }

            services.AddSingleton<ICoreStartupService>(
                serviceProvider =>
                {
                    IReadOnlyList<IStartupTask> tasks =
                        BuildTasks(
                            _coreTasksFactory,
                            serviceProvider,
                            "Core");

                    return new CoreStartupService(
                        tasks);
                });

            services.AddSingleton<IGameStartupService>(
                serviceProvider =>
                {
                    IReadOnlyList<IStartupTask> tasks =
                        BuildTasks(
                            _gameTasksFactory,
                            serviceProvider,
                            "Game");

                    return new GameStartupService(
                        tasks);
                });
        }

        private static IReadOnlyList<IStartupTask> BuildTasks(
            Func<IServiceProvider, StartupTaskCollection> factory,
            IServiceProvider serviceProvider,
            string pipelineName)
        {
            if (factory == null)
            {
                throw new ArgumentNullException(
                    nameof(factory));
            }

            if (serviceProvider == null)
            {
                throw new ArgumentNullException(
                    nameof(serviceProvider));
            }

            StartupTaskCollection collection =
                factory(
                    serviceProvider);

            if (collection == null)
            {
                throw new InvalidOperationException(
                    $"{pipelineName} startup task factory returned null.");
            }

            return collection.Build();
        }
    }
}