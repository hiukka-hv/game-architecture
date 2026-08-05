using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/IAP")]
    [DisallowMultipleComponent]
    public sealed class IAPServiceInstaller :
        UnitySceneServiceInstaller
    {
        [SerializeField]
        private IAPCatalog catalog;

        [Tooltip(
            "Project-specific fulfillment. It must verify and grant the " +
            "entitlement idempotently before returning Fulfilled.")]
        [SerializeField]
        private UnityIAPPurchaseProcessorAsset purchaseProcessor;

        protected override void ValidateConfiguration()
        {
            Require(catalog, nameof(catalog)).Validate();
            Require(purchaseProcessor, nameof(purchaseProcessor))
                .Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            new UnityIAPModule(catalog, purchaseProcessor)
                .ConfigureServices(services);
        }
    }
}
