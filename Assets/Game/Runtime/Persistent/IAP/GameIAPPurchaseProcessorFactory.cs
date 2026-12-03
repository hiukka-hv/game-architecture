using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Platforms.Unity.Save;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Save;

namespace Game.Persistent.IAP
{
    [CreateAssetMenu(
        fileName = "GameIAPPurchaseProcessor",
        menuName = "Game/IAP/Purchase Processor")]
    public sealed class GameIAPPurchaseProcessorFactory :
        UnityIAPPurchaseProcessorFactoryAsset
    {
        [SerializeField]
        private IAPProductReference entitlementProduct;

        [SerializeField, SaveKey]
        private string saveKey = "iap_entitlement";

        public override IIAPPurchaseProcessor CreateProcessor(
            IServiceProvider services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            Validate();
            GameIAPEntitlementRepository repository = services.GetRequiredService<GameIAPEntitlementRepository>();
            return new GameIAPPurchaseProcessor(repository.ProductId, repository);
        }

        internal void RegisterEntitlement(ServiceCollection services)
        {
            services.AddSingleton(provider => CreateRepository(provider.GetRequiredService<IVersionedSaveService>()));
            services.AddSingleton<IGameEntitlement>(
                provider => provider.GetRequiredService<GameIAPEntitlementRepository>());
        }

        internal GameIAPEntitlementRepository CreateRepository(IVersionedSaveService saveService)
        {
            return new GameIAPEntitlementRepository(saveService, saveKey, entitlementProduct.RequireProductId());
        }

        public override void Validate()
        {
            entitlementProduct.RequireProductId();
            SaveKeyValidator.Validate(saveKey);
        }
    }
}
