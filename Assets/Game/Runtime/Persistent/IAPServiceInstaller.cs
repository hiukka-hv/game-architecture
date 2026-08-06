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
            "Project-specific entitlement fulfillment. It must be " +
            "idempotent by transaction/order ID before returning Fulfilled.")]
        [SerializeField]
        private UnityIAPPurchaseProcessorAsset purchaseProcessor;

        [Tooltip(
            "Run the configured server verifier before entitlement " +
            "fulfillment and store confirmation.")]
        [SerializeField]
        private bool useServerToServerVerification;

        [Tooltip(
            "Project backend adapter. It sends store proof to a trusted " +
            "server; never put store credentials or backend secrets here.")]
        [SerializeField]
        private UnityIAPServerVerificationAsset serverVerification;

        protected override void ValidateConfiguration()
        {
            Require(catalog, nameof(catalog)).Validate();
            Require(purchaseProcessor, nameof(purchaseProcessor))
                .Validate();

            if (useServerToServerVerification)
            {
                Require(serverVerification, nameof(serverVerification))
                    .Validate();
            }
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            new UnityIAPModule(
                    catalog,
                    purchaseProcessor,
                    useServerToServerVerification
                        ? serverVerification
                        : null)
                .ConfigureServices(services);
        }
    }
}
