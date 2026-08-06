using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Systems.Quality
{
    public sealed class QualityModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            Array.Empty<Type>();

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<QualityService>(
                provider => new QualityService(
                    provider.GetRequiredService<IQualityProvider>()));
            services.AddSingleton<IQualityService>(
                provider => provider.GetRequiredService<QualityService>());
        }
    }
}
