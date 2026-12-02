using System;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingShowRequest
    {
        public string RequestId { get; }
        public string PlacementId { get; }

        public AdvertisingShowRequest(string requestId, string placementId)
        {
            if (string.IsNullOrWhiteSpace(requestId))
            {
                throw new ArgumentException("Advertising request id cannot be empty.", nameof(requestId));
            }

            RequestId = requestId.Trim();
            PlacementId = AdvertisingPlacementId.Require(placementId, nameof(placementId));
        }
    }
}
