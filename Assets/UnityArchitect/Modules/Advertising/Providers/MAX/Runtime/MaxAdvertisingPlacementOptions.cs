using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    public enum MaxAdvertisingAdViewRefreshMode
    {
        ProviderDefault = 0,
        CustomInterval = 1,
        Disabled = 2
    }

    [Serializable]
    public sealed class MaxAdvertisingAdViewRefreshSettings
    {
        public const float MinimumIntervalSeconds = 10f;
        public const float MaximumIntervalSeconds = 120f;

        [SerializeField]
        private MaxAdvertisingAdViewRefreshMode mode =
            MaxAdvertisingAdViewRefreshMode.ProviderDefault;

        [Range(MinimumIntervalSeconds, MaximumIntervalSeconds)]
        [SerializeField]
        private float customIntervalSeconds = 30f;

        public MaxAdvertisingAdViewRefreshMode Mode => mode;
        public float CustomIntervalSeconds => customIntervalSeconds;

        public void Validate(string placementKey)
        {
            if (!Enum.IsDefined(
                    typeof(MaxAdvertisingAdViewRefreshMode),
                    mode))
            {
                throw new InvalidOperationException(
                    $"MAX placement '{placementKey}' has an unsupported ad view refresh mode.");
            }

            if (mode == MaxAdvertisingAdViewRefreshMode.CustomInterval &&
                (float.IsNaN(customIntervalSeconds) ||
                 float.IsInfinity(customIntervalSeconds) ||
                 customIntervalSeconds < MinimumIntervalSeconds ||
                 customIntervalSeconds > MaximumIntervalSeconds))
            {
                throw new InvalidOperationException(
                    $"MAX placement '{placementKey}' custom refresh interval must be between {MinimumIntervalSeconds:0} and {MaximumIntervalSeconds:0} seconds.");
            }
        }
    }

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

    [Serializable]
    public sealed class MaxAdvertisingRetrySettings
    {
        [Min(0)]
        [SerializeField]
        private int maximumRetryAttempts = 6;

        [Min(1f)]
        [SerializeField]
        private float maximumRetryDelaySeconds = 64f;

        public int MaximumRetryAttempts => maximumRetryAttempts;
        public float MaximumRetryDelaySeconds => maximumRetryDelaySeconds;

        public void Validate(string placementKey)
        {
            if (maximumRetryAttempts < 0)
            {
                throw new InvalidOperationException(
                    $"MAX placement '{placementKey}' retry attempts cannot be negative.");
            }

            if (float.IsNaN(maximumRetryDelaySeconds) ||
                float.IsInfinity(maximumRetryDelaySeconds) ||
                maximumRetryDelaySeconds < 1f)
            {
                throw new InvalidOperationException(
                    $"MAX placement '{placementKey}' retry delay must be finite and at least one second.");
            }
        }
    }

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
