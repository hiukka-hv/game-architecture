using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    public sealed class AdMobAdvertisingPlacementOptions
    {
        public AdMobAdvertisingAdViewPosition Position { get; }
        public bool AdaptiveBanner { get; }
        public AdMobNativeTemplate NativeTemplate { get; }
        public Color NativeBackgroundColor { get; }
        public int MaximumRetryAttempts { get; }
        public double MaximumRetryDelaySeconds { get; }

        public AdMobAdvertisingPlacementOptions(
            AdMobAdvertisingAdViewPosition position,
            bool adaptiveBanner,
            AdMobNativeTemplate nativeTemplate,
            Color nativeBackgroundColor,
            int maximumRetryAttempts,
            double maximumRetryDelaySeconds)
        {
            Position = position;
            AdaptiveBanner = adaptiveBanner;
            NativeTemplate = nativeTemplate;
            NativeBackgroundColor = nativeBackgroundColor;
            MaximumRetryAttempts = maximumRetryAttempts;
            MaximumRetryDelaySeconds = maximumRetryDelaySeconds;
        }

        public static AdMobAdvertisingPlacementOptions Create(
            AdMobAdvertisingRetrySettings retry,
            string placementKey,
            AdMobAdvertisingAdViewPosition position =
                AdMobAdvertisingAdViewPosition.Bottom,
            bool adaptiveBanner = true,
            AdMobNativeTemplate nativeTemplate = AdMobNativeTemplate.Small,
            Color? nativeBackgroundColor = null)
        {
            retry = retry ?? throw new InvalidOperationException(
                $"AdMob placement '{placementKey}' retry settings are missing.");
            retry.Validate(placementKey);

            return new AdMobAdvertisingPlacementOptions(
                position,
                adaptiveBanner,
                nativeTemplate,
                nativeBackgroundColor ?? Color.white,
                retry.MaximumRetryAttempts,
                retry.MaximumRetryDelaySeconds);
        }
    }
}
