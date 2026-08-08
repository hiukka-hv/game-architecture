using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy
{
    public sealed class UnityPrivacyModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(PrivacyModule) };

        private readonly PrivacyConsentCatalog _catalog;
        private readonly UnityPrivacyConsentProviderFactoryAsset
            _providerFactory;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityPrivacyModule(
            PrivacyConsentCatalog catalog,
            UnityPrivacyConsentProviderFactoryAsset providerFactory)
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
            PrivacyConsentProviderFactoryValidation.ValidateCoverage(
                _providerFactory,
                _catalog);

            services.AddSingleton<IPrivacyConsentCatalog>(_catalog);
            services.AddSingleton<IPrivacyConsentProvider>(
                provider =>
                    _providerFactory.CreateProvider(provider, _catalog)
                    ?? throw new InvalidOperationException(
                        $"Privacy consent provider factory " +
                        $"'{_providerFactory.name}' returned no provider."));

            new PrivacyModule().ConfigureServices(services);
        }
    }
}
