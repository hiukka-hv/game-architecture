using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    [AdvertisingProviderAd(
        typeof(MaxAdvertisingProviderFactoryAsset))]
    public sealed class MaxBannerAdAsset :
        BannerAdAsset,
        IMaxAdvertisingPlacement,
        IAdvertisingSimulationViewOptionsProvider
    {
        [SerializeField]
        private MaxAdvertisingAdViewPosition position =
            MaxAdvertisingAdViewPosition.BottomCenter;

        [SerializeField]
        private bool adaptiveBanner = true;

        [SerializeField]
        private Color backgroundColor = Color.black;

        [SerializeField]
        private MaxAdvertisingRetrySettings retry = new();

        [SerializeField]
        private MaxAdvertisingAdViewRefreshSettings refresh = new();

        public MaxAdvertisingPlacementOptions CreateOptions()
        {
            Validate();
            return MaxAdvertisingPlacementOptions.Create(
                retry,
                PlacementKey,
                position,
                adaptiveBanner,
                backgroundColor,
                refresh);
        }

        public AdvertisingSimulationViewOptions
            CreateSimulationViewOptions()
        {
            return new AdvertisingSimulationViewOptions(
                new Vector2(320f, 50f),
                ToSimulationAnchor(position),
                adaptiveBanner,
                backgroundColor);
        }

        private static AdvertisingSimulationAnchor ToSimulationAnchor(
            MaxAdvertisingAdViewPosition value)
        {
            switch (value)
            {
                case MaxAdvertisingAdViewPosition.TopLeft:
                    return AdvertisingSimulationAnchor.TopLeft;
                case MaxAdvertisingAdViewPosition.TopCenter:
                    return AdvertisingSimulationAnchor.TopCenter;
                case MaxAdvertisingAdViewPosition.TopRight:
                    return AdvertisingSimulationAnchor.TopRight;
                case MaxAdvertisingAdViewPosition.Centered:
                    return AdvertisingSimulationAnchor.Center;
                case MaxAdvertisingAdViewPosition.CenterLeft:
                    return AdvertisingSimulationAnchor.CenterLeft;
                case MaxAdvertisingAdViewPosition.CenterRight:
                    return AdvertisingSimulationAnchor.CenterRight;
                case MaxAdvertisingAdViewPosition.BottomLeft:
                    return AdvertisingSimulationAnchor.BottomLeft;
                case MaxAdvertisingAdViewPosition.BottomRight:
                    return AdvertisingSimulationAnchor.BottomRight;
                default:
                    return AdvertisingSimulationAnchor.BottomCenter;
            }
        }
    }
}
