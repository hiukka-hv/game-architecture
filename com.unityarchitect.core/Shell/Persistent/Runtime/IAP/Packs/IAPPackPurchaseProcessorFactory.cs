using System;
using Game.Persistent.Network;
using Game.Rewards;
using Game.Tracking;
using UnityArchitect.Systems.Threading;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Save;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Time;

namespace Game.Persistent.IAP
{
    /// <summary>
    /// Sells the packs of a catalog: purchases are granted as rewards and counted per pack. With a reporter
    /// assigned, every new purchase is also queued for the game's backend. Needs the Rewards services.
    /// </summary>
    [CreateAssetMenu(fileName = "IAPPackPurchaseProcessor", menuName = "Game/IAP/Pack Purchase Processor")]
    public sealed class IAPPackPurchaseProcessorFactory : UnityIAPPurchaseProcessorFactoryAsset,
        IGameIAPServiceContributor
    {
        [SerializeField]
        private IAPPackCatalog catalog;

        [SerializeField, Tooltip("Optional: sends purchases to the game's backend. Leave empty for no reports.")]
        private IAPPurchaseReporterFactoryAsset reporter;

        [SerializeField, SaveKey]
        private string reportQueueSaveKey = "iap_reports";

        public IAPPackCatalog Catalog => catalog;

        public override IIAPPurchaseProcessor CreateProcessor(IServiceProvider services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            Validate();
            IIAPPurchaseProcessor processor =
                new IAPPackPurchaseProcessor(catalog, services.GetRequiredService<RewardService>(),
                    EarnPlacementOf(services), services.GetService<IAPPackClaims>(),
                    productId => ProductTypeOf(services, productId), services.GetService<IAPPackFulfillments>());
            if (reporter == null)
            {
                return processor;
            }

            // The processor is built when the IAP service starts: reports left from an earlier session go out now.
            var queue = services.GetRequiredService<IAPPurchaseReportQueue>();
            queue.FlushInBackground();
            return new ReportingIAPPurchaseProcessor(processor, queue,
                () => services.GetService<IIAPService>()?.Current, services.GetRequiredService<ILogService>());
        }

        private static Func<string, string> EarnPlacementOf(IServiceProvider services) =>
            services.GetService<IapPromotionTracking>() is IapPromotionTracking promotions
                ? promotions.EarnPlacementOf
                : (Func<string, string>)null;

        // Read when an order arrives: the IAP service that builds this processor is not resolved yet.
        private static IAPProductType? ProductTypeOf(IServiceProvider services, string productId) =>
            services.GetService<IIAPService>()?.Current is IAPServiceSnapshot snapshot &&
            snapshot.TryGetProduct(productId, out IAPProductSnapshot product)
                ? product.Type
                : (IAPProductType?)null;

        public void RegisterServices(ServiceCollection services)
        {
            services.AddSingleton(provider => new IAPPackClaims(provider.GetService<IMainThreadDispatcher>()));
            services.AddSingleton(provider => new IAPPackFulfillments(provider.GetService<IMainThreadDispatcher>()));
            services.AddSingleton(catalog);
            services.AddSingletonToCollection<IPlayerProgressDefinitionContributor>(new IAPPackProgressContributor());
            services.AddSingletonToCollection<IRewardHandler>(new IAPPackPurchaseHandler(catalog));
            services.AddSingleton(provider => new IAPPackService(catalog,
                provider.GetRequiredService<GamePlayerProgressService>(), provider.GetRequiredService<IClock>(),
                provider.GetRequiredService<RewardService>(), provider.GetRequiredService<IAPPackClaims>()));
            services.AddSingleton(provider => new IAPPackPurchases(provider.GetRequiredService<IIAPService>(), catalog,
                provider.GetService<IRewardPresentationService>(), provider.GetRequiredService<IAPPackClaims>(),
                provider.GetRequiredService<RewardService>(), EarnPlacementOf(provider)));
            if (reporter != null)
            {
                services.AddSingleton(provider => new IAPPurchaseReportQueue(
                    provider.GetRequiredService<IVersionedSaveService>(), reportQueueSaveKey,
                    reporter.CreateReporter(provider), provider.GetRequiredService<ILogService>()));
                services.AddSingletonToCollection<ISceneServiceLifetime>(provider => new IAPPurchaseReportRetry(
                    provider.GetRequiredService<IAPPurchaseReportQueue>(), provider.GetService<IConnectivityGate>(),
                    provider.GetService<IUnityLifecycle>(), provider.GetRequiredService<ILogService>()));
            }
        }

        public override void Validate()
        {
            if (catalog == null)
            {
                throw new InvalidOperationException($"IAP pack processor '{name}' has no pack catalog.");
            }

            catalog.Validate();
            if (reporter != null)
            {
                reporter.Validate();
                SaveKeyValidator.Validate(reportQueueSaveKey);
            }
        }

#if UNITY_EDITOR
        /// <summary>Builds a factory in memory for tests and tools.</summary>
        public static IAPPackPurchaseProcessorFactory Create(IAPPackCatalog catalog,
            IAPPurchaseReporterFactoryAsset reporter = null)
        {
            var factory = CreateInstance<IAPPackPurchaseProcessorFactory>();
            factory.catalog = catalog;
            factory.reporter = reporter;
            factory.hideFlags = HideFlags.DontSave;
            return factory;
        }
#endif
    }
}
