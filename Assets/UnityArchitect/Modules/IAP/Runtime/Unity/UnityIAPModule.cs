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

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityIAPModule(
            IAPCatalog catalog,
            UnityIAPPurchaseProcessorAsset processor)
        {
            _catalog = catalog
                ?? throw new ArgumentNullException(nameof(catalog));
            _processor = processor
                ?? throw new ArgumentNullException(nameof(processor));
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _catalog.Validate();
            _processor.Validate();

            services.AddSingleton<IIAPProductCatalog>(_catalog);
            services.AddSingleton<IIAPPurchaseProcessor>(_processor);
            services.AddSingleton<UnityIAPStore>();
            services.AddSingleton<IIAPStore>(
                provider =>
                    provider.GetRequiredService<UnityIAPStore>());

            new IAPModule().ConfigureServices(services);
        }
    }
}
