using System;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingPlacementSnapshot
    {
        public string PlacementKey { get; }
        public string Id => PlacementKey;
        public string FormatKey { get; }
        public AdvertisingBehavior Behavior { get; }
        public AdvertisingAvailability Availability { get; }
        public bool IsVisible { get; }
        public bool IsRemoved { get; }
        public AdvertisingUnavailableReason UnavailableReason { get; }

        public AdvertisingFormat Format =>
            AdvertisingLegacyFormat.Resolve(FormatKey);

        public AdvertisingPlacementSnapshot(
            string placementKey,
            string formatKey,
            AdvertisingBehavior behavior,
            AdvertisingAvailability availability,
            bool isVisible,
            bool isRemoved = false,
            AdvertisingUnavailableReason unavailableReason =
                AdvertisingUnavailableReason.None)
        {
            PlacementKey = AdvertisingPlacementId.Require(placementKey, nameof(placementKey));
            FormatKey = AdvertisingFormatDescriptor.RequireKey(formatKey, nameof(formatKey));

            if (!Enum.IsDefined(typeof(AdvertisingBehavior), behavior))
            {
                throw new ArgumentOutOfRangeException(nameof(behavior));
            }

            if (!Enum.IsDefined(typeof(AdvertisingAvailability), availability))
            {
                throw new ArgumentOutOfRangeException(nameof(availability));
            }

            if (!Enum.IsDefined(typeof(AdvertisingUnavailableReason), unavailableReason))
            {
                throw new ArgumentOutOfRangeException(nameof(unavailableReason));
            }

            Behavior = behavior;
            Availability = availability;
            IsVisible = isVisible;
            IsRemoved = isRemoved;
            UnavailableReason = isRemoved
                ? AdvertisingUnavailableReason.Removed
                : unavailableReason;
        }

        public AdvertisingPlacementSnapshot(
            string placementKey,
            AdvertisingFormat format,
            AdvertisingAvailability availability,
            bool isVisible)
            : this(
                placementKey,
                AdvertisingLegacyFormat.Key(format),
                AdvertisingLegacyFormat.Behavior(format),
                availability,
                isVisible)
        {
        }
    }
}
