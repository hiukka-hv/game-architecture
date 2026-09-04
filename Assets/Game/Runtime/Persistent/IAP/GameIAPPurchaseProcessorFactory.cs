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
            IVersionedSaveService saveService = services
                .GetRequiredService<IVersionedSaveService>();
            var repository = new GameIAPEntitlementRepository(
                saveService,
                saveKey);
            return new GameIAPPurchaseProcessor(
                entitlementProduct.RequireProductId(),
                repository);
        }

        public override void Validate()
        {
            entitlementProduct.RequireProductId();
            SaveKeyValidator.Validate(saveKey);
        }
    }
}
