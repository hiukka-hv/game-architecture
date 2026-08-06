using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Entitlements;

namespace UnityArchitect.Platforms.Unity.Entitlements
{
    public sealed class UnityEntitlementModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(EntitlementModule) };

        private readonly EntitlementCatalog _catalog;
        private readonly UnityEntitlementProviderFactoryAsset
            _providerFactory;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityEntitlementModule(
            EntitlementCatalog catalog,
            UnityEntitlementProviderFactoryAsset providerFactory)
        {
            _catalog = catalog
                ?? throw new ArgumentNullException(nameof(catalog));
            _providerFactory = providerFactory
                ?? throw new ArgumentNullException(nameof(providerFactory));
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _catalog.Validate();
            _providerFactory.Validate(_catalog);

            services.AddSingleton<IEntitlementCatalog>(_catalog);
            services.AddSingleton<IEntitlementProvider>(
                provider =>
                    _providerFactory.CreateProvider(provider)
                    ?? throw new InvalidOperationException(
                        $"Entitlement provider factory " +
                        $"'{_providerFactory.name}' returned no provider."));

            new EntitlementModule().ConfigureServices(services);
        }
    }
}
