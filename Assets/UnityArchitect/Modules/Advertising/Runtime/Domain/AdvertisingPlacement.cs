using System;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingPlacementDefinition
    {
        public string Id { get; }
        public AdvertisingFormat Format { get; }
        public string AndroidAdUnitId { get; }
        public string AppleAdUnitId { get; }
        public bool Enabled { get; }
        public bool AutoPreload { get; }
        public bool SuppressWhenAdFree { get; }
        public TimeSpan MinimumInterval { get; }
        public int MaxShowsPerSession { get; }

        public bool IsFullScreen =>
            Format == AdvertisingFormat.Interstitial ||
            Format == AdvertisingFormat.Rewarded ||
            Format == AdvertisingFormat.AppOpen;

        public bool IsBanner =>
            Format == AdvertisingFormat.Banner ||
            Format == AdvertisingFormat.MediumRectangle;

        public AdvertisingPlacementDefinition(
            string id,
            AdvertisingFormat format,
            string androidAdUnitId,
            string appleAdUnitId,
            bool enabled,
            bool autoPreload,
            bool suppressWhenAdFree,
            TimeSpan minimumInterval,
            int maxShowsPerSession)
        {
            Id = AdvertisingPlacementId.Require(id, nameof(id));
            Format = RequireEnum(format, nameof(format));
            AndroidAdUnitId = NormalizeOptionalId(
                androidAdUnitId,
                nameof(androidAdUnitId));
            AppleAdUnitId = NormalizeOptionalId(
                appleAdUnitId,
                nameof(appleAdUnitId));

            if (enabled &&
                AndroidAdUnitId.Length == 0 &&
                AppleAdUnitId.Length == 0)
            {
                throw new ArgumentException(
                    $"Enabled advertising placement '{Id}' requires at least one platform ad unit id.");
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

            Enabled = enabled;
            AutoPreload = autoPreload;
            SuppressWhenAdFree = suppressWhenAdFree;
            MinimumInterval = minimumInterval;
            MaxShowsPerSession = maxShowsPerSession;
        }

        private static string NormalizeOptionalId(
            string value,
            string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            string normalized = value.Trim();

            for (int index = 0; index < normalized.Length; index++)
            {
                if (char.IsWhiteSpace(normalized[index]))
                {
                    throw new ArgumentException(
                        "Advertising ad unit id cannot contain whitespace.",
                        parameterName);
                }
            }

            return normalized;
        }

        private static T RequireEnum<T>(T value, string parameterName)
            where T : struct
        {
            if (!Enum.IsDefined(typeof(T), value))
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    value,
                    $"Unsupported {typeof(T).Name} value.");
            }

            return value;
        }
    }

    public sealed class AdvertisingPlacementSnapshot
    {
        public string Id { get; }
        public AdvertisingFormat Format { get; }
        public AdvertisingAvailability Availability { get; }
        public bool IsVisible { get; }

        public AdvertisingPlacementSnapshot(
            string id,
            AdvertisingFormat format,
            AdvertisingAvailability availability,
            bool isVisible)
        {
            Id = AdvertisingPlacementId.Require(id, nameof(id));

            if (!Enum.IsDefined(typeof(AdvertisingFormat), format))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(format),
                    format,
                    "Unsupported advertising format.");
            }

            if (!Enum.IsDefined(
                    typeof(AdvertisingAvailability),
                    availability))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(availability),
                    availability,
                    "Unsupported advertising availability.");
            }

            Format = format;
            Availability = availability;
            IsVisible = isVisible;
        }
    }

    public static class AdvertisingPlacementId
    {
        public static string Require(
            string value,
            string parameterName = "placementId")
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "Advertising placement id cannot be empty.",
                    parameterName);
            }

            string normalized = value.Trim();

            for (int index = 0; index < normalized.Length; index++)
            {
                if (char.IsWhiteSpace(normalized[index]))
                {
                    throw new ArgumentException(
                        "Advertising placement id cannot contain whitespace.",
                        parameterName);
                }
            }

            return normalized;
        }
    }
}
