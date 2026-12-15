using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    /// <summary>
    /// Reports purchases to Adjust from the app. Assign it as the purchase reporter when the game does not verify
    /// purchases on its own server; with server verification, assign the game's server reporter instead and let the
    /// server forward revenue to Adjust, so a purchase is never counted twice.
    /// </summary>
    [CreateAssetMenu(fileName = "AdjustPurchaseReporter", menuName = "Unity Architect/Adjust/Purchase Reporter")]
    public sealed class AdjustPurchaseReporterFactoryAsset : IAPPurchaseReporterFactoryAsset
    {
        [SerializeField, Tooltip("Used when no Adjust Services installer is in the scene; the same as the Adjust " +
            "analytics provider's.")]
        private AdjustSettings settings;

        public override IIAPPurchaseReporter CreateReporter(IServiceProvider services)
        {
            AdjustRuntime runtime = AdjustRuntimes.Resolve(services, settings, "The Adjust purchase reporter", out _);
            if (string.IsNullOrWhiteSpace(runtime.Settings.PurchaseEventToken))
            {
                throw new InvalidOperationException(
                    "The Adjust purchase reporter needs a purchase event token in the Adjust settings.");
            }

            return new AdjustPurchaseReporter(runtime, Debug.LogWarning);
        }
    }
}
