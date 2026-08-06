using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    public sealed class UnityIAPModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(IAPModule) };

        private readonly IAPCatalog _catalog;
        private readonly UnityIAPPurchaseProcessorAsset _processor;
        private readonly UnityIAPServerVerificationAsset _serverVerification;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityIAPModule(
            IAPCatalog catalog,
            UnityIAPPurchaseProcessorAsset processor,
            UnityIAPServerVerificationAsset serverVerification = null)
        {
            _catalog = catalog
                ?? throw new ArgumentNullException(nameof(catalog));
            _processor = processor
                ?? throw new ArgumentNullException(nameof(processor));
            _serverVerification = serverVerification;
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _catalog.Validate();
            _processor.Validate();
            _serverVerification?.Validate();

            services.AddSingleton<IIAPProductCatalog>(_catalog);

            if (_serverVerification == null)
            {
                services.AddSingleton<IIAPPurchaseProcessor>(_processor);
            }
            else
            {
                services.AddSingleton<IIAPPurchaseVerifier>(
                    _serverVerification);
                services.AddSingleton<IIAPPurchaseProcessor>(
                    new IAPVerifyingPurchaseProcessor(
                        _serverVerification,
                        _processor));
            }

            services.AddSingleton<UnityIAPStore>();
            services.AddSingleton<IIAPStore>(
                provider =>
                    provider.GetRequiredService<UnityIAPStore>());

            new IAPModule().ConfigureServices(services);
        }
    }
}
