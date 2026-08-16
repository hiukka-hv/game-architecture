using System;
using System.Threading.Tasks;
using GoogleMobileAds.Api;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    internal sealed class AdMobAdvertisingPlacementConfiguration
    {
        public string AndroidAdUnitId { get; }
        public string AppleAdUnitId { get; }
        public AdMobAdvertisingPlacementOptions Options { get; }

        public AdMobAdvertisingPlacementConfiguration(
            string androidAdUnitId,
            string appleAdUnitId,
            AdMobAdvertisingPlacementOptions options)
        {
            AndroidAdUnitId = androidAdUnitId ?? string.Empty;
            AppleAdUnitId = appleAdUnitId ?? string.Empty;
            Options = options ?? throw new ArgumentNullException(nameof(options));
        }
    }

    internal sealed class AdMobAdvertisingPlacement
    {
        public AdvertisingPlacementDefinition Definition { get; }
        public string AdUnitId { get; }
        public AdMobAdvertisingPlacementOptions Options { get; }
        public AdvertisingAvailability Availability { get; set; }
        public bool IsVisible { get; set; }
        public int RetryAttempt { get; set; }
        public int LoadGeneration { get; set; }
        public TaskCompletionSource<AdvertisingOperationResult>
            LoadCompletion { get; set; }
        public BannerView Banner { get; set; }
        public NativeOverlayAd Native { get; set; }
        public InterstitialAd Interstitial { get; set; }
        public RewardedAd Rewarded { get; set; }
        public RewardedInterstitialAd RewardedInterstitial { get; set; }
        public AppOpenAd AppOpen { get; set; }

        public AdMobAdvertisingPlacement(
            AdvertisingPlacementDefinition definition,
            string adUnitId,
            AdMobAdvertisingPlacementOptions options)
        {
            Definition = definition ??
                throw new ArgumentNullException(nameof(definition));
            AdUnitId = string.IsNullOrWhiteSpace(adUnitId)
                ? throw new ArgumentException(
                    $"AdMob placement '{definition.Id}' has no Ad Unit ID for this platform.",
                    nameof(adUnitId))
                : adUnitId.Trim();
            Options = options ?? throw new ArgumentNullException(nameof(options));
            Availability = AdvertisingAvailability.Unknown;
        }

        public AdvertisingPlacementSnapshot CreateSnapshot() =>
            new AdvertisingPlacementSnapshot(
                Definition.Id,
                Definition.FormatKey,
                Definition.Behavior,
                Availability,
                IsVisible,
                false,
                AdvertisingUnavailableReason.None);
    }
}
