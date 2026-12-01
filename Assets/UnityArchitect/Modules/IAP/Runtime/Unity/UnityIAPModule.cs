using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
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
            TimeSpan.FromSeconds(IAPConfiguration.DefaultInitializationTimeoutSeconds);
        private static readonly TimeSpan DefaultCallbackTimeout =
            TimeSpan.FromSeconds(IAPConfiguration.DefaultCallbackTimeoutSeconds);

        private readonly IAPCatalog _catalog;
        private readonly UnityIAPPurchaseProcessorFactoryAsset
            _processorFactory;
        private readonly UnityIAPServerVerificationFactoryAsset
            _serverVerificationFactory;
        private readonly TimeSpan _initializationTimeout;
        private readonly TimeSpan _callbackTimeout;
        private readonly TimeSpan? _purchaseWaitTimeout;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityIAPModule(IAPConfiguration configuration)
            : this(
                RequireConfiguration(configuration).Catalog,
                configuration.PurchaseProcessorFactory,
                configuration.UseServerToServerVerification
                    ? configuration.ServerVerificationFactory
                    : null,
                configuration.InitializationTimeout,
                configuration.CallbackTimeout,
                configuration.PurchaseWaitTimeout)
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
                DefaultCallbackTimeout,
                null)
        {
        }

        private UnityIAPModule(
            IAPCatalog catalog,
            UnityIAPPurchaseProcessorFactoryAsset processorFactory,
            UnityIAPServerVerificationFactoryAsset serverVerificationFactory,
            TimeSpan initializationTimeout,
            TimeSpan callbackTimeout,
            TimeSpan? purchaseWaitTimeout)
        {
            _catalog = catalog
                ?? throw new ArgumentNullException(nameof(catalog));
            _processorFactory = processorFactory
                ?? throw new ArgumentNullException(nameof(processorFactory));
            _serverVerificationFactory = serverVerificationFactory;
            _initializationTimeout = initializationTimeout;
            _callbackTimeout = callbackTimeout;
            _purchaseWaitTimeout = purchaseWaitTimeout;
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _catalog.Validate();
            _processorFactory.Validate();
            _serverVerificationFactory?.Validate();

            services.AddSingleton<IIAPProductCatalog>(_catalog);

            if (_serverVerificationFactory == null)
            {
                services.AddSingleton<IIAPPurchaseProcessor>(
                    CreatePurchaseProcessor);
            }
            else
            {
                services.AddSingleton<IIAPPurchaseVerifier>(
                    CreatePurchaseVerifier);
                services.AddSingleton<FulfillmentProcessorLifetime>(
                    provider =>
                        new FulfillmentProcessorLifetime(
                            CreatePurchaseProcessor(provider)));
                services.AddSingleton<IIAPPurchaseProcessor>(
                    provider =>
                        new IAPVerifyingPurchaseProcessor(
                            provider.GetRequiredService<
                                IIAPPurchaseVerifier>(),
                            provider.GetRequiredService<
                                FulfillmentProcessorLifetime>().Processor));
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

            new IAPModule(_purchaseWaitTimeout).ConfigureServices(services);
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

        private IIAPPurchaseProcessor CreatePurchaseProcessor(
            IServiceProvider services)
        {
            IIAPPurchaseProcessor processor =
                _processorFactory.CreateProcessor(services);

            return processor
                ?? throw new InvalidOperationException(
                    $"IAP purchase processor factory " +
                    $"'{_processorFactory.name}' returned no processor.");
        }

        private IIAPPurchaseVerifier CreatePurchaseVerifier(
            IServiceProvider services)
        {
            IIAPPurchaseVerifier verifier =
                _serverVerificationFactory.CreateVerifier(services);

            if (verifier == null)
            {
                throw new InvalidOperationException(
                    $"IAP server verification factory " +
                    $"'{_serverVerificationFactory.name}' returned no " +
                    "verifier.");
            }

#if UNITY_EDITOR
            return new EditorSimulationPurchaseVerifier(verifier);
#else
            return verifier;
#endif
        }

#if UNITY_EDITOR
        private sealed class EditorSimulationPurchaseVerifier :
            IIAPPurchaseVerifier, IDisposable
        {
            private readonly IIAPPurchaseVerifier _inner;
            private int _disposed;

            public EditorSimulationPurchaseVerifier(
                IIAPPurchaseVerifier inner)
            {
                _inner = inner
                    ?? throw new ArgumentNullException(nameof(inner));
            }

            public Task<IAPPurchaseVerificationResult> VerifyAsync(
                IAPPurchaseOrder order,
                CancellationToken cancellationToken = default)
            {
                if (order == null)
                {
                    throw new ArgumentNullException(nameof(order));
                }

                if (Volatile.Read(ref _disposed) != 0)
                {
                    throw new ObjectDisposedException(nameof(EditorSimulationPurchaseVerifier));
                }

                cancellationToken.ThrowIfCancellationRequested();

                if (string.Equals(
                        order.Platform,
                        IAPEditorPurchaseSimulation.Platform,
                        StringComparison.Ordinal))
                {
                    return Task.FromResult(
                        IAPPurchaseVerificationResult.Verified(
                            "Editor simulator order verified locally."));
                }

                return _inner.VerifyAsync(order, cancellationToken);
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0 && _inner is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }
        }
#endif

        private sealed class FulfillmentProcessorLifetime : IDisposable
        {
            public IIAPPurchaseProcessor Processor { get; }

            public FulfillmentProcessorLifetime(
                IIAPPurchaseProcessor processor)
            {
                Processor = processor
                    ?? throw new ArgumentNullException(nameof(processor));
            }

            public void Dispose()
            {
                if (Processor is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }
        }
    }
}
