using System;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingPlacementDefinition
    {
        public string PlacementKey { get; }
        public string Id => PlacementKey;
        public string FormatKey { get; }
        public AdvertisingBehavior Behavior { get; }
        public AdvertisingFormat Format =>
            AdvertisingLegacyFormat.Resolve(FormatKey);
        public bool AutoPreload { get; }
        public bool Enabled => true;
        public TimeSpan MinimumInterval { get; }
        public int MaxShowsPerSession { get; }

        public bool IsDisplay =>
            Behavior == AdvertisingBehavior.Display;

        public bool IsFullScreen =>
            Behavior == AdvertisingBehavior.Fullscreen ||
            Behavior == AdvertisingBehavior.Rewarded;

        public bool GrantsReward =>
            Behavior == AdvertisingBehavior.Rewarded;

        public AdvertisingPlacementDefinition(
            string placementKey,
            string formatKey,
            AdvertisingBehavior behavior,
            bool autoPreload,
            TimeSpan minimumInterval,
            int maxShowsPerSession)
        {
            PlacementKey = AdvertisingPlacementId.Require(placementKey, nameof(placementKey));
            FormatKey = AdvertisingFormatDescriptor.RequireKey(formatKey, nameof(formatKey));

            if (!Enum.IsDefined(typeof(AdvertisingBehavior), behavior))
            {
                throw new ArgumentOutOfRangeException(nameof(behavior));
            }

            if (minimumInterval < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(minimumInterval),
                    "Advertising minimum interval cannot be negative.");
            }

            if (maxShowsPerSession < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxShowsPerSession),
                    "Advertising max shows per session cannot be negative.");
            }

            Behavior = behavior;
            AutoPreload = autoPreload;
            MinimumInterval = minimumInterval;
            MaxShowsPerSession = maxShowsPerSession;
        }
    }
}
