using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Systems.Save
{
    public sealed class SaveModule : IModule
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

            services.AddSingleton<ISaveService, SaveService>();
            services.AddSingleton<SaveMigrationRegistry>();
            services.AddSingleton<ISaveMigrationRegistry>(
                provider => provider.GetRequiredService<
                    SaveMigrationRegistry>());
            services.AddSingleton<
                IVersionedSaveService,
                VersionedSaveService>();
        }
    }
}
