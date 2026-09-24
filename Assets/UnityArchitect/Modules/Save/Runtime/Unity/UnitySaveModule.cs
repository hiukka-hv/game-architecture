using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save
{
    public sealed class UnitySaveModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(SaveModule)
            };

        private readonly SaveConfig _config;

        public IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        public UnitySaveModule(
            SaveConfig config)
        {
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
        }

        public void ConfigureServices(
            ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _config.Validate();

            string directoryPath = _config.ResolveDirectoryPath();

            services.AddSingleton<UnityJsonSaveSerializer>(
                serviceProvider =>
                    new UnityJsonSaveSerializer());

            services.AddSingleton<ISaveSerializer>(
                serviceProvider =>
                    serviceProvider
                        .GetRequiredService<UnityJsonSaveSerializer>());

            services.AddSingleton<UnityFileSaveStorage>(
                serviceProvider =>
                    new UnityFileSaveStorage(
                        directoryPath));

            services.AddSingleton<ISaveStorage>(
                serviceProvider =>
                    serviceProvider
                        .GetRequiredService<UnityFileSaveStorage>());
            services.AddSingleton<ISaveInspection>(
                serviceProvider => serviceProvider.GetRequiredService<UnityFileSaveStorage>());
        }
    }
}
