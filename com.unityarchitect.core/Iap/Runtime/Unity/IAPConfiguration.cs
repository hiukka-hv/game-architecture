using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.IAP
{
    /// <summary>
    /// Project settings for IAP: catalog, timeouts, processor and verification assets.
    /// </summary>
    [CreateAssetMenu(
        fileName = "IAPConfiguration",
        menuName = "Unity Architect/IAP/Configuration")]
    public sealed class IAPConfiguration : ScriptableObject
    {
        internal const float DefaultInitializationTimeoutSeconds = 60f;
        internal const float DefaultCallbackTimeoutSeconds = 30f;
        private const float DefaultPurchaseWaitTimeoutSeconds = 120f;

        [SerializeField]
        private IAPCatalog catalog;

        [Tooltip(
            "Project-owned factory for runtime fulfillment. The created " +
            "processor must grant and persist each order idempotently " +
            "before returning Fulfilled.")]
        [SerializeField]
        private UnityIAPPurchaseProcessorFactoryAsset purchaseProcessor;

        [Tooltip(
            "Verify store proof with the project backend before fulfillment.")]
        [SerializeField]
        private bool useServerToServerVerification;

        [Tooltip(
            "Optional factory for the project backend adapter. Never store " +
            "credentials or backend secrets in this asset.")]
        [SerializeField]
        private UnityIAPServerVerificationFactoryAsset serverVerification;

        [Header("Store Timeouts")]
        [SerializeField, Min(1f)]
        private float initializationTimeoutSeconds =
            DefaultInitializationTimeoutSeconds;

        [SerializeField, Min(1f)]
        private float callbackTimeoutSeconds =
            DefaultCallbackTimeoutSeconds;

        [Header("Purchase Waiting")]
        [Tooltip("Return Deferred when waiting exceeds the configured duration without cancelling the native transaction.")]
        [SerializeField]
        private bool enablePurchaseWaitTimeout;

        [SerializeField, Min(1f)]
        private float purchaseWaitTimeoutSeconds = DefaultPurchaseWaitTimeoutSeconds;

        public IAPCatalog Catalog => catalog;

        public UnityIAPPurchaseProcessorAsset PurchaseProcessor =>
            purchaseProcessor as UnityIAPPurchaseProcessorAsset;
        public UnityIAPPurchaseProcessorFactoryAsset PurchaseProcessorFactory =>
            purchaseProcessor;
        public bool UseServerToServerVerification =>
            useServerToServerVerification;

        public UnityIAPServerVerificationAsset ServerVerification =>
            serverVerification as UnityIAPServerVerificationAsset;
        public UnityIAPServerVerificationFactoryAsset
            ServerVerificationFactory => serverVerification;
        public TimeSpan InitializationTimeout =>
            TimeSpan.FromSeconds(initializationTimeoutSeconds);
        public TimeSpan CallbackTimeout => TimeSpan.FromSeconds(callbackTimeoutSeconds);
        public bool EnablePurchaseWaitTimeout => enablePurchaseWaitTimeout;
        public TimeSpan? PurchaseWaitTimeout => enablePurchaseWaitTimeout
            ? TimeSpan.FromSeconds(purchaseWaitTimeoutSeconds)
            : (TimeSpan?)null;

        public void Validate()
        {
            if (catalog == null)
            {
                throw new InvalidOperationException(
                    $"IAP configuration '{name}' requires a Catalog.");
            }

            catalog.Validate();

            if (purchaseProcessor == null)
            {
                throw new InvalidOperationException(
                    $"IAP configuration '{name}' requires a project " +
                    "Purchase Processor Factory.");
            }

            purchaseProcessor.Validate();

            if (useServerToServerVerification)
            {
                if (serverVerification == null)
                {
                    throw new InvalidOperationException(
                        $"IAP configuration '{name}' enables server " +
                        "verification but has no Server Verification " +
                        "Factory.");
                }

                serverVerification.Validate();
            }

            ValidateTimeout(initializationTimeoutSeconds, "initialization");
            ValidateTimeout(callbackTimeoutSeconds, "callback");

            if (enablePurchaseWaitTimeout)
            {
                ValidateTimeout(purchaseWaitTimeoutSeconds, "purchase wait");
            }
        }

        private static void ValidateTimeout(float value, string label)
        {
            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value < 1f ||
                value > 300f)
            {
                throw new InvalidOperationException(
                    $"IAP {label} timeout must be between 1 and 300 " +
                    "seconds.");
            }
        }
    }
}
