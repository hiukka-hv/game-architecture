using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    [AdvertisingProviderAd(
        typeof(MaxAdvertisingProviderFactoryAsset))]
    public sealed class MaxMrecAdAsset :
        MrecAdAsset,
        IMaxAdvertisingPlacement,
        IAdvertisingSimulationViewOptionsProvider
    {
        [SerializeField]
        private MaxAdvertisingAdViewPosition position =
            MaxAdvertisingAdViewPosition.Centered;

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
                refresh: refresh);
        }

        public AdvertisingSimulationViewOptions
            CreateSimulationViewOptions()
        {
            return new AdvertisingSimulationViewOptions(
                new Vector2(300f, 250f),
                ToSimulationAnchor(position),
                false,
                Color.black);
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
                case MaxAdvertisingAdViewPosition.CenterLeft:
                    return AdvertisingSimulationAnchor.CenterLeft;
                case MaxAdvertisingAdViewPosition.CenterRight:
                    return AdvertisingSimulationAnchor.CenterRight;
                case MaxAdvertisingAdViewPosition.BottomLeft:
                    return AdvertisingSimulationAnchor.BottomLeft;
                case MaxAdvertisingAdViewPosition.BottomCenter:
                    return AdvertisingSimulationAnchor.BottomCenter;
                case MaxAdvertisingAdViewPosition.BottomRight:
                    return AdvertisingSimulationAnchor.BottomRight;
                default:
                    return AdvertisingSimulationAnchor.Center;
            }
        }
    }
}
