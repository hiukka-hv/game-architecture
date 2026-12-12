using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Systems.Advertising;
using UnityEngine;

namespace Game.Persistent
{
    /// <summary>
    /// Lets the player remove ad formats. Assign it as the Advertising configuration's access policy factory and list
    /// the formats the remove-ads purchase removes; the Debug sheet can remove any format for one session.
    /// </summary>
    [CreateAssetMenu(fileName = "AdRemovalPolicy", menuName = "Game/Advertising/Ad Removal Policy")]
    public sealed class AdRemovalPolicyFactory : UnityAdvertisingAccessPolicyFactoryAsset
    {
        [Tooltip("Format keys the remove-ads purchase removes, such as banner, interstitial or app_open. Leave " +
            "rewarded out to keep rewarded ads after the purchase.")]
        [SerializeField]
        private List<string> removedByPurchase = new List<string> { "banner", "mrec", "interstitial", "app_open" };

        public IReadOnlyList<string> RemovedByPurchase => removedByPurchase;

        public override IAdvertisingAccessPolicy CreatePolicy(IServiceProvider services, AdvertisingCatalog catalog)
        {
            return new AdRemovalAccessPolicy(services.GetRequiredService<AdRemoval>());
        }

        public override void Validate(AdvertisingCatalog catalog)
        {
            foreach (string key in removedByPurchase)
            {
                AdvertisingFormatDescriptor.RequireKey(key, nameof(removedByPurchase));
            }
        }
    }
}
