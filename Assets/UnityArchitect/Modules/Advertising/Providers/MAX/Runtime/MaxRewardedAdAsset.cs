using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    [AdvertisingProviderAd(
        typeof(MaxAdvertisingProviderFactoryAsset))]
    public sealed class MaxRewardedAdAsset :
        RewardedAdAsset,
        IMaxAdvertisingPlacement
    {
        [SerializeField]
        private MaxAdvertisingRetrySettings retry = new();

        public MaxAdvertisingPlacementOptions CreateOptions()
        {
            Validate();
            return MaxAdvertisingPlacementOptions.Create(
                retry,
                PlacementKey);
        }
    }
}
