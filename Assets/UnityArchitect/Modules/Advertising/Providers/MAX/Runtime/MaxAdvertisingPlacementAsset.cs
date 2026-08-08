using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    [CreateAssetMenu(
        fileName = "MAXAdvertisingPlacement",
        menuName = "Unity Architect/Advertising/Placements/MAX")]
    public sealed class MaxAdvertisingPlacementAsset :
        AdvertisingPlacementAsset
    {
        [Header("Ad View")]
        [SerializeField]
        private MaxAdvertisingAdViewPosition position =
            MaxAdvertisingAdViewPosition.BottomCenter;

        [SerializeField]
        private bool adaptiveBanner = true;

        [SerializeField]
        private Color bannerBackgroundColor = Color.black;

        [Header("Bounded Retry")]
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

        internal MaxAdvertisingPlacementOptions CreateOptions()
        {
            Validate();

            return new MaxAdvertisingPlacementOptions(
                position,
                adaptiveBanner,
                bannerBackgroundColor,
                maximumRetryAttempts,
                maximumRetryDelaySeconds);
        }

        protected override void ValidateProviderConfiguration()
        {
            if (!Enum.IsDefined(
                    typeof(MaxAdvertisingAdViewPosition),
                    position))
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

    internal sealed class MaxAdvertisingPlacementOptions
    {
        public MaxSdkBase.AdViewPosition Position { get; }
        public bool AdaptiveBanner { get; }
        public Color BannerBackgroundColor { get; }
        public int MaximumRetryAttempts { get; }
        public double MaximumRetryDelaySeconds { get; }

        public MaxAdvertisingPlacementOptions(
            MaxAdvertisingAdViewPosition position,
            bool adaptiveBanner,
            Color bannerBackgroundColor,
            int maximumRetryAttempts,
            double maximumRetryDelaySeconds)
        {
            Position = (MaxSdkBase.AdViewPosition)(int)position;
            AdaptiveBanner = adaptiveBanner;
            BannerBackgroundColor = bannerBackgroundColor;
            MaximumRetryAttempts = maximumRetryAttempts;
            MaximumRetryDelaySeconds = maximumRetryDelaySeconds;
        }
    }
}
