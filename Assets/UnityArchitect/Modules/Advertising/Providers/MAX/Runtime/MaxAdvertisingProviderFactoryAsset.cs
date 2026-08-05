using System;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    public enum MaxAdvertisingAdViewPosition
    {
        TopLeft = 0,
        TopCenter = 1,
        TopRight = 2,
        Centered = 3,
        CenterLeft = 4,
        CenterRight = 5,
        BottomLeft = 6,
        BottomCenter = 7,
        BottomRight = 8
    }

    [CreateAssetMenu(
        fileName = "MAXAdvertisingProvider",
        menuName = "Unity Architect/Advertising/Providers/MAX")]
    public sealed class MaxAdvertisingProviderFactoryAsset :
        UnityAdvertisingProviderFactoryAsset
    {
        [Header("Ad Views")]
        [SerializeField]
        private MaxAdvertisingAdViewPosition bannerPosition =
            MaxAdvertisingAdViewPosition.BottomCenter;

        [SerializeField]
        private MaxAdvertisingAdViewPosition mediumRectanglePosition =
            MaxAdvertisingAdViewPosition.CenterRight;

        [SerializeField]
        private bool adaptiveBanners = true;

        [SerializeField]
        private Color bannerBackgroundColor = Color.black;

        [Header("Bounded Retry")]
        [Tooltip(
            "Maximum automatic retries after a load failure. Zero disables " +
            "automatic retry; an explicit preload can still try again.")]
        [Min(0)]
        [SerializeField]
        private int maximumRetryAttempts = 6;

        [Tooltip("Upper bound for exponential retry delay in seconds.")]
        [Min(1f)]
        [SerializeField]
        private float maximumRetryDelaySeconds = 64f;

        public override IAdvertisingGateway CreateGateway()
        {
            ValidateOptions();

            return new MaxAdvertisingGateway(
                new MaxAdvertisingGatewayOptions(
                    bannerPosition,
                    mediumRectanglePosition,
                    adaptiveBanners,
                    bannerBackgroundColor,
                    maximumRetryAttempts,
                    maximumRetryDelaySeconds));
        }

        public override void Validate(AdvertisingCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            catalog.Validate();
            ValidateOptions();

            for (int index = 0; index < catalog.Entries.Count; index++)
            {
                AdvertisingPlacementEntry entry = catalog.Entries[index];

                if (entry.Enabled &&
                    string.IsNullOrEmpty(
                        MaxAdvertisingPlacement.SelectAdUnitId(entry)))
                {
                    throw new InvalidOperationException(
                        $"MAX placement '{entry.Id}' has no ad unit ID for " +
                        "the active build platform.");
                }
            }
        }

        private void ValidateOptions()
        {
            if (!Enum.IsDefined(
                    typeof(MaxAdvertisingAdViewPosition),
                    bannerPosition))
            {
                throw new InvalidOperationException(
                    "MAX banner position is unsupported.");
            }

            if (!Enum.IsDefined(
                    typeof(MaxAdvertisingAdViewPosition),
                    mediumRectanglePosition))
            {
                throw new InvalidOperationException(
                    "MAX medium rectangle position is unsupported.");
            }

            if (maximumRetryAttempts < 0)
            {
                throw new InvalidOperationException(
                    "MAX retry attempts cannot be negative.");
            }

            if (float.IsNaN(maximumRetryDelaySeconds) ||
                float.IsInfinity(maximumRetryDelaySeconds) ||
                maximumRetryDelaySeconds < 1f)
            {
                throw new InvalidOperationException(
                    "MAX retry delay must be finite and at least one second.");
            }
        }
    }

    internal sealed class MaxAdvertisingGatewayOptions
    {
        public MaxSdkBase.AdViewPosition BannerPosition { get; }
        public MaxSdkBase.AdViewPosition MediumRectanglePosition { get; }
        public bool AdaptiveBanners { get; }
        public Color BannerBackgroundColor { get; }
        public int MaximumRetryAttempts { get; }
        public double MaximumRetryDelaySeconds { get; }

        public MaxAdvertisingGatewayOptions(
            MaxAdvertisingAdViewPosition bannerPosition,
            MaxAdvertisingAdViewPosition mediumRectanglePosition,
            bool adaptiveBanners,
            Color bannerBackgroundColor,
            int maximumRetryAttempts,
            double maximumRetryDelaySeconds)
        {
            BannerPosition = ConvertPosition(bannerPosition);
            MediumRectanglePosition = ConvertPosition(
                mediumRectanglePosition);
            AdaptiveBanners = adaptiveBanners;
            BannerBackgroundColor = bannerBackgroundColor;
            MaximumRetryAttempts = maximumRetryAttempts;
            MaximumRetryDelaySeconds = maximumRetryDelaySeconds;
        }

        private static MaxSdkBase.AdViewPosition ConvertPosition(
            MaxAdvertisingAdViewPosition position)
        {
            return (MaxSdkBase.AdViewPosition)(int)position;
        }
    }
}
