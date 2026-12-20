using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    [Obsolete(
        "Use a concrete MAX ad asset such as MaxBannerAdAsset or MaxRewardedAdAsset.")]
    [AdvertisingProviderAd(
        typeof(MaxAdvertisingProviderFactoryAsset))]
    public sealed class MaxAdvertisingPlacementAsset :
        AdvertisingPlacementAsset,
        IMaxAdvertisingPlacement
    {
        [Header("Ad View")]
        [SerializeField]
        private MaxAdvertisingAdViewPosition position =
            MaxAdvertisingAdViewPosition.BottomCenter;

        [SerializeField]
        private bool adaptiveBanner = true;

        [SerializeField]
        private Color bannerBackgroundColor = Color.black;

        [Header("Retry")]
        [Tooltip("Failed loads retried with a growing delay (1, 2, 4... seconds). After them the placement keeps " +
            "retrying at the maximum delay. 0 turns retries off.")]
        [Min(0)]
        [SerializeField]
        private int maximumRetryAttempts = 6;

        [Min(1f)]
        [SerializeField]
        private float maximumRetryDelaySeconds = 64f;

        public MaxAdvertisingAdViewPosition Position => position;
        public bool AdaptiveBanner => adaptiveBanner;
        public Color BannerBackgroundColor => bannerBackgroundColor;
        public int MaximumRetryAttempts => maximumRetryAttempts;
        public float MaximumRetryDelaySeconds => maximumRetryDelaySeconds;

        public MaxAdvertisingPlacementOptions CreateOptions()
        {
            Validate();

            return new MaxAdvertisingPlacementOptions(
                position,
                adaptiveBanner,
                bannerBackgroundColor,
                maximumRetryAttempts,
                maximumRetryDelaySeconds);
        }

        public override void Validate()
        {
            base.Validate();

            if (!Enum.IsDefined(typeof(MaxAdvertisingAdViewPosition), position))
            {
                throw new InvalidOperationException(
                    $"MAX placement '{Id}' has an unsupported ad view position.");
            }

            if (maximumRetryAttempts < 0)
            {
                throw new InvalidOperationException(
                    $"MAX placement '{Id}' retry attempts cannot be negative.");
            }

            if (float.IsNaN(maximumRetryDelaySeconds) ||
                float.IsInfinity(maximumRetryDelaySeconds) ||
                maximumRetryDelaySeconds < 1f)
            {
                throw new InvalidOperationException(
                    $"MAX placement '{Id}' retry delay must be finite and at least one second.");
            }
        }
    }
}
