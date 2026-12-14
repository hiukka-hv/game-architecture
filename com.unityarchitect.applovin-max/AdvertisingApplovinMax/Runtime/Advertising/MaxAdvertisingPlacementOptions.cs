using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    public sealed class MaxAdvertisingPlacementOptions
    {
        public MaxSdkBase.AdViewPosition Position { get; }
        public bool AdaptiveBanner { get; }
        public Color BannerBackgroundColor { get; }
        public int MaximumRetryAttempts { get; }
        public double MaximumRetryDelaySeconds { get; }
        public MaxAdvertisingAdViewRefreshMode AdViewRefreshMode { get; }
        public double CustomAdViewRefreshIntervalSeconds { get; }

        public MaxAdvertisingPlacementOptions(
            MaxAdvertisingAdViewPosition position,
            bool adaptiveBanner,
            Color bannerBackgroundColor,
            int maximumRetryAttempts,
            double maximumRetryDelaySeconds,
            MaxAdvertisingAdViewRefreshMode adViewRefreshMode =
                MaxAdvertisingAdViewRefreshMode.ProviderDefault,
            double customAdViewRefreshIntervalSeconds = 30d)
        {
            Position = (MaxSdkBase.AdViewPosition)(int)position;
            AdaptiveBanner = adaptiveBanner;
            BannerBackgroundColor = bannerBackgroundColor;
            MaximumRetryAttempts = maximumRetryAttempts;
            MaximumRetryDelaySeconds = maximumRetryDelaySeconds;
            AdViewRefreshMode = adViewRefreshMode;
            CustomAdViewRefreshIntervalSeconds =
                customAdViewRefreshIntervalSeconds;
        }

        public static MaxAdvertisingPlacementOptions Create(
            MaxAdvertisingRetrySettings retry,
            string placementKey,
            MaxAdvertisingAdViewPosition position =
                MaxAdvertisingAdViewPosition.BottomCenter,
            bool adaptiveBanner = false,
            Color? bannerBackgroundColor = null,
            MaxAdvertisingAdViewRefreshSettings refresh = null)
        {
            retry = retry ?? throw new InvalidOperationException(
                $"MAX placement '{placementKey}' retry settings are missing.");
            retry.Validate(placementKey);
            refresh?.Validate(placementKey);
            return new MaxAdvertisingPlacementOptions(
                position,
                adaptiveBanner,
                bannerBackgroundColor ?? Color.black,
                retry.MaximumRetryAttempts,
                retry.MaximumRetryDelaySeconds,
                refresh?.Mode ??
                MaxAdvertisingAdViewRefreshMode.ProviderDefault,
                refresh?.CustomIntervalSeconds ?? 30d);
        }

        public static MaxAdvertisingPlacementOptions Default()
        {
            return new MaxAdvertisingPlacementOptions(
                MaxAdvertisingAdViewPosition.BottomCenter,
                true,
                Color.black,
                6,
                64d);
        }
    }
}
