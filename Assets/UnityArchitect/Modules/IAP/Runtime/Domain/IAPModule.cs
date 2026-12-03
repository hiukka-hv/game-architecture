using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// Registers the IAP service in the dependency container; the store and catalog come from another module.
    /// </summary>
    public sealed class IAPModule : IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        private readonly TimeSpan? _purchaseWaitTimeout;

        public IReadOnlyList<Type> Dependencies => EmptyDependencies;

        public IAPModule() : this(null)
        {
        }

        public IAPModule(TimeSpan? purchaseWaitTimeout)
        {
            IAPService.ValidatePurchaseWaitTimeout(purchaseWaitTimeout);
            _purchaseWaitTimeout = purchaseWaitTimeout;
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<IAPService>(
                provider =>
                    new IAPService(
                        provider.GetRequiredService<IIAPStore>(),
                        provider.GetRequiredService<IIAPPurchaseProcessor>(),
                        provider.GetRequiredService<IIAPProductCatalog>().Products,
                        _purchaseWaitTimeout,
                        provider.GetService<IMainThreadDispatcher>(),
                        provider.GetService<ILogService>()));

            services.AddSingleton<IIAPService>(provider => provider.GetRequiredService<IAPService>());
        }
    }
}
