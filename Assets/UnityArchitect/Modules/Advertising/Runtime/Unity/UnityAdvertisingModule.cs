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
        private readonly AdvertisingConfiguration _configuration;
        private readonly IAdvertisingAccessPolicy _accessPolicy;
        private readonly UnityAdvertisingAccessPolicyFactoryAsset
            _accessPolicyFactory;
        private readonly Func<IServiceProvider,
            IAdvertisingPresentationGuard> _presentationGuardFactory;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityAdvertisingModule(
            AdvertisingConfiguration configuration,
            Func<IServiceProvider, IAdvertisingPresentationGuard>
                presentationGuardFactory = null)
        {
            _configuration = configuration
                ?? throw new ArgumentNullException(nameof(configuration));
            _catalog = configuration.Catalog
                ?? throw new ArgumentException(
                    "Advertising configuration requires a catalog.",
                    nameof(configuration));
            _accessPolicyFactory = configuration.AccessPolicyFactory;
            _accessPolicy = _accessPolicyFactory == null
                ? new AllowAllAdvertisingAccessPolicy()
                : null;
            _presentationGuardFactory = presentationGuardFactory;
        }

        public UnityAdvertisingModule(
            AdvertisingCatalog catalog,
            IAdvertisingAccessPolicy accessPolicy = null,
            UnityAdvertisingAccessPolicyFactoryAsset accessPolicyFactory = null,
            Func<IServiceProvider, IAdvertisingPresentationGuard>
                presentationGuardFactory = null)
        {
            _catalog = catalog
                ?? throw new ArgumentNullException(nameof(catalog));
            _configuration = null;

            if (accessPolicy != null && accessPolicyFactory != null)
            {
                throw new ArgumentException(
                    "Specify either an advertising access policy instance " +
                    "or a policy factory, not both.");
            }

            _accessPolicyFactory = accessPolicyFactory;
            _presentationGuardFactory = presentationGuardFactory;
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

            if (_configuration == null)
            {
                _catalog.Validate();
                _accessPolicyFactory?.Validate(_catalog);
            }
            else
            {
                _configuration.Validate();
            }
            IAdvertisingGateway gateway = CreateGatewayRouter();
            services.AddSingleton<IAdvertisingCatalog>(_catalog);

            services.AddSingleton<IAdvertisingAccessPolicy>(
                CreateAccessPolicy);

            services.AddSingleton<IAdvertisingGateway>(gateway);
            new AdvertisingModule(
                    _presentationGuardFactory,
                    CreateConsentService)
                .ConfigureServices(services);
        }

        private IAdvertisingConsentService CreateConsentService(
            IServiceProvider services)
        {
#if UNITY_EDITOR
            return new DisabledAdvertisingConsentService();
#else
            if (_configuration == null || !_configuration.ConsentEnabled)
            {
                return new DisabledAdvertisingConsentService();
            }

            IAdvertisingConsentService service =
                _configuration.PrimaryConsentProvider.CreateConsentService(
                    services);
            return service
                ?? throw new InvalidOperationException(
                    $"Primary Consent Provider '{_configuration.PrimaryConsentProvider.name}' returned no consent service.");
#endif
        }

        private IAdvertisingAccessPolicy CreateAccessPolicy(
            IServiceProvider services)
        {
            IAdvertisingAccessPolicy globalPolicy =
                _accessPolicyFactory == null
                    ? _accessPolicy
                    : _accessPolicyFactory.CreatePolicy(
                        services,
                        _catalog)
                    ?? throw new InvalidOperationException(
                        $"Advertising access policy factory " +
                        $"'{_accessPolicyFactory.name}' returned no policy.");
            var conditions = new Dictionary<string,
                IReadOnlyList<CatalogAdvertisingAccessPolicy.
                    AdvertisingShowConditionRuntime>>(StringComparer.Ordinal);
            var createdPolicies = new List<IAdvertisingAccessPolicy>();
            bool ownershipTransferred = false;

            try
            {
                for (int placementIndex = 0;
                     placementIndex < _catalog.Placements.Count;
                     placementIndex++)
                {
                    AdvertisingPlacementAsset placement =
                        _catalog.Placements[placementIndex];

                    if (placement.ShowConditions.Count == 0)
                    {
                        continue;
                    }

                    var runtimes = new CatalogAdvertisingAccessPolicy.
                        AdvertisingShowConditionRuntime[
                            placement.ShowConditions.Count];

                    for (int conditionIndex = 0;
                         conditionIndex < placement.ShowConditions.Count;
                         conditionIndex++)
                    {
                        UnityAdvertisingShowCondition condition =
                            placement.ShowConditions[conditionIndex];
                        IAdvertisingAccessPolicy policy =
                            condition.CreatePolicy(services, placement)
                            ?? throw new InvalidOperationException(
                                $"Advertising show condition '{condition.DisplayName}' on placement '{placement.PlacementKey}' returned no runtime policy.");
                        createdPolicies.Add(policy);
                        runtimes[conditionIndex] =
                            new CatalogAdvertisingAccessPolicy.
                                AdvertisingShowConditionRuntime(
                                    condition.DisplayName,
                                    policy);
                    }

                    conditions.Add(placement.PlacementKey, runtimes);
                }

                ownershipTransferred = true;
                IAdvertisingAccessPolicy result =
                    new CatalogAdvertisingAccessPolicy(
                        globalPolicy,
                        conditions);
                createdPolicies.Clear();
                return result;
            }
            catch
            {
                if (!ownershipTransferred)
                {
                    for (int index = createdPolicies.Count - 1;
                         index >= 0;
                         index--)
                    {
                        createdPolicies[index].Dispose();
                    }

                    globalPolicy.Dispose();
                }

                throw;
            }
        }

        private IAdvertisingGateway CreateGatewayRouter()
        {
#if UNITY_EDITOR
            if (!AdvertisingEditorSimulationBridge.TryCreateGateway(
                    _catalog.Placements,
                    out IAdvertisingGateway simulationGateway))
            {
                throw new InvalidOperationException(
                    "Advertising Editor simulator is unavailable. Reimport the Advertising Editor assembly and verify its simulator prefabs.");
            }

            var simulationDefinitions =
                new AdvertisingPlacementDefinition[_catalog.Placements.Count];

            for (int index = 0;
                 index < _catalog.Placements.Count;
                 index++)
            {
                simulationDefinitions[index] =
                    _catalog.Placements[index].CreateDefinition();
            }

            return new AdvertisingGatewayRouter(
                new[]
                {
                    new AdvertisingGatewayRoute(
                        simulationGateway,
                        simulationDefinitions)
                });
#else
            var routes =
                new AdvertisingGatewayRoute[_catalog.Providers.Count];

            for (int providerIndex = 0;
                 providerIndex < _catalog.Providers.Count;
                 providerIndex++)
            {
                UnityAdvertisingProviderFactoryAsset provider =
                    _catalog.Providers[providerIndex];
                var assets = new List<AdvertisingPlacementAsset>(
                    provider.Bindings.Count);

                for (int bindingIndex = 0;
                     bindingIndex < provider.Bindings.Count;
                     bindingIndex++)
                {
                    assets.Add(provider.Bindings[bindingIndex].Placement);
                }

                provider.Validate(assets);
                IAdvertisingGateway gateway = provider.CreateGateway(assets)
                    ?? throw new InvalidOperationException(
                        $"Advertising provider factory '{provider.name}' returned no gateway.");
                if (gateway is
                    IAdvertisingConsentOwnershipAwareGateway consentAware)
                {
                    bool ownsConsent =
                        _configuration != null &&
                        _configuration.ConsentEnabled &&
                        ReferenceEquals(
                            _configuration.PrimaryConsentProvider,
                            provider);
                    consentAware.ConfigureConsentOwnership(ownsConsent);
                }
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
#endif
        }
    }
}
