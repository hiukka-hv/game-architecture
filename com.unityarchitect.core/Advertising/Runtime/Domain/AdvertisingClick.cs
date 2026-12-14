using System;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingClick
    {
        public string PlacementId { get; }
        public string FormatKey { get; }
        public AdvertisingBehavior Behavior { get; }
        public string ProviderKey { get; }
        public string Network { get; }

        public AdvertisingClick(
            string placementId,
            string formatKey,
            AdvertisingBehavior behavior,
            string providerKey,
            string network)
        {
            PlacementId = AdvertisingPlacementId.Require(placementId, nameof(placementId));
            FormatKey = AdvertisingFormatDescriptor.RequireKey(formatKey, nameof(formatKey));

            if (!Enum.IsDefined(typeof(AdvertisingBehavior), behavior))
            {
                throw new ArgumentOutOfRangeException(nameof(behavior));
            }

            Behavior = behavior;
            ProviderKey = AdvertisingTelemetryValue.RequireProviderKey(providerKey, nameof(providerKey));
            Network = network ?? string.Empty;
        }
    }
}
