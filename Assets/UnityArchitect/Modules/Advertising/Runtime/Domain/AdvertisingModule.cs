using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingModule : IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        public IReadOnlyList<Type> Dependencies => EmptyDependencies;

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<AdvertisingService>(
                provider =>
                    new AdvertisingService(
                        provider.GetRequiredService<IAdvertisingGateway>(),
                        provider.GetRequiredService<IAdvertisingCatalog>()
                            .Placements,
                        provider.GetRequiredService<
                            IAdvertisingAccessPolicy>()));

            services.AddSingleton<IAdvertisingService>(
                provider =>
                    provider.GetRequiredService<AdvertisingService>());
        }
    }
}
