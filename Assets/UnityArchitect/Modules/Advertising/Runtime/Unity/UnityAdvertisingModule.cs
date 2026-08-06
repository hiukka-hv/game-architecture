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
        private readonly UnityAdvertisingAccessPolicyFactoryAsset
            _accessPolicyFactory;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityAdvertisingModule(
            AdvertisingCatalog catalog,
            UnityAdvertisingProviderFactoryAsset providerFactory,
            IAdvertisingAccessPolicy accessPolicy = null,
            UnityAdvertisingAccessPolicyFactoryAsset accessPolicyFactory = null)
        {
            _catalog = catalog
                ?? throw new ArgumentNullException(nameof(catalog));
            _providerFactory = providerFactory
                ?? throw new ArgumentNullException(nameof(providerFactory));

            if (accessPolicy != null && accessPolicyFactory != null)
            {
                throw new ArgumentException(
                    "Specify either an advertising access policy instance " +
                    "or a policy factory, not both.");
            }

            _accessPolicyFactory = accessPolicyFactory;
            _accessPolicy = accessPolicyFactory == null
                ? accessPolicy ?? new AllowAllAdvertisingAccessPolicy()
                : null;
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _catalog.Validate();
            _providerFactory.Validate(_catalog);
            _accessPolicyFactory?.Validate(_catalog);
            IAdvertisingGateway gateway =
                _providerFactory.CreateGateway()
                ?? throw new InvalidOperationException(
                    $"Advertising provider factory '{_providerFactory.name}' returned no gateway.");

            services.AddSingleton<IAdvertisingCatalog>(_catalog);

            if (_accessPolicyFactory == null)
            {
                services.AddSingleton<IAdvertisingAccessPolicy>(
                    _accessPolicy);
            }
            else
            {
                services.AddSingleton<IAdvertisingAccessPolicy>(
                    provider =>
                        _accessPolicyFactory.CreatePolicy(provider)
                        ?? throw new InvalidOperationException(
                            $"Advertising access policy factory " +
                            $"'{_accessPolicyFactory.name}' returned no policy."));
            }

            services.AddSingleton<IAdvertisingGateway>(gateway);
            new AdvertisingModule().ConfigureServices(services);
        }
    }
}
