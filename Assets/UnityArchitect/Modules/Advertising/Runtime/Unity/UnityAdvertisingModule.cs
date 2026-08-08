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
        private readonly IAdvertisingAccessPolicy _accessPolicy;
        private readonly UnityAdvertisingAccessPolicyFactoryAsset
            _accessPolicyFactory;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityAdvertisingModule(
            AdvertisingCatalog catalog,
            IAdvertisingAccessPolicy accessPolicy = null,
            UnityAdvertisingAccessPolicyFactoryAsset accessPolicyFactory = null)
        {
            _catalog = catalog
                ?? throw new ArgumentNullException(nameof(catalog));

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
            _accessPolicyFactory?.Validate(_catalog);
            IAdvertisingGateway gateway = CreateGatewayRouter();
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
                        _accessPolicyFactory.CreatePolicy(
                            provider,
                            _catalog)
                        ?? throw new InvalidOperationException(
                            $"Advertising access policy factory " +
                            $"'{_accessPolicyFactory.name}' returned no policy."));
            }

            services.AddSingleton<IAdvertisingGateway>(gateway);
            new AdvertisingModule().ConfigureServices(services);
        }

        private IAdvertisingGateway CreateGatewayRouter()
        {
            var grouped =
                new Dictionary<UnityAdvertisingProviderFactoryAsset,
                    List<AdvertisingPlacementAsset>>();
            var providerOrder =
                new List<UnityAdvertisingProviderFactoryAsset>();

            for (int index = 0; index < _catalog.Placements.Count; index++)
            {
                AdvertisingPlacementAsset placement =
                    _catalog.Placements[index];
                UnityAdvertisingProviderFactoryAsset provider =
                    placement.ProviderFactory;

                if (!grouped.TryGetValue(
                        provider,
                        out List<AdvertisingPlacementAsset> group))
                {
                    group = new List<AdvertisingPlacementAsset>();
                    grouped.Add(provider, group);
                    providerOrder.Add(provider);
                }

                group.Add(placement);
            }

            var routes = new AdvertisingGatewayRoute[providerOrder.Count];

            for (int providerIndex = 0;
                 providerIndex < providerOrder.Count;
                 providerIndex++)
            {
                UnityAdvertisingProviderFactoryAsset provider =
                    providerOrder[providerIndex];
                List<AdvertisingPlacementAsset> assets = grouped[provider];
                provider.Validate(assets);
                IAdvertisingGateway gateway = provider.CreateGateway(assets)
                    ?? throw new InvalidOperationException(
                        $"Advertising provider factory '{provider.name}' returned no gateway.");
                var definitions =
                    new AdvertisingPlacementDefinition[assets.Count];

                for (int placementIndex = 0;
                     placementIndex < assets.Count;
                     placementIndex++)
                {
                    definitions[placementIndex] =
                        assets[placementIndex].CreateDefinition();
                }

                routes[providerIndex] = new AdvertisingGatewayRoute(
                    gateway,
                    definitions);
            }

            return new AdvertisingGatewayRouter(routes);
        }
    }
}
