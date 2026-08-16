using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    public enum AdMobAdvertisingAdViewPosition
    {
        Top = 0,
        TopLeft = 1,
        TopRight = 2,
        Center = 3,
        Bottom = 4,
        BottomLeft = 5,
        BottomRight = 6
    }

    public enum AdMobNativeTemplate
    {
        Small = 0,
        Medium = 1
    }

    [Serializable]
    public sealed class AdMobAdvertisingRetrySettings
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
            if (maximumRetryAttempts < 0 ||
                float.IsNaN(maximumRetryDelaySeconds) ||
                float.IsInfinity(maximumRetryDelaySeconds) ||
                maximumRetryDelaySeconds < 1f)
            {
                throw new InvalidOperationException(
                    $"AdMob placement '{placementKey}' retry settings are invalid.");
            }
        }
    }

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
