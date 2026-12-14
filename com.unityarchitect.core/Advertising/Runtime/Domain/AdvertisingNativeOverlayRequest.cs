using System;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingNativeOverlayRequest
    {
        public string PlacementId { get; }
        public AdvertisingNativeOverlayRect ViewportRect { get; }

        public AdvertisingNativeOverlayRequest(string placementId, AdvertisingNativeOverlayRect viewportRect)
        {
            if (viewportRect.Width <= 0f || viewportRect.Height <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(viewportRect),
                    "Native overlay request requires a valid viewport rectangle.");
            }

            PlacementId = AdvertisingPlacementId.Require(placementId);
            ViewportRect = viewportRect;
        }
    }
}
