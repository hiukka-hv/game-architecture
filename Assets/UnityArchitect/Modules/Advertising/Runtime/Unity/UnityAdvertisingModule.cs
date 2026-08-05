using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    public sealed class UnityAdvertisingModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(AdvertisingModule) };

        private readonly AdvertisingCatalog _catalog;
        private readonly UnityAdvertisingProviderFactoryAsset _providerFactory;
        private readonly IAdvertisingAccessPolicy _accessPolicy;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityAdvertisingModule(
            AdvertisingCatalog catalog,
            UnityAdvertisingProviderFactoryAsset providerFactory,
            IAdvertisingAccessPolicy accessPolicy = null)
        {
            _catalog = catalog
                ?? throw new ArgumentNullException(nameof(catalog));
            _providerFactory = providerFactory
                ?? throw new ArgumentNullException(nameof(providerFactory));
            _accessPolicy = accessPolicy ??
                new AllowAllAdvertisingAccessPolicy();
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _catalog.Validate();
            _providerFactory.Validate(_catalog);
            IAdvertisingGateway gateway =
                _providerFactory.CreateGateway()
                ?? throw new InvalidOperationException(
                    $"Advertising provider factory '{_providerFactory.name}' returned no gateway.");

            services.AddSingleton<IAdvertisingCatalog>(_catalog);
            services.AddSingleton<IAdvertisingAccessPolicy>(_accessPolicy);
            services.AddSingleton<IAdvertisingGateway>(gateway);
            new AdvertisingModule().ConfigureServices(services);
        }
    }
}
