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
            PlacementKey = AdvertisingPlacementId.Require(
                placementKey,
                nameof(placementKey));
            FormatKey = AdvertisingFormatDescriptor.RequireKey(
                formatKey,
                nameof(formatKey));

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
            PlacementKey = AdvertisingPlacementId.Require(
                placementKey,
                nameof(placementKey));
            FormatKey = AdvertisingFormatDescriptor.RequireKey(
                formatKey,
                nameof(formatKey));

            if (!Enum.IsDefined(typeof(AdvertisingBehavior), behavior))
            {
                throw new ArgumentOutOfRangeException(nameof(behavior));
            }

            if (!Enum.IsDefined(
                    typeof(AdvertisingAvailability),
                    availability))
            {
                throw new ArgumentOutOfRangeException(nameof(availability));
            }

            if (!Enum.IsDefined(
                    typeof(AdvertisingUnavailableReason),
                    unavailableReason))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(unavailableReason));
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

    public static class AdvertisingPlacementId
    {
        public static string Require(
            string value,
            string parameterName = "placementKey")
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "Advertising placement key cannot be empty.",
                    parameterName);
            }

            string normalized = value.Trim();

            for (int index = 0; index < normalized.Length; index++)
            {
                if (char.IsWhiteSpace(normalized[index]))
                {
                    throw new ArgumentException(
                        "Advertising placement key cannot contain whitespace.",
                        parameterName);
                }
            }

            return normalized;
        }
    }

    internal static class AdvertisingLegacyFormat
    {
        public static AdvertisingFormat Resolve(string formatKey)
        {
            switch (formatKey)
            {
                case "banner":
                    return AdvertisingFormat.Banner;
                case "mrec":
                    return AdvertisingFormat.MediumRectangle;
                case "interstitial":
                    return AdvertisingFormat.Interstitial;
                case "rewarded":
                    return AdvertisingFormat.Rewarded;
                case "app_open":
                    return AdvertisingFormat.AppOpen;
                default:
                    return AdvertisingFormat.Custom;
            }
        }

        public static string Key(AdvertisingFormat format)
        {
            switch (format)
            {
                case AdvertisingFormat.Banner:
                    return "banner";
                case AdvertisingFormat.MediumRectangle:
                    return "mrec";
                case AdvertisingFormat.Interstitial:
                    return "interstitial";
                case AdvertisingFormat.Rewarded:
                    return "rewarded";
                case AdvertisingFormat.AppOpen:
                    return "app_open";
                default:
                    return "custom";
            }
        }

        public static AdvertisingBehavior Behavior(AdvertisingFormat format)
        {
            switch (format)
            {
                case AdvertisingFormat.Banner:
                case AdvertisingFormat.MediumRectangle:
                    return AdvertisingBehavior.Display;
                case AdvertisingFormat.Rewarded:
                    return AdvertisingBehavior.Rewarded;
                default:
                    return AdvertisingBehavior.Fullscreen;
            }
        }
    }
}
