using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Privacy;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Privacy
{
    public sealed class UnityPrivacyModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            Array.Empty<Type>();

        private readonly PrivacyConsentCatalog _catalog;
        private readonly UnityPrivacyConsentProviderFactoryAsset
            _providerFactory;
        private readonly bool _consentFlowEnabled;
        private readonly ITrackingPermission _trackingPermission;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityPrivacyModule(PrivacyConfiguration configuration)
        {
            if (configuration == null)
            {
                throw new ArgumentNullException(nameof(configuration));
            }

            configuration.Validate();
            _catalog = configuration.Catalog;
            _providerFactory = configuration.ProviderFactory;
            _consentFlowEnabled = configuration.ConsentFlowEnabled;
            _trackingPermission = CreateTrackingPermission(configuration, Application.platform);
        }

        public UnityPrivacyModule(
            PrivacyConsentCatalog catalog,
            UnityPrivacyConsentProviderFactoryAsset providerFactory)
        {
            _catalog = catalog
                ?? throw new ArgumentNullException(nameof(catalog));
            _providerFactory = providerFactory
                ?? throw new ArgumentNullException(nameof(providerFactory));
            _consentFlowEnabled = true;
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _catalog.Validate();

            if (_consentFlowEnabled)
            {
                _providerFactory.Validate(_catalog);
                PrivacyConsentProviderFactoryValidation.ValidateCoverage(_providerFactory, _catalog);
            }

            services.AddSingleton<IPrivacyConsentCatalog>(_catalog);
            services.AddSingleton<IPrivacyConsentProvider>(
                provider =>
                    (_consentFlowEnabled
                        ? _providerFactory.CreateProvider(provider, _catalog)
                        : new DisabledPrivacyConsentProvider())
                    ?? throw new InvalidOperationException(
                        $"Privacy consent provider factory " +
                        $"'{_providerFactory.name}' returned no provider."));

            if (_trackingPermission != null)
            {
                services.AddSingleton(_trackingPermission);
            }

            new PrivacyModule().ConfigureServices(services);
        }

        internal static ITrackingPermission CreateTrackingPermission(PrivacyConfiguration configuration,
            RuntimePlatform platform)
        {
            return configuration.AskTrackingPermission && platform == RuntimePlatform.IPhonePlayer
                ? new IosTrackingPermission(TimeSpan.FromSeconds(configuration.TrackingPermissionTimeoutSeconds))
                : null;
        }
    }
}
