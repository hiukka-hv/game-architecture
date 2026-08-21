using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.IAP
{
    public sealed class UnityIAPModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(IAPModule),
                typeof(UnityMainThreadModule)
            };

        private static readonly TimeSpan DefaultInitializationTimeout =
            TimeSpan.FromSeconds(60d);
        private static readonly TimeSpan DefaultCallbackTimeout =
            TimeSpan.FromSeconds(30d);

        private readonly IAPCatalog _catalog;
        private readonly UnityIAPPurchaseProcessorAsset _processor;
        private readonly UnityIAPServerVerificationAsset _serverVerification;
        private readonly TimeSpan _initializationTimeout;
        private readonly TimeSpan _callbackTimeout;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityIAPModule(IAPConfiguration configuration)
            : this(
                RequireConfiguration(configuration).Catalog,
                configuration.PurchaseProcessor,
                configuration.UseServerToServerVerification
                    ? configuration.ServerVerification
                    : null,
                configuration.InitializationTimeout,
                configuration.CallbackTimeout)
        {
        }

        public UnityIAPModule(
            IAPCatalog catalog,
            UnityIAPPurchaseProcessorAsset processor,
            UnityIAPServerVerificationAsset serverVerification = null)
            : this(
                catalog,
                processor,
                serverVerification,
                DefaultInitializationTimeout,
                DefaultCallbackTimeout)
        {
        }

        private UnityIAPModule(
            IAPCatalog catalog,
            UnityIAPPurchaseProcessorAsset processor,
            UnityIAPServerVerificationAsset serverVerification,
            TimeSpan initializationTimeout,
            TimeSpan callbackTimeout)
        {
            _catalog = catalog
                ?? throw new ArgumentNullException(nameof(catalog));
            _processor = processor
                ?? throw new ArgumentNullException(nameof(processor));
            _serverVerification = serverVerification;
            _initializationTimeout = initializationTimeout;
            _callbackTimeout = callbackTimeout;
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

            services.AddSingleton<UnityIAPStore>(
                provider =>
                    new UnityIAPStore(
                        provider.GetRequiredService<
                            IMainThreadDispatcher>(),
                        _initializationTimeout,
                        _callbackTimeout));
            services.AddSingleton<IIAPStore>(
                provider =>
                    provider.GetRequiredService<UnityIAPStore>());

            new IAPModule().ConfigureServices(services);
        }

        private static IAPConfiguration RequireConfiguration(
            IAPConfiguration configuration)
        {
            if (configuration == null)
            {
                throw new ArgumentNullException(nameof(configuration));
            }

            configuration.Validate();
            return configuration;
        }
    }
}
